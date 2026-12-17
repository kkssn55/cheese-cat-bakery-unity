# 치즈냥 베이커리 (Unity)

웹/Three.js로 만들던 치즈냥 베이커리를 Unity 2022.3 LTS로 옮기는 저장소입니다.
기존 웹 저장소 `kkssn55/cheese-cat-bakery` 는 삭제하지 않고 동결해 두고, 아트 원본·문서·웹 데모의 출처로만 씁니다.

## 지금 상태

- 저장소 공개 생성: 2026-12-17
- 들어 있는 것: GameCI 워크플로 2개, `.gitignore`, 아트 이관 목록(`manifest/`)
- 아직 없는 것: Unity 프로젝트 본체(`Assets/`, `Packages/`, `ProjectSettings/`).
  프로젝트가 올라오면 `ci.yml`의 `detect` 잡이 이를 감지해 테스트·빌드 잡이 자동으로 켜집니다.
  그전까지는 Unity 잡이 건너뛰어져 CI가 초록으로 유지됩니다.

## 1. 엔진과 버전

- Unity **2022.3.62f1** (2022.3 LTS, 2025-05-07 릴리스)
- GameCI 도커 이미지: `unityci/editor:2022.3.62f1-base-4`, `-android-4`, `-ios-4`
- 빌더: `game-ci/unity-builder@v6` (`unityVersion: auto`, 이미지 버전 자동 선택)
  - `@v4`는 기본 이미지 버전이 `3`으로 고정돼 있어 2022.3.62f1 이미지(`-4`)를 찾지 못합니다.
- 테스트 러너: `game-ci/unity-test-runner@v4` (v4.4.1)

## 2. 라이선스

[Unity Hub 라이선스와 GameCI 준비](docs/unity-license.md)에 PC 활성화, 운영체제별 위치, Actions 등록 및 오류 구분 절차를 정리했습니다. 기존 Personal CI의 세 시크릿 `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`가 모두 필요합니다. 값은 권한 있는 관리자가 Actions에만 입력합니다. Personal 활성화는 Hub 로그인으로 진행합니다.

## 3. 워크플로

| 파일 | 하는 일 | 트리거 |
| --- | --- | --- |
| `.github/workflows/ci.yml` | EditMode 테스트 → Android AAB/APK, iOS Xcode 프로젝트 아티팩트 | push/PR(main), 수동 |
| `.github/workflows/unity-activate.yml` | `.alf` 생성(레거시용) | 수동 |

- Personal 라이선스는 동시 세션 1개라서 빌드 잡은 `concurrency`로 직렬화합니다.
- `.ipa` 생성과 TestFlight 업로드는 아직 없습니다. Xcode 아카이브·서명(`xcodebuild -exportArchive`)에
  배포 인증서와 프로비저닝 프로파일이 필요해서, macOS 러너에서 따로 붙여야 합니다.
  준비물: `IOS_CERTIFICATE_P12`(base64), `IOS_CERTIFICATE_PASSWORD`, `IOS_PROVISIONING_PROFILE`(base64),
  `IOS_TEAM_ID`, `APPSTORE_ISSUER_ID`, `APPSTORE_KEY_ID`, `APPSTORE_PRIVATE_KEY`
- `unity-activate.yml`이 만드는 `.alf`는 Personal 라이선스로는 `.ulf`로 바꿀 수 없습니다.
  Actions·도커 파이프라인이 도는지 확인하는 용도이고, 나중에 Enterprise/시리얼 라인이 필요할 때를 위해 남겨 둡니다.

## 4. 에셋 이관

`manifest/assets.csv`, `manifest/files.txt` 는 기존 웹 저장소에서 옮길 파일 목록입니다(2,953개).

| 그룹 | 파일 수 | 용량 |
| --- | --- | --- |
| `Art/Interface` (UI 슬라이스) | 820 | 20.7 MB |
| `Art/Source` (art/gpt 원화) | 236 | 104.0 MB |
| `Art/Source` (tripo) | 21 | 19.1 MB |
| `Art/Source` (polish·reference) | 15 | 2.2 MB |
| `Models` (GLB) | 966 | 243.6 MB |
| `Docs` | 895 | 333.2 MB |

- Unity는 `.glb`를 기본 임포트하지 못합니다. 공식 임포터 `com.unity.cloud.gltfast`를 쓰는 쪽을 권장하고,
  안 되면 Blender headless로 GLB→FBX 일괄 변환합니다.
- 큰 바이너리는 Git LFS(`.gitattributes`)로 올립니다. 무료 LFS는 저장 1 GB·전송 1 GB/월이라
  빌드가 잦아지면 모델을 릴리스 에셋으로 옮기고 CI에서 내려받는 편이 낫습니다.
- Live2D Cubism SDK for Unity는 재배포가 금지되어 있습니다. 공개 저장소에 커밋하지 말고
  `.gitignore`에 넣은 뒤 CI에서 비공개 아카이브로 내려받습니다.

## 5. QA 흐름

- 자동: `dotnet` 컴파일 + EditMode/PlayMode 테스트, 에셋 누락·깨진 참조 검사(`AssetDatabase.GetDependencies` 기반 커스텀 테스트)
- 수동: GameCI가 만든 APK(내부 테스트 트랙)·TestFlight 빌드를 실기기에서 확인
- UI 기준은 웹에서 쓰던 값을 그대로 가져옵니다: 대비 4.5:1 이상, 본문 10px(1080p 환산), 터치 44pt, 겹침·잘림 0, 코드 도형·시스템 이모지 0

## 6. BM 정본 (변경 없이 이관)

스타터팩 2,200원 / 월간 패스 4,900원 / 시즌 패스 10,900원 / 유료 가챠·랜덤박스 전면 제외 /
리뷰 팝업 평생 2회 / 오프라인 보상 30분 이상만 팝업
