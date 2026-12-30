# iOS 실행 확인

TestFlight 앱에서 **치즈냥 베이커리**를 선택한다. 설치된 빌드가 `202612261326`이면 **업데이트**를 눌러 [수정 빌드 `0.1.0 (202612270255)`](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/52047357026)를 설치한다. 장부는 기기에 저장되므로 기존 앱을 삭제하지 않는다.

Xcode 27로 만든 빌드 `202612261326`의 [Unity 내보내기](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/51907708671)에는 `UIApplicationSceneManifest`가 없다. Apple이 업로드를 처리하고 내부 테스터에게 빌드를 배포해도 iOS 27에서 앱이 시작되지 않을 수 있다. [Apple TN3187](https://developer.apple.com/documentation/technotes/tn3187-migrating-to-the-uikit-scene-based-life-cycle)에 SDK와 운영체제 조건이 있다.

Unity 2022.3.62f1에서는 [내보내기 후처리](../Assets/Editor/IosScene.cs)가 게임 창 하나를 등록한다. [씬 델리게이트](../Assets/Plugins/iOS/CheeseCatScene.mm)는 창이 연결된 뒤 Unity를 시작하고, 비활성화와 복귀 신호를 기존 앱 컨트롤러에 전달한다. 저장과 복귀 정산은 계속 `WorkshopEntry.OnApplicationPause`가 담당한다. 새 Unity 버전에서 엔진이 직접 씬을 지원하면 이 연결을 중복으로 두지 않도록 검토한다.

## 재현한 증상

iOS 27.2의 iPhone 17 시뮬레이터에서 수정 앱을 복사해 창 선언만 지우고 다시 서명했다. 이 대조 앱은 실행 직후 `EXC_BREAKPOINT (SIGTRAP)`으로 종료됐다. 충돌 스택 첫 프레임은 `___UIApplicationEvaluateRuntimeIssueForNoSceneLifecycleAdoption_block_invoke`였다. 같은 환경에서 창을 등록한 앱은 매장과 첫 손님을 표시했다. [재현 기록](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/52042848920)은 시뮬레이터에서 얻었다. 개별 기기에서 보고된 충돌의 원인은 해당 기기의 로그로 확인해야 한다.

처음에는 설정 앱으로 이동한 직후 Unity의 표준 출력에 정지 문구가 없어 검사가 실패했다. 출력은 버퍼에 남을 수 있다. [실행 검사](../Tools/CI/ios_launch.py)는 이제 테스트용 기기에 게임이 쓴 장부와 백업을 직접 비교한다. 기존 설치가 있으면 대조 앱을 설치하기 전에 중단한다.

## 복구판 검증 기록

Xcode 27.3에서 iOS 15.0 이상을 대상으로 arm64 아카이브를 만들었다. 2026년 12월 27일 [TestFlight 처리 결과](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/52047357026/job/160932139628)는 `VALID`, `IN_BETA_TESTING`이었다. 내부 테스트 전용 빌드이며 내부 그룹 1개, 외부 그룹 0개가 연결됐다.

[게임 소스 7301dd7](https://github.com/kkssn55/cheese-cat-bakery-unity/commit/7301dd77a200ed612ca6729c03583dd6931e921f)의 [기기용 내보내기](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/52041851612)와 직전 빌드의 내보내기를 비교했다. 게임에서 생성한 IL2CPP 파일 8개와 첫 장면 `Data/level0`이 바이트 단위로 같았다. 빌드 번호를 부여하기 전 Info.plist에서 달라진 항목은 `UIApplicationSceneManifest` 하나였다. PR #32에서 이 커밋 뒤에 추가한 손님 대기열과 효과음 변경은 이 비교에 포함하지 않았다.

[iPhone과 iPad 검사](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/52043992371)에서 두 기기 모두 매장 진입, 일시정지, 같은 프로세스 복귀와 강제 종료 후 재시작에 성공했다. Xcode 27.3으로 만든 동일한 게임의 시뮬레이터용 프로젝트에서 [장부 갱신과 덮어 설치](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/52044010530)도 따로 확인했다.

| iOS 27.2 시뮬레이터 | 첫 실행 → 일시정지 → 복귀 시 장부 번호 | 정산 경과 시간 |
| --- | --- | --- |
| iPhone 17 | 5 → 6 → 7 | 58초 |
| iPad (A16) | 7 → 8 → 9 | 63초 |

두 환경에서 자동 운영은 꺼져 있었다. iPhone에 같은 수정 앱을 다시 설치해 v6 장부와 백업이 유지되는 것을 확인했다. 이후 장부 번호는 설치 전 8, 다음 일시정지 10, 복귀 11이었다. 실기기에서 직전 TestFlight 빌드를 업데이트하는 경로는 별도 확인이 필요하다.

| 실행 40초 뒤 매장과 판매 목표 | 복귀 시 자동 꺼짐과 잔액 확인 |
| --- | --- |
| [![iPhone의 첫 매장](renders/ios-launch/iphone-17-40s.png)](renders/ios-launch/iphone-17-40s.png) | [![58초 뒤 정산 화면](renders/ios-launch/iphone-17-back.png)](renders/ios-launch/iphone-17-back.png) |

## 마을과 재료 준비 화면

[iOS launch](../.github/workflows/ios-launch.yml)는 일반 실행과 복귀, 강제 종료 후 재실행 검사까지 끝낸 시뮬레이터에서만 [별도 촬영](../Tools/CI/ios_launch.py)을 시작한다. 검사용 앱이라도 일반 실행은 실제 저장을 사용한다. [시뮬레이터 내보내기](../Assets/Editor/IosScene.cs)가 해당 빌드에만 `BAKERY_SIMULATOR_REVIEW`를 지정한다. 배포용 프로젝트의 플레이어 설정에는 추가하지 않는다.

`--village`를 사용하면 테스트가 빈 촬영 폴더를 만들고 앱을 다시 실행한다. [이 실행의 매장](../Assets/Scripts/Atelier/WorkshopSimulatorCheck.cs)은 실제 저장을 읽거나 쓰지 않는다. 새 가게에서 [실제 버튼에 포인터 입력](../Assets/Scripts/Atelier/WorkshopPointerCheck.cs)을 보내 출점 전 마을, 레시피, 치즈빵과 크루아상 선택, 계량 완료를 확인한다. 이어서 지점 두 곳을 연 검사용 장부로 지도와 둘러보기를 확인한다.

[마을 산책 경로](../Assets/Scripts/Atelier/WorkshopVillageTour.cs)를 따라 두 손가락으로 지도를 확대하고 역에서 주민을 누른 뒤 분수, 공원과 다리를 거쳐 지도로 돌아온다. 한 장면을 그리면 `simctl io screenshot`으로 화면을 저장할 때까지 기다린다. 출점 후 지도부터 다시 지도에 도착할 때까지 `simctl io recordVideo`도 함께 실행한다. 사진을 저장할 때 잠깐 멈추는 구간을 포함한다.

[실행 기록](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/52436090845)의 `ios-launch-iphone-17`과 `ios-launch-ipad-a16` 산출물에 기기별 `*-review-*.png` 12장과 `*-review-walk.mp4` 한 편이 있다. 12장 중 마을이 9장이고 가게가 3장이다. 같은 실행의 `ios-review`에는 동일한 원본 PNG와 기기별로 48초 이내로 줄인 전체 화면 영상이 담긴다. `timing.txt`에 원래 길이와 적용 비율을 남긴다. 시뮬레이터 동영상은 무음이다. 마을 장면마다 실행 중인 앱의 재생 여부, 위치와 이득을 로그에 남긴다. [실제 게임 소리와 영상](audio-sources.md)은 Linux 플레이어에서 동시 녹화한다. 시뮬레이터가 보고한 안전영역, HUD의 가장 작은 터치 영역, 화면 높이 1080px 기준 글자 크기, 좌우 거리도 마을 화면마다 로그에 기록한다. 시뮬레이터가 가로 화면을 시계 방향으로 돌려 저장하기도 한다. 원본은 그대로 두고, `ios-review`용 동영상은 회전 정보를 적용한 뒤에도 세로인 경우에만 반시계 방향으로 90도 돌린다. 화면을 자르지 않고 가로가 세로보다 긴지 다시 검사해 `timing.txt`에 크기를 남긴다. 이전 실행과 세로로 저장된 원본 PNG는 반시계 방향으로 90도 돌려 본다.

[a02c3ea에서 다시 찍은 iPhone과 iPad 12쌍](renders/interface/verification.md#휴대폰과-태블릿에서-실제로-보이는-범위)에서 시뮬레이터의 카메라 영역과 네 가장자리를 볼 수 있다. 별도의 Unity 전 화면 검사는 [두 해상도 비교표](renders/interface/README.md)와 [세 기기의 원본 해시](renders/interface/final.tsv)로 확인한다.

iPad의 마을 산책 녹화 중 `simctl spawn … launchctl list`가 연속으로 응답하지 않은 적이 있다. 촬영 전과 녹화가 완전히 끝난 뒤에는 앱 번들 ID와 PID를 해당 시뮬레이터에서 확인한다. 녹화 중에는 같은 호스트에서 실행되는 시뮬레이터 앱의 PID·시작 시각·실행 파일을 `/bin/ps`로 매 장면과 대기 중에 확인한다. 프로세스가 바뀌거나 확인할 수 없으면 실패한다. 이 검사는 iOS 실기기에는 적용하지 않는다.

서로 다른 촬영 지점에서 같은 PNG가 나오거나 앱 또는 녹화가 중간에 종료되면 실패한다. 촬영 전후의 장부 번호, 저장 시각, 정산 시간도 일치해야 한다. 시뮬레이터로는 실기기의 터치감이나 발열을 판단할 수 없다.

게임 코드 `0c6797d`에서 iPhone은 63초, iPad는 188초 뒤 복귀했다. 두 기기 모두 일시정지 때 저장 순번 4, 복귀 후 5, 재실행 후 6이었다. 별도 화면 검사 451개를 마친 뒤에도 6을 유지했다. iPad는 첫 실행의 시뮬레이터 앱 설치가 300초를 넘어 [같은 프로젝트로 재시도](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/52436090845/job/162251292368)했다. 아래 표는 마을 3개 상태를 말한다. [전체 화면의 글자와 터치 측정](renders/interface/README.md#해상도에-따라-달라진-부분)은 따로 확인한다.

[iPhone 17 지도 원본](renders/ios-launch/iphone-17-village-open.png) · [iPad A16 인사 장면 원본](renders/ios-launch/ipad-a16-village-pair.png)

글자 대비는 촬영을 시작하기 전에 첫날 지도, 두 지점이 열린 지도, 둘러보기에서 각각 확인한다. Unity가 그린 같은 프레임의 글자를 켰다가 숨겨 글자 아래의 실제 바탕색을 얻는다. 밝기 대비 기준은 4.5 대 1이다. 이 과정은 영상에 포함되지 않는다.

| 시뮬레이터 | 가로 화면 | 안전영역 x, y, 너비, 높이 | 버튼 최단변 | 글자 최소 높이 환산 | 첫날 / 출점 후 / 둘러보기 대비 |
| --- | --- | --- | ---: | ---: | ---: |
| iPhone 17 | 2622×1206 | 186, 60, 2250, 1146 | 169.2 px | 28.3 px | 9.94 / 9.94 / 9.94 |
| iPad A16 | 2360×1640 | 0, 40, 2360, 1580 | 112.0 px | 22.0 px | 9.94 / 9.94 / 9.94 |

안전영역은 Unity의 화면 왼쪽 아래를 원점으로 한 픽셀 단위다. 글자 크기는 화면 높이 1080px를 기준으로 환산했다.

이번 마을 촬영본은 검사용 빌드에서 나온 것이다. 앞 절의 TestFlight 복구판은 마을 그래픽 작업 전에 배포됐다.

### 전 화면 수집 전 시뮬레이터 설치 지연

[iOS 27 실행 확인](../Tools/CI/ios_launch.py)은 원본을 실행하기 전에 장면 선언을 뺀 대조 앱부터 설치한다. `--temporary`로 만든 빈 기기에 이 **대조 앱을 처음 설치하는 단계**가 300초를 넘기면 경고를 남긴다. 해당 기기의 삭제가 끝난 뒤 같은 기종·OS의 새 빈 기기에서 한 번만 다시 시도한다. 동일한 기기 ID가 반환되거나 두 번째 시도도 늦으면 실패로 기록한다.

사용자가 지정한 기존 기기, 서명·부팅·삭제 오류, 대조 앱 실행 뒤의 오류, 원본 게임 설치·실행, 장부와 정산 검사, 전 화면 촬영에는 이 복구 절차를 쓰지 않는다. 같은 기기에 중복 설치하거나 시작한 게임을 새로 띄워 검사 실패를 가리지 않도록 [호출 순서와 정리 동작](../Tools/CI/test_ios_launch.py)을 따로 검사한다.

[iPad 검사 #42 첫 실행](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/52687933591/job/163087841783)에서는 대조 앱의 예상 충돌 후 원본 설치까지 성공했으나 `simctl launch`가 종료 코드 1을 반환했다. 원본의 실행 로그나 충돌 스택이 없어 원인을 판정할 수 없다. 이 경우 시뮬레이터 오류의 앞 4,096자를 남기고, 출력에 PID처럼 보이는 숫자가 있어도 실행 성공으로 처리하지 않는다. 원본 게임을 자동 재시작하지 않는다.

## 배포 전 확인

1. 일반 CI의 `iOS Xcode project`에서 번들 ID, 게임 창 선언, UnityFramework 빌드 대상에 들어간 델리게이트, 스토어 아이콘을 확인한다. 기존 내보내기를 재사용할 때도 `prepare_ios_upload.py`로 같은 검사를 거친다.
2. 같은 소스에서 [iOS launch](../.github/workflows/ios-launch.yml)를 수동 실행한다. Unity Personal 좌석을 쓰는 작업은 한 번에 하나씩 실행된다. 시뮬레이터용 내보내기는 TestFlight에 쓰지 않는다.
3. 빈 iOS 27 시뮬레이터에서 대조 앱의 충돌 스택에 `NoSceneLifecycleAdoption`이 있는지 확인한다. iOS가 보고서를 남기지 않으면 프로세스 종료만 기록하고 원인 미확인 경고를 낸다. iPhone과 iPad에서 수정 앱 실행 40초 뒤 매장 화면을 찍고 설정 앱으로 옮긴다. 저장 후 12초와 47초에 읽은 장부가 같아야 한다. 같은 프로세스로 복귀하면 장부 갱신 번호와 저장 시각이 증가하고 30초 이상 경과한 정산 내역이 있어야 한다. 강제 종료 후 새 프로세스에서 장부가 이전 상태로 돌아가지 않는지도 검사한다. 해당 기기의 `ios-launch-*` 산출물에서 화면과 로그를 함께 확인한다.
4. 배포용 아카이브를 만든 뒤 서명 전에 `python3 Tools/CI/verify_result.py ios-app /path/to/Game.app`으로 최종 Info.plist와 UnityFramework의 클래스 이름을 검사한다.
5. TestFlight에서 새 빌드 번호를 확인하고 기존 앱 위에 업데이트한다. 앱을 삭제하면 기기에 저장된 장부가 사라질 수 있다. 기존 장부가 열리는지, 자동 운영 중 잠시 다른 앱에 다녀와 정산이 한 번만 반영되는지 확인한다.

문제가 반복되면 빌드 번호와 기기, iOS 버전, 앱이 종료되는 시점, TestFlight 충돌 보고서가 있는지 기록한다. 설치 불가와 실행 직후 종료를 구분한다.
