#import <UIKit/UIKit.h>
#import <dispatch/dispatch.h>

extern "C" void AirportFlowHaptic(int kind)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        if (UIApplication.sharedApplication.applicationState != UIApplicationStateActive) return;
        if (kind == 0 || kind == 1) {
            UIImpactFeedbackGenerator *feedback = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
            [feedback impactOccurredWithIntensity:(kind == 0 ? 0.48 : 0.76)];
#if !__has_feature(objc_arc)
            [feedback release];
#endif
        } else {
            UINotificationFeedbackGenerator *feedback = [[UINotificationFeedbackGenerator alloc] init];
            [feedback notificationOccurred:kind == 2 ? UINotificationFeedbackTypeWarning : UINotificationFeedbackTypeSuccess];
#if !__has_feature(objc_arc)
            [feedback release];
#endif
        }
    });
}

extern "C" int AirportFlowThermalState()
{
    return (int)NSProcessInfo.processInfo.thermalState;
}
