# Unity Hub 라이선스와 GameCI 준비

로컬 에디터 사용 권한은 Unity Hub에서 확인한다. GitHub Actions는 저장소의 별도 시크릿을 사용한다. 이 문서, 커밋, 이슈, PR, 채팅에는 파일 원문이나 계정 값을 붙이지 않는다.

## 1. 로컬 PC에서 활성화

1. [Unity Hub](https://unity.com/download)를 설치하고 사용할 Unity ID로 로그인한다. 먼저 [Unity Personal 자격](https://unity.com/products/unity-personal)과 조직의 라이선스 정책을 확인한다. 이미 유료 좌석을 사용하는 조직은 관리자에게 해당 계정의 좌석 할당을 확인한다.
2. Hub의 **Licenses**를 연다. Hub 버전에 따라 **Preferences → Licenses**에 있다. 로그인으로 활성화됐다면 라이선스 종류와 유효 상태를 확인한다. 목록이 갱신되지 않으면 **Refresh**를 누른다.
3. Personal 자격이 있고 활성 라이선스가 없다면 **Add license → Get a free personal license**를 선택하고 이용자가 약관을 검토한 뒤 **Agree and get personal edition license**를 선택한다. Personal은 Hub 로그인 방식이다. 시리얼 입력이나 수동 `.alf` 교환 절차는 사용하지 않는다.
4. **Installs**에서 [Unity 2022.3.62f1](https://unity.com/releases/editor/whats-new/2022.3.62f1) (`4af31df58517`)을 설치한다. 목록에 없으면 [Archive](https://unity.com/releases/editor/archive)에서 해당 버전의 **Install in Unity Hub**를 사용한다. Android Build Support와 그 하위 SDK·NDK Tools, OpenJDK, 그리고 iOS Build Support를 선택한다. iOS 서명과 기기 빌드는 별도 macOS·Xcode 환경이 필요하다.
5. **Projects → Add → Add project from disk**에서 이 저장소의 루트(`Assets/`, `Packages/`, `ProjectSettings/`가 함께 있는 폴더)를 연다. 버전 업그레이드 제안은 보류한다. 에디터가 라이선스 오류 없이 열리는지 확인한다.

## 2. CI 관리자만 할 일

이 브랜치의 CI는 계정 기반 Personal 활성화를 사용한다. [CI](../.github/workflows/ci.yml) 사전 검사는 두 시크릿의 존재 여부만 비교한다. EditMode와 각 빌드에서 고정한 GameCI 액션 단계에만 두 환경 변수를 전달한다.

| 저장소 Actions 시크릿 이름 | 용도 |
| --- | --- |
| `UNITY_EMAIL` | Unity ID 로그인 |
| `UNITY_PASSWORD` | 같은 계정 인증 |

- [GameCI Personal 표준 안내](https://game.ci/docs/github/activation/)는 Hub 발급 파일도 요구한다. 우리가 고정한 [GameCI CLI v0.1.82의 선택 로직](https://github.com/game-ci/cli/blob/v0.1.82/dist/platforms/ubuntu/steps/licensing_method.sh#L54-L71)은 계정 정보 두 개만 있으면 [Personal 활성화](https://github.com/game-ci/cli/blob/v0.1.82/dist/platforms/ubuntu/steps/activate.sh#L276-L304)를 선택한다. 현재 워크플로에서는 `UNITY_LICENSE`를 검사하거나 주입하지 않는다. 저장소에 이미 등록된 시크릿을 삭제하지 않는다. 액션이 사전 조건에서 중단되면 계정 검증이나 에디터 테스트도 성공으로 간주할 수 없다.
- 권한 있는 관리자가 [저장소 Actions secrets](https://github.com/kkssn55/cheese-cat-bakery-unity/settings/secrets/actions)에서 직접 등록한다. 계정 값을 저장소 변수, 명령 인수, 셸 기록, 로그, 캡처, 아티팩트에 남기지 않는다. 계정 보안 설정을 약화하지 않는다.
- 좌석 반납이 필요하면 에디터 종료 후 Hub에서 로그아웃한다. 동시 활성화는 계정의 이용 조건을 따른다. 조직용 좌석은 관리자와 검토한다.

## 3. 검증과 실패 구분

| 실행 | 확인한 단계 |
| --- | --- |
| [#13 · 763abec](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/49999882231/job/154124044604) | 파일을 함께 전달한 실행에서 `TimeStamp validation failed`가 5회 기록됐다. |
| [#14 · ed3398f](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/50001070473/job/154128041043) | 계정 방식 선택과 `Activation complete.`를 확인했다. 이후 에디터 테스트 코드의 CS0117로 중단됐고 좌석 반납이 기록됐다. |
| [#15 · b811232](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/50001953841/job/154130292950) | 같은 두 시크릿 방식으로 활성화하고 `EditMode passed 11`을 확인했다. |

- [CI 실행 목록](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/workflows/ci.yml)에서 대상 커밋 SHA를 먼저 확인한다. 신뢰한 브랜치에서 프로젝트 사전 검사, EditMode, Android APK, Android AAB, iOS Xcode 프로젝트 결과를 각각 확인한다. 프로젝트 감지만 통과하거나 작업이 생략된 실행은 빌드 성공으로 기록하지 않는다.
- 인증 정보가 없거나 포크 PR에 제공되지 않는 경우에는 Unity 검증을 보류한다. 포크의 코드를 비밀 값이 제공되는 환경으로 복사해 실행하지 않는다. 자격 확인과 에디터 실행 결과를 구분한다.
- 활성화 오류가 나면 계정 일치 여부, 라이선스 상태, 동시 사용 여부를 확인하고 관리자만 시크릿을 갱신한다. 오류 공유 시 작업 링크와 오류 종류만 전달한다. 원문 로그는 공개하지 않는다.
- [레거시 요청 워크플로](../.github/workflows/unity-activate.yml)는 수동 실행용이다. 여기서 생성하는 `.alf`는 Personal 활성화도, CI 빌드 검증도 대신하지 않는다. 이 절차에서는 실행하지 않는다.
- APK는 테스트 기기 확인용이다. 이 CI의 iOS 산출물은 Xcode 프로젝트까지다. 스토어 제출과 결제는 포함하지 않는다. TestFlight 업로드는 Unity 좌석을 쓰지 않는 [별도 수동 워크플로](ios-testflight.md)가 맡는다.

참고 문서 · [Unity 공식 활성화 방법](https://support.unity.com/hc/en-us/articles/211438683-How-do-I-activate-my-license) · [GameCI 테스트](https://game.ci/docs/github/test-runner/) · [GameCI 빌드](https://game.ci/docs/github/builder/)
