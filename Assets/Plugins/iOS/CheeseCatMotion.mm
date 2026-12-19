// The Reduce Motion setting of iOS (Settings > Accessibility > Motion), for SystemMotion.cs.
#import <UIKit/UIKit.h>

extern "C" int CheeseCatReduceMotion(void)
{
    return UIAccessibilityIsReduceMotionEnabled() ? 1 : 0;
}
