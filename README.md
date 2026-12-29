# 치즈냥 베이커리 (Unity)

빵을 고르면 치즈가 재료를 챙깁니다. 개울가 본점에서 빵을 굽고 손님을 맞으며 역과 공원까지 가게를 넓혀 가는 3D 모바일 경영 게임입니다. [첫 영업과 빵별 손익](docs/bakery-management.md) · [증축·알바·지점 운영](docs/shop-growth.md) · [복귀 정산과 목표](docs/return-and-missions.md) · [마을 산책](docs/village.md) · [첫 판매와 구매 영상](docs/renders/interface/opening.webm) · [치즈의 여덟 동작과 관절표](docs/cheese-rig.md)를 볼 수 있습니다. 기존 [웹 저장소](https://github.com/kkssn55/cheese-cat-bakery)는 이관 원본으로만 사용합니다.

## 가게와 마을 화면 비교

[화면별 문제 진단](docs/renders/interface/current/audit.md) · [개편 전 화면 451쌍](docs/renders/interface/current/README.md) · [수정 전후](docs/renders/interface/current/changes-1.webp) · [장면별 점검표](docs/renders/interface/current/checklist.tsv) · [공통 UI](docs/interface-system.md) · [가격과 메뉴를 바꿔 보기](docs/trading.md)

[![화면 위에 잔액과 날짜를 읽고 아래에서 빵을 고르는 첫날의 가게](docs/renders/interface/play/opening-new-shop.png)](docs/renders/interface/opening.webm)

PR #32의 검수 화면입니다. 왼쪽 위 잔액 옆에 있는 날짜를 누르면 **가게 한눈에**가 열립니다. **첫 판 자동**을 누르면 치즈가 치즈빵 한 판부터 굽습니다. 직접 재료를 담거나 다른 빵을 준비해도 됩니다. [손으로 한 판 굽기](docs/renders/interface/manual.webm)와 [설정에서 마을로 이동하기](docs/renders/interface/current/walk-settings.webm)를 볼 수 있습니다. TestFlight에 올라간 실행 복구판과 촬영한 코드가 다릅니다.

## 실행

1. Git LFS를 설치한 뒤 이 저장소에서 `git lfs pull`과 `python3 Tools/CI/verify_project.py`를 실행합니다. 이관 모델 331개와 매장 전용 모델 3개, 렌더 영상이 실제 바이너리로 복원돼야 합니다.
2. [Unity Hub 준비](docs/unity-license.md)에 따라 Unity **2022.3.62f1** (`4af31df58517`)에서 이 저장소의 루트를 엽니다. 기존 프로젝트의 `Assets`, `Packages`, `ProjectSettings`를 그대로 사용합니다.
3. [Main.unity](Assets/Scenes/Main.unity)를 열고 가로 화면에서 Play를 누릅니다. 첫 임포트에는 glTFast가 GLB를 변환하는 시간이 걸립니다. 별도 부팅 씬이나 새 프로젝트 생성은 필요 없습니다.
4. 화면 아래 **레시피 → 치즈빵**을 누르면 치즈가 밀가루와 우유를 챙깁니다. 재료가 모이면 **반죽하기**를 누르세요. 재료를 하나씩 직접 담아도 됩니다. [가게 운영과 저장](docs/bakery-management.md)을 참고하세요. 기존 [오븐 러시](docs/bakery-loop.md)는 설정에서 열 수 있습니다. Android·iOS·Standalone 앱 ID는 `com.studioashbell.cheesecatbakery`입니다. 이전 시험용 ID에서 만든 게스트 저장은 자동 이관되지 않습니다. 동일 ID의 다른 빌드가 설치된 기기에서는 서명과 백업을 먼저 확인하세요.

## 치즈 마을

[![역 앞점과 본점, 공원점을 이어 주는 개울가의 광장](docs/renders/bakery/growth-street-852.jpg)](docs/village.md)

[역에서 공원과 다리까지 24초 영상](docs/renders/bakery/village.webm) · [출점 전 지도와 산책](docs/village.md) · [레시피와 재료 자동 담기](docs/bakery-management.md#미리-만들-빵-고르기)

매장 왼쪽의 **마을**을 눌러 개울가 광장으로 나갑니다. 본점과 두 지점의 건물이나 이름표를 누르세요. 출점 전인 역과 공원에서는 확장 메뉴가 열립니다. 같은 길에서 이웃이 마주치면 인사를 주고받습니다. **둘러보기**에서 한 손가락으로 지도를 끌고 두 손가락으로 확대해 보세요. 걷는 고양이를 누르면 앞발을 흔들거나 고개를 끄덕입니다. **마을 지도 → 본점**으로 돌아오면 하던 반죽과 손님 응대를 이어갑니다. [마을 안내](docs/village.md)에 조작과 검사 방법을 정리했습니다.

지도와 산책에서는 같은 어쿠스틱 기타 연주가 이어집니다. **가게 설정 → 마을 음악**에서 미리 듣고 음량을 조절하거나 음악만 끌 수 있습니다. [소리가 있는 실플레이 영상](docs/renders/bakery/village-music.webm)과 [음원 출처와 검사 결과](docs/audio-sources.md)를 확인할 수 있습니다.

위 광장은 첫 씬 안에서 가게와 같은 장부를 사용합니다. 별도 [Town.unity](Assets/Scenes/Town.unity)는 섬 전체의 카메라와 안개를 검사하는 장면입니다. 에디터에서 열 수 있습니다. [마을 씬·카메라 P1](docs/town-camera-p1.md)에 그 장면의 범위와 실기기에서 확인할 항목이 있습니다.

섬에서 작게 보이는 조각은 같은 모델의 가벼운 메시로 그리고, 동작 줄이기는 기기의 접근성 설정을 따릅니다. 실기기 프레임 시간은 `-town-pace` 실행으로 잽니다. 방법은 [같은 문서 9절](docs/town-camera-p1.md#9-후속-4-8-성능-등대-os-동작-줄이기)에 있습니다. 체크리스트 4-8(성능)은 실기기 측정 전이라 아직 통과가 아닙니다.

## 에셋 이관

[기존 목록](manifest/files.txt) 2,953개를 웹 [00be305](https://github.com/kkssn55/cheese-cat-bakery/commit/00be305ac16c30a72bacf6b056737e0c92be4d76)에 대조했습니다. 이후 [웹 #187의 화면 배치 1](https://github.com/kkssn55/cheese-cat-bakery/commit/6001496a9598f392dc586c6b424e5f012090e29e)에서 교체한 [UI 21장](manifest/ui-b1.txt)만 다시 가져왔습니다. [파일별 대조표](manifest/migration.tsv)에 원본 경로와 Git 객체, 원본 용량, 용도, Unity 경로, 결과 SHA-256과 이미지 크기가 있습니다.

| 분류 | 처리 |
| --- | --- |
| 런타임 이미지 811개, 데이터 9개 | `Assets/Art/Interface`에 PNG와 JSON으로 이관했습니다. 디코딩한 RGBA와 해상도를 비교하고 이미지 경로를 바꿨습니다. |
| 기본 GLB 331개, 데이터 2개 | `Assets/Models`에 모델 원본을 Git LFS로 보관합니다. [패키지](Packages/manifest.json)에 Unity 2022.3 호환 glTFast 6.18.0을 고정했습니다. |
| 웹 경량본·분할본 등 633개 | 동일 모델의 브라우저 변형은 대조표에서 추적합니다. |
| 아트 원본 241개, 참고 자료 31개, 문서 895개 | 동결한 원본에서 참조합니다. |
| 목록 외 한글 폰트와 고지 2개 | `Assets/Fonts`의 Jua와 OFL입니다. |

원본 목록 중 1,153개와 폰트 관련 2개를 합쳐 **1,155개**를 옮겼습니다. 모든 파일이 시작 씬이나 모바일 패키지에 포함되지는 않습니다. 새 캐릭터·매장·소품은 이관 수량과 분리해 `Assets/Models/Atelier`에 관리합니다. 공개 저장소에는 Live2D Cubism SDK를 포함하지 않습니다.

여기서 B1은 #187에서 한 번에 배포한 첫 묶음입니다. 원화 시트와 다른 화면 변경은 가져오지 않습니다. 기존 PNG의 경로·해상도·GUID를 유지해 새 3D 매장의 정상·눌림 열기 버튼과 정산 패널이 같은 경로로 갱신됩니다. 나머지 스프라이트는 이관 목록에 포함되며 화면에 일괄 배치하지 않습니다.

재현 검사는 Node 22.12 이상, Git, 두 원본 커밋이 있는 별도 체크아웃에서 진행합니다. `--ui-b1` 옵션은 21개 이미지와 대조표의 해당 행만 처리합니다. 아래 `--check`는 원본을 변경하지 않고 결과를 비교합니다.

```sh
npm ci --prefix Tools/Migration
node Tools/Migration/import.cjs ../cheese-cat-bakery --ui-b1 --check
node Tools/Migration/import.cjs ../cheese-cat-bakery --check
python3 Tools/CI/verify_project.py
python3 Tools/CI/verify_cheese.py
python3 -m unittest discover -s Tools/CI
dotnet run --project Tools/CoreTests/CoreTests.csproj -c Release -- --noresult --workers=0
```

## CI와 라이선스

[워크플로](.github/workflows/ci.yml)는 main 대상 PR, main 푸시, 수동 실행에서 동작합니다. 프로젝트·이관 검사와 엔진 독립 C# 검사를 병렬로 수행합니다. 이어서 계정 시크릿 존재 확인 → Unity EditMode → Linux 플레이어 화면 검증(매장, 이어서 `-town-check` 마을과 `-town-pace-once` 프레임 측정 투어) → Android APK → Android AAB → iOS Xcode 프로젝트 순서로 한 번에 한 작업씩 실행합니다. 각 빌드는 실제 출력을 검증한 뒤 3일간 보관합니다.

- GameCI 테스트 러너 4.4.1, 빌더 6.0.1, CLI 0.1.82를 고정했습니다. [라이선스와 실패 구분](docs/unity-license.md)에 관리자 절차가 있습니다.
- iOS 배포 전에는 [시뮬레이터 실행 검사](docs/ios-launch.md)로 앱을 실제로 열고 백그라운드 복귀와 재실행을 확인합니다.
- 외부 스토어 제출, iOS 배포 서명, IPA 생성, TestFlight 업로드는 포함하지 않습니다. Xcode 프로젝트는 기기 설치용 빌드와 구분합니다.
- [레거시 활성화 워크플로](.github/workflows/unity-activate.yml)는 수동 실행 전용입니다. 현재 Personal CI는 해당 요청 파일을 쓰지 않습니다.

## 검수 범위

자동 검사는 파일 해시, GUID, 에디터의 스프라이트·모델 임포트, 실제 씬의 버튼 동선, 저장 복원, 가로 화면 터치 영역을 다룹니다. CI 결과는 커밋별 [Actions](https://github.com/kkssn55/cheese-cat-bakery-unity/actions)에서 확인합니다.

실기기에서는 640·852 가로 화면, 좌우 노치와 홈 인디케이터, 글자 대비 4.5:1 이상, 최소 터치 56pt, 겹침·잘림 0건, 원화 일관성, 첫 실행과 복귀, 조작감과 재미를 확인해야 합니다. [공통 테마](docs/interface-system.md)의 1920×1080 기준 본문은 24, 버튼은 26, 가장 작은 글자는 누르는 중에도 18 이상입니다. 시스템 이모지와 도형 대체 이미지를 쓰지 않습니다. 자동 검사만으로 실기기 QA를 통과 처리하지 않습니다.

## 운영 기준

스타터 팩 2,200원, 월간 패스 4,900원, 시즌 패스 10,900원, 확정 구성 상품만 허용, 리뷰 요청은 평생 최대 두 번입니다. 이 프로토타입에는 실제 결제나 리뷰 요청을 연결하지 않았습니다. 이전 2D 시안의 부재 수입과 현재 매장의 영업 기록은 분리되어 있습니다.
