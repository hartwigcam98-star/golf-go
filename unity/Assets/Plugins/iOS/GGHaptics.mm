// Core Haptics for the game (Scripts/Haptics.cs). Each buzz comes over as a list of events, five numbers each: when it starts (s),
// how long it lasts (s; 0 = a single tap), strength 0-1, sharpness 0-1, and the strength it fades to by its end. The engine plays
// haptics only, so it leaves the game's sound alone, and stops itself when idle.
#import <Foundation/Foundation.h>
#import <CoreHaptics/CoreHaptics.h>

static CHHapticEngine *gEng = nil; static bool gRun = false;
static NSMutableArray *gKeep = nil;   // the last few players, held until they have finished

static bool Ready(void)
{
    if (!CHHapticEngine.capabilitiesForHardware.supportsHaptics) return false;
    if (!gEng)
    {
        NSError *err = nil; gEng = [[CHHapticEngine alloc] initAndReturnError:&err];
        if (err || !gEng) { gEng = nil; return false; }
        gEng.playsHapticsOnly = YES; gEng.autoShutdownEnabled = YES;
        gEng.stoppedHandler = ^(CHHapticEngineStoppedReason r) { dispatch_async(dispatch_get_main_queue(), ^{ gRun = false; }); };
        gEng.resetHandler = ^{ dispatch_async(dispatch_get_main_queue(), ^{ gRun = false; }); };
    }
    return true;
}
// wakes the engine without waiting, so the buzz at impact isn't late
extern "C" void GGHapWarm(void)
{
    if (!Ready() || gRun) return;
    [gEng startWithCompletionHandler:^(NSError *e) { if (!e) dispatch_async(dispatch_get_main_queue(), ^{ gRun = true; }); }];
}
extern "C" void GGHapPlay(const float *v, int n)
{
    if (!v || n <= 0 || !Ready()) return;
    @autoreleasepool
    {
        NSError *err = nil; NSMutableArray *ev = [NSMutableArray array], *cv = [NSMutableArray array];
        for (int i = 0; i < n; i++)
        {
            float t = v[i * 5], d = v[i * 5 + 1], a = v[i * 5 + 2], s = v[i * 5 + 3], z = v[i * 5 + 4];
            NSArray *ps = @[ [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticIntensity value:a],
                             [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:s] ];
            if (d <= 0) { [ev addObject:[[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticTransient parameters:ps relativeTime:t]]; continue; }
            [ev addObject:[[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticContinuous parameters:ps relativeTime:t duration:d]];
            // the fade multiplies everything playing while it runs, so a pattern has one long buzz at most, after its taps
            float k = a > 0 ? z / a : 1;
            [cv addObject:[[CHHapticParameterCurve alloc] initWithParameterID:CHHapticDynamicParameterIDHapticIntensityControl
                controlPoints:@[ [[CHHapticParameterCurveControlPoint alloc] initWithRelativeTime:0 value:1],
                                 [[CHHapticParameterCurveControlPoint alloc] initWithRelativeTime:d value:k] ] relativeTime:t]];
        }
        CHHapticPattern *p = [[CHHapticPattern alloc] initWithEvents:ev parameterCurves:cv error:&err];
        if (err || !p) return;
        // twice at most: if the engine had stopped behind our back (a call, the app in the background), start it and play again
        for (int tries = 0; tries < 2; tries++)
        {
            if (!gRun) { if (![gEng startAndReturnError:nil]) return; gRun = true; }
            id<CHHapticPatternPlayer> pl = [gEng createPlayerWithPattern:p error:nil];
            if (pl && [pl startAtTime:CHHapticTimeImmediate error:nil])
            {
                if (!gKeep) gKeep = [[NSMutableArray alloc] init];
                [gKeep addObject:pl]; if (gKeep.count > 6) [gKeep removeObjectAtIndex:0];
                return;
            }
            gRun = false;
        }
    }
}
