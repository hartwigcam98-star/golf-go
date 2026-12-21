// Swing lab (Dec 2026): the phone's motion sensors for the Motion swing test, read on CoreMotion's own queue and buffered,
// so the game gets every reading even when a frame is slow. Two streams:
//   device motion (fused): t, rotation rate x y z (rad/s, bias corrected), user acceleration x y z (g), attitude quaternion x y z w
//   raw gyroscope:         t, rotation rate x y z (rad/s), at the fastest rate the phone gives, to see where fast swings top out
// t = seconds since GGMotionStart. Unity links CoreMotion already (it backs Input.gyro).
#import <CoreMotion/CoreMotion.h>
#include <string.h>

#define DM_N 8192
#define RW_N 16384
static CMMotionManager *ggMM;
static NSOperationQueue *ggQ;
static double ggT0;
static float ggDm[DM_N][11];
static float ggRw[RW_N][4];
static volatile int ggDmHead, ggDmTail, ggRwHead, ggRwTail;

extern "C" int GGMotionStart(float dmHz, float rawHz)
{
    if (!ggMM) ggMM = [[CMMotionManager alloc] init];
    if (!ggMM.deviceMotionAvailable) return 0;
    if (!ggQ) { ggQ = [[NSOperationQueue alloc] init]; ggQ.maxConcurrentOperationCount = 1; ggQ.qualityOfService = NSQualityOfServiceUserInteractive; }
    [ggMM stopDeviceMotionUpdates]; [ggMM stopGyroUpdates];
    ggDmHead = ggDmTail = ggRwHead = ggRwTail = 0;
    ggT0 = [[NSProcessInfo processInfo] systemUptime];
    ggMM.deviceMotionUpdateInterval = 1.0 / dmHz;
    [ggMM startDeviceMotionUpdatesUsingReferenceFrame:CMAttitudeReferenceFrameXArbitraryZVertical toQueue:ggQ withHandler:^(CMDeviceMotion *m, NSError *e) {
        if (!m) return;
        int h = ggDmHead, nh = (h + 1) % DM_N; if (nh == ggDmTail) return;   // full: drop (the game reads every frame)
        float *b = ggDm[h];
        b[0] = (float)(m.timestamp - ggT0);
        b[1] = m.rotationRate.x; b[2] = m.rotationRate.y; b[3] = m.rotationRate.z;
        b[4] = m.userAcceleration.x; b[5] = m.userAcceleration.y; b[6] = m.userAcceleration.z;
        CMQuaternion q = m.attitude.quaternion; b[7] = q.x; b[8] = q.y; b[9] = q.z; b[10] = q.w;
        __atomic_store_n(&ggDmHead, nh, __ATOMIC_RELEASE);
    }];
    if (ggMM.gyroAvailable && rawHz > 0)
    {
        ggMM.gyroUpdateInterval = 1.0 / rawHz;
        [ggMM startGyroUpdatesToQueue:ggQ withHandler:^(CMGyroData *g, NSError *e) {
            if (!g) return;
            int h = ggRwHead, nh = (h + 1) % RW_N; if (nh == ggRwTail) return;
            float *b = ggRw[h];
            b[0] = (float)(g.timestamp - ggT0); b[1] = g.rotationRate.x; b[2] = g.rotationRate.y; b[3] = g.rotationRate.z;
            __atomic_store_n(&ggRwHead, nh, __ATOMIC_RELEASE);
        }];
    }
    return 1;
}

extern "C" void GGMotionStop(void)
{
    if (!ggMM) return;
    [ggMM stopDeviceMotionUpdates]; [ggMM stopGyroUpdates];
}

// copies up to max readings (11 floats each) into out; returns how many
extern "C" int GGMotionRead(float *out, int max)
{
    int n = 0, head = __atomic_load_n(&ggDmHead, __ATOMIC_ACQUIRE);
    while (ggDmTail != head && n < max) { memcpy(out + n * 11, ggDm[ggDmTail], sizeof(float) * 11); ggDmTail = (ggDmTail + 1) % DM_N; n++; }
    return n;
}

// copies up to max raw gyroscope readings (4 floats each) into out; returns how many
extern "C" int GGMotionReadRaw(float *out, int max)
{
    int n = 0, head = __atomic_load_n(&ggRwHead, __ATOMIC_ACQUIRE);
    while (ggRwTail != head && n < max) { memcpy(out + n * 4, ggRw[ggRwTail], sizeof(float) * 4); ggRwTail = (ggRwTail + 1) % RW_N; n++; }
    return n;
}
