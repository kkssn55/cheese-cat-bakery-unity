// The Reduce Motion setting of iOS (Settings > Accessibility > Motion), for SystemMotion.cs.
#import <UIKit/UIKit.h>
#import "UnityAppController.h"

extern "C" int CheeseCatReduceMotion(void)
{
    return UIAccessibilityIsReduceMotionEnabled() ? 1 : 0;
}

// Use the view that presents Unity, including on iPad. Pixels per inch
// describe the display, not the scale of UIKit's touch coordinates.
extern "C" float CheeseCatViewScale(void)
{
    return (float)GetAppController().rootView.contentScaleFactor;
}
