#import <AVFoundation/AVFoundation.h>
#import <UIKit/UIKit.h>
#include <atomic>

// 0: available, 1: interruption active, 2: ended without automatic-resume permission.
static std::atomic<int> interruption(0);
static id interruptionObserver = nil;
static id activeObserver = nil;
static std::atomic<bool> wasSuspended(false);

extern "C" void AirportFlowAudioObserve()
{
    if (interruptionObserver) return;
    NSNotificationCenter *center = NSNotificationCenter.defaultCenter;
    interruptionObserver = [center addObserverForName:AVAudioSessionInterruptionNotification
        object:AVAudioSession.sharedInstance queue:NSOperationQueue.mainQueue usingBlock:^(NSNotification *notice) {
        NSNumber *kind = notice.userInfo[AVAudioSessionInterruptionTypeKey];
        if (!kind) return;
        if (kind.unsignedIntegerValue == AVAudioSessionInterruptionTypeBegan) {
            wasSuspended.store([notice.userInfo[AVAudioSessionInterruptionWasSuspendedKey] boolValue]);
            interruption.store(1);
        } else {
            NSUInteger options = [notice.userInfo[AVAudioSessionInterruptionOptionKey] unsignedIntegerValue];
            wasSuspended.store(false);
            interruption.store((options & AVAudioSessionInterruptionOptionShouldResume) ? 0 : 2);
        }
    }];
    activeObserver = [center addObserverForName:UIApplicationDidBecomeActiveNotification object:nil
        queue:NSOperationQueue.mainQueue usingBlock:^(NSNotification *notice) {
        if (wasSuspended.exchange(false)) interruption.store(2);
    }];
}

extern "C" void AirportFlowAudioStopObserving()
{
    if (interruptionObserver) [NSNotificationCenter.defaultCenter removeObserver:interruptionObserver];
    if (activeObserver) [NSNotificationCenter.defaultCenter removeObserver:activeObserver];
    interruptionObserver = activeObserver = nil;
    wasSuspended.store(false);
    interruption.store(0);
}

extern "C" int AirportFlowAudioIsInterrupted() { return interruption.load(); }

extern "C" void AirportFlowAudioRequestResume()
{
    if (interruption.load() != 2) return;
    NSError *error = nil;
    if (![AVAudioSession.sharedInstance setActive:YES error:&error]) return;
    int awaitingExplicitInput = 2;
    interruption.compare_exchange_strong(awaitingExplicitInput, 0);
}
