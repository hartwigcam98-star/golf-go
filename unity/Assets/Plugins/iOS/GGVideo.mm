// Shot videos (Dec 21 2026, ShotVideo.cs): the game hands over each frame of a saved shot's replay (RGBA, drawn off screen without
// the buttons), this writes them into an H.264 .mp4 with a caption (course, hole, shot) and a Golf Go mark, adds a short end card,
// then opens the share sheet with the file so it can go to Messages, Photos, AirDrop and so on.
#import <AVFoundation/AVFoundation.h>
#import <UIKit/UIKit.h>
#include <unistd.h>
extern UIViewController* UnityGetGLViewController(void);

static AVAssetWriter* gW; static AVAssetWriterInput* gIn; static AVAssetWriterInputPixelBufferAdaptor* gAd;
static int gWd, gHt, gFps, gBottomUp; static int64_t gN; static CGImageRef gCap, gEnd; static NSURL* gURL;

static UIFont* GGFont(CGFloat size, UIFontWeight w)
{
    UIFont* f = [UIFont systemFontOfSize:size weight:w];
    UIFontDescriptor* d = [f.fontDescriptor fontDescriptorWithDesign:UIFontDescriptorSystemDesignRounded];
    return d ? [UIFont fontWithDescriptor:d size:size] : f;
}
static UIColor* GGHex(unsigned v, CGFloat a) { return [UIColor colorWithRed:((v >> 16) & 255) / 255.0 green:((v >> 8) & 255) / 255.0 blue:(v & 255) / 255.0 alpha:a]; }

// the caption laid over every frame (see-through except the strip and the mark), or the end card (opaque)
static CGImageRef GGOverlay(int w, int h, NSString* title, NSString* sub, BOOL endCard)
{
    UIGraphicsImageRendererFormat* f = [UIGraphicsImageRendererFormat preferredFormat]; f.scale = 1; f.opaque = endCard;
    UIGraphicsImageRenderer* r = [[UIGraphicsImageRenderer alloc] initWithSize:CGSizeMake(w, h) format:f];
    CGFloat u = w / 720.0;
    UIImage* img = [r imageWithActions:^(UIGraphicsImageRendererContext* c) {
        NSMutableParagraphStyle* mid = [NSMutableParagraphStyle new]; mid.alignment = NSTextAlignmentCenter; mid.lineBreakMode = NSLineBreakByTruncatingTail;
        NSMutableParagraphStyle* left = [NSMutableParagraphStyle new]; left.lineBreakMode = NSLineBreakByTruncatingTail;
        if (endCard)
        {
            [GGHex(0x0f2233, 1) setFill]; UIRectFill(CGRectMake(0, 0, w, h));
            NSDictionary* big = @{ NSFontAttributeName: GGFont(84 * u, UIFontWeightHeavy), NSForegroundColorAttributeName: GGHex(0xffc93c, 1), NSParagraphStyleAttributeName: mid };
            NSDictionary* t1 = @{ NSFontAttributeName: GGFont(34 * u, UIFontWeightBold), NSForegroundColorAttributeName: GGHex(0xfff6dc, 1), NSParagraphStyleAttributeName: mid };
            NSDictionary* t2 = @{ NSFontAttributeName: GGFont(26 * u, UIFontWeightMedium), NSForegroundColorAttributeName: GGHex(0x8ee6a8, 1), NSParagraphStyleAttributeName: mid };
            CGFloat y = h / 2 - 110 * u;
            [@"GOLF GO" drawInRect:CGRectMake(20 * u, y, w - 40 * u, 100 * u) withAttributes:big];
            [title drawInRect:CGRectMake(30 * u, y + 118 * u, w - 60 * u, 44 * u) withAttributes:t1];
            [sub drawInRect:CGRectMake(30 * u, y + 166 * u, w - 60 * u, 36 * u) withAttributes:t2];
            return;
        }
        // a dark strip along the bottom with the course and hole over the shot
        CGFloat sh = 118 * u;
        CGColorSpaceRef cs = CGColorSpaceCreateDeviceRGB();
        CGFloat comps[8] = { 0.06, 0.13, 0.2, 0, 0.06, 0.13, 0.2, 0.78 }; CGFloat locs[2] = { 0, 1 };
        CGGradientRef g = CGGradientCreateWithColorComponents(cs, comps, locs, 2);
        CGContextDrawLinearGradient(c.CGContext, g, CGPointMake(0, h - sh - 40 * u), CGPointMake(0, h), 0);
        CGGradientRelease(g); CGColorSpaceRelease(cs);
        NSShadow* shd = [NSShadow new]; shd.shadowColor = [UIColor colorWithWhite:0 alpha:.55]; shd.shadowOffset = CGSizeMake(0, 2 * u); shd.shadowBlurRadius = 4 * u;
        NSDictionary* t1 = @{ NSFontAttributeName: GGFont(34 * u, UIFontWeightBold), NSForegroundColorAttributeName: GGHex(0xfff6dc, 1), NSParagraphStyleAttributeName: left, NSShadowAttributeName: shd };
        NSDictionary* t2 = @{ NSFontAttributeName: GGFont(26 * u, UIFontWeightMedium), NSForegroundColorAttributeName: GGHex(0x8ee6a8, 1), NSParagraphStyleAttributeName: left, NSShadowAttributeName: shd };
        [title drawInRect:CGRectMake(28 * u, h - sh + 4 * u, w - 56 * u, 44 * u) withAttributes:t1];
        [sub drawInRect:CGRectMake(28 * u, h - sh + 52 * u, w - 56 * u, 36 * u) withAttributes:t2];
        // the mark, top right
        NSMutableParagraphStyle* right = [NSMutableParagraphStyle new]; right.alignment = NSTextAlignmentRight;
        NSDictionary* mk = @{ NSFontAttributeName: GGFont(26 * u, UIFontWeightHeavy), NSForegroundColorAttributeName: GGHex(0xffc93c, .9), NSParagraphStyleAttributeName: right, NSShadowAttributeName: shd };
        [@"GOLF GO" drawInRect:CGRectMake(0, 22 * u, w - 26 * u, 34 * u) withAttributes:mk];
    }];
    return CGImageRetain(img.CGImage);
}

static void GGRelease()
{
    if (gCap) { CGImageRelease(gCap); gCap = NULL; } if (gEnd) { CGImageRelease(gEnd); gEnd = NULL; }
    gW = nil; gIn = nil; gAd = nil; gN = 0;
}
static BOOL GGReady() { for (int i = 0; i < 400 && !gIn.readyForMoreMediaData; i++) usleep(5000); return gIn.readyForMoreMediaData; }

// one frame into the file: from the game's pixels (src, RGBA, its rows bottom-up or top-down), or the end card alone (src NULL)
static void GGAppend(const unsigned char* src)
{
    CVPixelBufferRef pb = NULL; if (!gAd.pixelBufferPool || CVPixelBufferPoolCreatePixelBuffer(NULL, gAd.pixelBufferPool, &pb) != kCVReturnSuccess || !pb) return;
    CVPixelBufferLockBaseAddress(pb, 0);
    uint8_t* base = (uint8_t*)CVPixelBufferGetBaseAddress(pb); size_t bpr = CVPixelBufferGetBytesPerRow(pb);
    if (src)
        for (int y = 0; y < gHt; y++)
        {
            const uint8_t* s = src + (size_t)(gBottomUp ? gHt - 1 - y : y) * gWd * 4; uint8_t* d = base + y * bpr;
            for (int x = 0; x < gWd; x++, s += 4, d += 4) { d[0] = s[2]; d[1] = s[1]; d[2] = s[0]; d[3] = 255; }
        }
    CGColorSpaceRef cs = CGColorSpaceCreateDeviceRGB();
    CGContextRef ctx = CGBitmapContextCreate(base, gWd, gHt, 8, bpr, cs, kCGImageAlphaPremultipliedFirst | kCGBitmapByteOrder32Little);
    CGImageRef ov = src ? gCap : gEnd;
    if (ctx && ov) CGContextDrawImage(ctx, CGRectMake(0, 0, gWd, gHt), ov);
    if (ctx) CGContextRelease(ctx); CGColorSpaceRelease(cs);
    CVPixelBufferUnlockBaseAddress(pb, 0);
    if (GGReady()) [gAd appendPixelBuffer:pb withPresentationTime:CMTimeMake(gN++, gFps)];
    CVPixelBufferRelease(pb);
}

extern "C" void GGVidCancel()
{
    if (gW && gW.status == AVAssetWriterStatusWriting) [gW cancelWriting];
    GGRelease();
}

// a file of its own for every clip: Messages goes back to the file (and knows it by its name) after the share sheet has closed, so
// a second clip written over the first one's file could be sent as the first again. Clips over a day old are cleared.
static NSURL* GGNewClip()
{
    NSFileManager* fm = [NSFileManager defaultManager]; NSString* dir = NSTemporaryDirectory();
    for (NSString* n in [fm contentsOfDirectoryAtPath:dir error:nil])
    {
        if (![n hasPrefix:@"Golf Go shot"]) continue;
        NSString* p = [dir stringByAppendingPathComponent:n]; NSDate* d = [fm attributesOfItemAtPath:p error:nil].fileModificationDate;
        if (d && -d.timeIntervalSinceNow > 86400) [fm removeItemAtPath:p error:nil];
    }
    NSString* tag = [[NSUUID UUID].UUIDString substringToIndex:8];
    return [NSURL fileURLWithPath:[dir stringByAppendingPathComponent:[NSString stringWithFormat:@"Golf Go shot %@.mp4", tag]]];
}

extern "C" bool GGVidStart(int w, int h, int fps, const char* title, const char* sub, int bottomUp)
{
    GGVidCancel();
    gWd = w; gHt = h; gFps = fps > 0 ? fps : 30; gBottomUp = bottomUp; gN = 0;
    gURL = GGNewClip();
    NSError* e = nil; gW = [AVAssetWriter assetWriterWithURL:gURL fileType:AVFileTypeMPEG4 error:&e];
    if (!gW) { NSLog(@"[video] %@", e); return false; }
    NSDictionary* comp = @{ AVVideoAverageBitRateKey: @(3500000), AVVideoProfileLevelKey: AVVideoProfileLevelH264HighAutoLevel, AVVideoMaxKeyFrameIntervalKey: @(gFps) };
    gIn = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeVideo outputSettings:@{ AVVideoCodecKey: AVVideoCodecTypeH264, AVVideoWidthKey: @(w), AVVideoHeightKey: @(h), AVVideoCompressionPropertiesKey: comp }];
    gIn.expectsMediaDataInRealTime = NO;
    gAd = [AVAssetWriterInputPixelBufferAdaptor assetWriterInputPixelBufferAdaptorWithAssetWriterInput:gIn sourcePixelBufferAttributes:@{
        (id)kCVPixelBufferPixelFormatTypeKey: @(kCVPixelFormatType_32BGRA), (id)kCVPixelBufferWidthKey: @(w), (id)kCVPixelBufferHeightKey: @(h) }];
    if (![gW canAddInput:gIn]) { GGRelease(); return false; }
    [gW addInput:gIn];
    if (![gW startWriting]) { NSLog(@"[video] %@", gW.error); GGRelease(); return false; }
    [gW startSessionAtSourceTime:kCMTimeZero];
    NSString* t = [NSString stringWithUTF8String:title ? title : ""]; NSString* s = [NSString stringWithUTF8String:sub ? sub : ""];
    gCap = GGOverlay(w, h, t, s, NO); gEnd = GGOverlay(w, h, t, s, YES);
    return true;
}

extern "C" void GGVidFrame(const unsigned char* px, int w, int h)
{
    if (!gW || gW.status != AVAssetWriterStatusWriting || w != gWd || h != gHt || !px) return;
    GGAppend(px);
}

// the end card (1.5 s), then the file is finished and the share sheet opens with it
extern "C" void GGVidFinish()
{
    if (!gW || gW.status != AVAssetWriterStatusWriting) { GGRelease(); return; }
    if (gN == 0) { GGVidCancel(); return; }
    for (int i = 0; i < gFps * 3 / 2; i++) GGAppend(NULL);
    [gIn markAsFinished];
    AVAssetWriter* w = gW; NSURL* url = gURL;
    [w finishWritingWithCompletionHandler:^{
        dispatch_async(dispatch_get_main_queue(), ^{
            if (w.status != AVAssetWriterStatusCompleted) { NSLog(@"[video] %@", w.error); return; }
            UIActivityViewController* a = [[UIActivityViewController alloc] initWithActivityItems:@[url] applicationActivities:nil];
            UIViewController* vc = UnityGetGLViewController();
            if (a.popoverPresentationController) { a.popoverPresentationController.sourceView = vc.view; a.popoverPresentationController.sourceRect = CGRectMake(vc.view.bounds.size.width / 2, vc.view.bounds.size.height - 120, 1, 1); }
            [vc presentViewController:a animated:YES completion:nil];
        });
    }];
    GGRelease();
}
