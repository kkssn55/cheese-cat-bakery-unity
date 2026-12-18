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
| iOS 앱 아이콘 | Unity Player Settings | 없으면 업로드 단계에서 멈춘다 |

시크릿은 저장소마다 따로다. 웹 저장소에 등록한 값은 이 저장소에 다시 등록해야 한다.

## 알려진 위험과 결정할 것

- 아이콘: 현재 iOS 앱 아이콘이 설정돼 있지 않다. `Assets/Art/Interface/icon.png`는 512px이다. 1024px 원본을 쓸지, 이 그림을 쓸지 정해야 한다.
- 같은 번들 ID: 웹 앱(0.7.0)과 같은 App Store Connect 앱에 올라간다. Unity는 `0.1.0`이다. TestFlight에 두 버전 줄이 함께 보인다. 버전 번호를 이어 갈지 정해야 한다.
- 수출 규정(암호화) 답변: 앱에 선언하지 않았다. 업로드 뒤 App Store Connect에서 답해야 테스터에게 배포된다.
- Xcode 27과 Unity 2022.3의 IL2CPP 호환성은 아직 실제로 아카이브해 보지 않았다. 첫 실행은 `upload`를 끄고 빌드만 확인하기를 권한다.
