# iOS TestFlight 업로드

[워크플로](../.github/workflows/ios-testflight.yml)는 수동 실행 전용이다. CI가 만든 Unity iOS Xcode 내보내기(`ios-xcode` 아티팩트)를 macOS에서 아카이브하고, 임시 배포 서명으로 TestFlight에 올린다. 스토어 심사 제출 단계는 없다.

## 흐름

1. 이 브랜치(또는 `main`)의 [CI](../.github/workflows/ci.yml)가 성공해 `ios-xcode`가 남아 있어야 한다. 아티팩트는 3일 보관한다.
2. Actions › iOS TestFlight › Run workflow. 입력값은 다음과 같다.
   - `upload`: 기본 켬. 끄면 서명 없는 아카이브까지만 하고 App Store Connect에 접속하지 않는다.
   - `ci_run`: 비우면 같은 브랜치의 최근 성공 CI 실행을 쓴다. 실행한 커밋과 내보내기 커밋이 다르면 경고를 남긴다.
   - `version`: 비우면 `ProjectSettings`의 `bundleVersion`을 쓴다.
3. [준비 스크립트](../Tools/CI/prepare_ios_upload.py)가 다음을 처리한다.
   - zip에서 사라진 실행 권한(셸 스크립트, IL2CPP 도구)을 되살린다.
   - 번들 ID를 확인한다.
   - 업로드할 때는 1024px 스토어 아이콘이 있는지 확인한다.
   - 빌드 번호를 UTC `YYYYMMDDHHmm`으로 찍는다.
4. 서명 없이 `Unity-iPhone`을 아카이브한다.
5. 업로드를 켰으면 API 키로 임시 배포 인증서와 App Store 프로파일을 만든다. 이것으로 서명해 업로드하고, 끝나면 지운다([서명](../Tools/CI/asc_signing.mjs), [키 확인](../Tools/CI/asc_resolve.mjs)). 이 두 스크립트는 웹 저장소에서 업로드에 성공한 것을 옮겨 왔다.

Unity를 다시 빌드하지 않는다. Unity 좌석과 `ci.yml` 대기열을 쓰지 않는다.

## 사람이 준비할 것

| 항목 | 위치 | 비고 |
|---|---|---|
| `APP_STORE_CONNECT_KEY_ID` | 저장소 Secrets | App Store Connect › 사용자 및 액세스 › 통합 › API 키 |
| `APP_STORE_CONNECT_ISSUER_ID` | 저장소 Secrets | 같은 화면의 Issuer ID |
| `APP_STORE_CONNECT_PRIVATE_KEY` | 저장소 Secrets | `.p8` 내용. base64면 `APP_STORE_CONNECT_PRIVATE_KEY_BASE64` |
| 키 역할 | App Store Connect | 인증서를 만들 수 있는 관리(Admin) 또는 앱 관리(App Manager) |
| `APPLE_TEAM_ID` | 저장소 Variables (선택) | 없으면 번들 ID에서 알아낸다 |
| `IOS_BUNDLE_ID` | 저장소 Variables (선택) | 기본 `com.studioashbell.cheesecatbakery` |
| `IOS_RUNNER` | 저장소 Variables (선택) | 기본 `xcode-27`. 이 저장소에서 그 러너를 못 쓰면 다른 macOS 러너 이름 |

시크릿은 저장소마다 따로다. 웹 저장소에 등록한 값은 이 저장소에 다시 등록해야 한다. 이 워크플로나 서명 스크립트를 바꾸는 PR에서는 `App Store Connect secret names` 작업이 위 시크릿의 등록 여부를 이름과 `등록됨`/`없음`으로만 기록한다. 값은 읽거나 출력하지 않는다.

## 앱 아이콘

- 원본: [`Assets/Art/AppIcon/app_icon_1024.png`](../Assets/Art/AppIcon/app_icon_1024.png), 1024×1024 RGB(알파 없음), 1,650,923바이트, SHA-256 `f3409fd7e1cbe69febd054376b303d52c6a30e5ba8b2d137c49ca2d43433c4c1`.
- 출처: 웹 저장소에서 TestFlight에 올리던 승인된 아이콘 `ios/App/App/Assets.xcassets/AppIcon.appiconset/AppIcon-512@2x.png`(git blob `364c0afe074d28909e21793a802e5cb8e489af94`)과 바이트가 같다. 그림은 바꾸지 않았다. 게임 안 `Assets/Art/Interface/icon.png`(512px)와 같은 그림이다. 1024px를 512px로 줄여 비교하면 평균 픽셀 차이는 1.6/255다.
- 연결: [iOS 빌드 전처리](../Assets/Editor/IosAppIcon.cs)가 iOS 빌드에서만 이 텍스처를 기본 아이콘으로 지정한다. 1024px가 아니면 빌드를 멈춘다. 압축과 밉맵은 끈다.
- 검증: CI의 iOS 작업(`verify_result.py ios`)이 내보낸 `AppIcon.appiconset`에서 1024×1024 스토어 아이콘을 찾는다. 실제 PNG 헤더의 가로·세로와 알파(색 형식 4·6, tRNS)도 확인한다. 업로드 전 준비 단계도 같은 검사를 한다.

## 알려진 위험과 결정할 것

- 같은 번들 ID: 웹 앱(0.7.0)과 같은 App Store Connect 앱에 올라간다. Unity는 `0.1.0`이다. TestFlight에 두 버전 줄이 함께 보인다. 버전 번호를 이어 갈지 정해야 한다.
- 수출 규정(암호화) 답변: 앱에 선언하지 않았다. 업로드 뒤 App Store Connect에서 답해야 테스터에게 배포된다.
- Xcode 27과 Unity 2022.3의 IL2CPP 호환성은 아직 실제로 아카이브해 보지 않았다. 첫 실행은 `upload`를 끄고 빌드만 확인하기를 권한다.
