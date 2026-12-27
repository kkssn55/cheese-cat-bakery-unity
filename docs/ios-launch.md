# iOS 실행 확인

Xcode 27로 만든 빌드 `202612261326`의 [Unity 내보내기](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/51907708671)에는 `UIApplicationSceneManifest`가 없다. Apple이 업로드를 처리하고 내부 테스터에게 빌드를 배포해도 iOS 27에서 앱이 시작되지 않을 수 있다. [Apple TN3187](https://developer.apple.com/documentation/technotes/tn3187-migrating-to-the-uikit-scene-based-life-cycle)에 SDK와 운영체제 조건이 있다.

Unity 2022.3.62f1에서는 [내보내기 후처리](../Assets/Editor/IosScene.cs)가 게임 창 하나를 등록한다. [씬 델리게이트](../Assets/Plugins/iOS/CheeseCatScene.mm)는 창이 연결된 뒤 Unity를 시작하고, 비활성화와 복귀 신호를 기존 앱 컨트롤러에 전달한다. 저장과 복귀 정산은 계속 `WorkshopEntry.OnApplicationPause`가 담당한다. 새 Unity 버전에서 엔진이 직접 씬을 지원하면 이 연결을 중복으로 두지 않도록 검토한다.

## 배포 전 확인

1. 일반 CI의 `iOS Xcode project`에서 번들 ID, 게임 창 선언, UnityFramework 빌드 대상에 들어간 델리게이트, 스토어 아이콘을 확인한다. 기존 내보내기를 재사용할 때도 `prepare_ios_upload.py`로 같은 검사를 거친다.
2. 같은 소스에서 [iOS launch](../.github/workflows/ios-launch.yml)를 수동 실행한다. Unity Personal 좌석을 쓰는 작업은 한 번에 하나씩 실행된다. 시뮬레이터용 내보내기는 TestFlight에 쓰지 않는다.
3. iOS 27 시뮬레이터에서 창 선언을 뺀 대조 앱의 종료와 정상 앱의 동작을 비교한다. iPhone과 iPad에서 첫 실행 40초 뒤 매장 화면, 다른 앱으로 전환, 같은 프로세스로 복귀, 강제 종료 뒤 새 프로세스에서 재시작을 확인한다. `ios-launch` 산출물의 화면과 로그를 함께 확인한다.
4. 배포용 아카이브를 만든 뒤 서명 전에 `python3 Tools/CI/verify_result.py ios-app /path/to/Game.app`으로 최종 Info.plist와 UnityFramework의 클래스 이름을 검사한다.
5. TestFlight에서 새 빌드 번호를 확인하고 기존 앱 위에 업데이트한다. 앱을 삭제하면 기기에 저장된 장부가 사라질 수 있다. 기존 장부가 열리는지, 자동 운영 중 잠시 다른 앱에 다녀와 정산이 한 번만 반영되는지 확인한다.

문제가 반복되면 빌드 번호와 기기, iOS 버전, 앱이 종료되는 시점, TestFlight 충돌 보고서가 있는지 기록한다. 설치 불가와 실행 직후 종료를 구분한다.
