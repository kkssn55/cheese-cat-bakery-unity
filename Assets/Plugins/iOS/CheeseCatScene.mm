// UIScene 생명주기 연결.
// iOS 27 SDK(Xcode 27)로 빌드한 앱은 UIScene을 쓰지 않으면 iOS 27이 실행 직후 종료한다(Apple TN3187).
// Unity 2022.3.62f1은 옛 앱 델리게이트 방식만 알기 때문에, 씬이 받는 신호를 Unity 앱 컨트롤러에 넘긴다.
// 정지·복귀 신호도 이 길로만 온다. 넘기지 않으면 OnApplicationPause가 오지 않아 저장도 되지 않는다.
// Info.plist 선언은 Assets/Editor/IosScene.cs가 넣는다. 실행 확인은 .github/workflows/ios-launch.yml.
// Unity를 UIScene을 직접 지원하는 판(2022.3.72f1, 6000.0.68f1, 6000.3.8f1 이상)으로 올리면 두 파일을 함께 지운다.
#import "UnityAppController.h"

// UnityAppController.mm에 있지만 헤더에는 없는 메서드.
@interface UnityAppController (CheeseCatScene)
- (void)initUnityWithApplication:(UIApplication*)application;
- (UIWindowScene*)pickStartupWindowScene:(NSSet<UIScene*>*)scenes;
@end

@interface CheeseCatAppController : UnityAppController
@property (nonatomic, retain) UIWindowScene* bakeryScene;
@end

@implementation CheeseCatAppController

- (UIWindowScene*)pickStartupWindowScene:(NSSet<UIScene*>*)scenes
{
    return self.bakeryScene != nil ? self.bakeryScene : [super pickStartupWindowScene: scenes];
}

- (void)initUnityWithApplication:(UIApplication*)application
{
    // Unity는 여기서 창을 만든다. 씬이 아직 없으면 그 창은 화면에 나오지 않으므로 씬이 연결될 때까지 기다린다.
    if ([self pickStartupWindowScene: application.connectedScenes] == nil)
        return;
    [super initUnityWithApplication: application];
}

@end

IMPL_APP_CONTROLLER_SUBCLASS(CheeseCatAppController)

@interface CheeseCatSceneDelegate : UIResponder<UIWindowSceneDelegate>
@end

@implementation CheeseCatSceneDelegate

static CheeseCatAppController* Bakery()
{
    return (CheeseCatAppController*)GetAppController();
}

- (void)scene:(UIScene*)scene willConnectToSession:(UISceneSession*)session options:(UISceneConnectionOptions*)options
{
    if (![scene isKindOfClass: [UIWindowScene class]])
        return;
    CheeseCatAppController* app = Bakery();
    app.bakeryScene = (UIWindowScene*)scene;
    // 시스템이 뒤에 있던 씬을 거둬 갔다가 다시 연 경우. 돌고 있던 게임 창을 새 씬으로 옮긴다.
    if (app.window != nil)
        app.window.windowScene = app.bakeryScene;
}

- (void)sceneDidDisconnect:(UIScene*)scene
{
    if (Bakery().bakeryScene == scene)
        Bakery().bakeryScene = nil;
}

- (void)sceneWillEnterForeground:(UIScene*)scene
{
    // 첫 실행이면 여기서 Unity를 켠다. 시작 화면이 사라지기 전이라 빈 화면이 보이지 않는다. 이미 켜졌으면 그대로 돌아온다.
    [Bakery() initUnityWithApplication: UIApplication.sharedApplication];
    [Bakery() applicationWillEnterForeground: UIApplication.sharedApplication];
}

- (void)sceneDidBecomeActive:(UIScene*)scene
{
    [Bakery() applicationDidBecomeActive: UIApplication.sharedApplication];
}

- (void)sceneWillResignActive:(UIScene*)scene
{
    [Bakery() applicationWillResignActive: UIApplication.sharedApplication];
}

- (void)sceneDidEnterBackground:(UIScene*)scene
{
    [Bakery() applicationDidEnterBackground: UIApplication.sharedApplication];
}

@end
