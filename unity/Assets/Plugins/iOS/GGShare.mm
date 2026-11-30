// The phone's share sheet for the daily round's score (the web's navigator.share): Messages, Mail, copy, and so on.
#import <UIKit/UIKit.h>
extern UIViewController* UnityGetGLViewController(void);
extern "C" void GGShareText(const char* text)
{
    NSString* s = [NSString stringWithUTF8String:text ? text : ""];
    UIActivityViewController* a = [[UIActivityViewController alloc] initWithActivityItems:@[s] applicationActivities:nil];
    UIViewController* vc = UnityGetGLViewController();
    if (a.popoverPresentationController) { a.popoverPresentationController.sourceView = vc.view; a.popoverPresentationController.sourceRect = CGRectMake(vc.view.bounds.size.width / 2, vc.view.bounds.size.height - 120, 1, 1); }
    [vc presentViewController:a animated:YES completion:nil];
}
