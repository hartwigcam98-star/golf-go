// What the phone is doing to the frame rate: Low Power Mode (iOS caps games at 30 FPS or 60 Hz in it) and how warm it is
// (NSProcessInfoThermalState: 0 nominal, 1 fair, 2 serious, 3 critical; iOS slows the chip as it climbs).
#import <Foundation/Foundation.h>
extern "C" bool GGLowPower(void) { return [[NSProcessInfo processInfo] isLowPowerModeEnabled]; }
extern "C" int GGThermal(void) { return (int)[[NSProcessInfo processInfo] thermalState]; }
