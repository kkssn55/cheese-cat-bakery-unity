# 치즈의 3D 베이커리

[Main.unity](../Assets/Scenes/Main.unity)에서 **빵집 문 열기**를 누르면 첫 손님이 들어온다. 바닥을 누르거나 끌어서 치즈를 직접 움직인다. 작업대를 누르면 앞에 걸어가서 작업을 시작한다. 손가락이 닿기 어려울 때는 발바닥이나 오른쪽 아래 버튼으로 같은 일을 할 수 있다. 키보드는 방향키 또는 WASD, Space 또는 Enter, 돌아가기는 Esc를 쓴다.

## 첫 영업

| 할 일 | 무엇을 누르나 | 어떻게 달라지나 |
|---|---|---|
| 주문 읽기 | 왼쪽 반죽대 | 치즈가 밀대로 반죽을 누른 뒤 두 앞발로 든다. |
| 굽기 | 가운데 화덕 | 굽는 동안만 화덕 위에 진행 막대와 남은 초가 보인다. 노랑은 구운 만큼, 회색은 남은 만큼이다. 끝의 초록 띠가 완벽한 꺼내기 구간이다. 완성 0.5초 전에는 노랑이 빨강으로 바뀐다. |
| 불 조절 | 굽는 동안 **부채질** | 한 번에 굽기 시간의 4분의 1을 진행한다. 다시 누를 수 있을 때까지 1.1초 동안 버튼을 숨긴다. 하단 중앙에는 **부채질**과 **빵 꺼내기**를 할 수 있을 때만 해당 버튼이 나타난다. |
| 꺼내기 | 화덕 또는 **빵 꺼내기** | 완성되면 진행 막대가 사라진다. 2초 안에 꺼내면 하트 하나를 받는다. 마지막 0.5초부터 꺼내기 버튼이 붉어진다. 시간이 지나도 빵이나 매출은 잃지 않는다. |
| 건네기 | 오른쪽 계산대 또는 손님 | 치즈가 쟁반을 내민다. 손님에게 건넨 다음 한 번만 매출로 기록한다. |
| 마감 | 세 번째 서빙 뒤 **내일 문 열기** | 오늘의 매출과 하트를 확인하고 다음 날 다른 순서로 손님을 맞는다. |

[메뉴](../Assets/Scripts/Core/Recipes.cs)의 치즈빵, 크루아상, 딸기 케이크를 주문으로 쓴다. 기본 굽기는 각각 6·9·28초이고 참고가 10·18·120골드를 하루 매출에 기록한다. 이 주문용 매출은 영업 성적이다. 결제, 아이템 구매, 외부 서비스 연결은 없다.

## 빵 등급

[레시피](../Assets/Scripts/Core/Recipes.cs) 8개의 표시 등급은 세 가지다. 폭신한 빵은 치즈빵·크루아상, 달콤한 빵은 멜론빵·바게트, 반짝이는 빵은 초코 도넛·딸기 케이크·우유 푸딩·바삭 쿠키다. 푸딩과 쿠키의 숨은 레시피 여부는 따로 관리한다. 조합, 가격, 시간과 저장 ID는 유지한다.

3D 영업에서는 빵이 다 구워지면 주문 말풍선에 해당 등급이 표시된다. 현재 주문 세 가지에는 폭신한 빵과 반짝이는 빵이 등장한다. 등급은 메뉴에 따라 정하고, 2초 안에 꺼내는 하트 판정과 매출은 기존 규칙을 유지한다.

## 이동 판단과 근거

- 작업대를 누르는 동선은 자동 접근을 쓴다. 목표가 바닥일 때는 누르거나 끌 수 있고, 키나 새 목적지를 입력하면 이전 예약 동작을 취소한다. [입력 처리](../Assets/Scripts/Atelier/ShopControls.cs)와 [경로 검사](../Assets/Tests/EditMode/BakerPathCoreTests.cs)에서 이전 작업대에 뒤늦게 도착해 반죽·판매하는 상황을 확인한다.
- 가구가 있는 안쪽 통로와 넓은 러그는 폭이 다르다. 러그 양 끝에서 안쪽 작업대로 갈 때는 가구 모서리를 가로지르지 않도록 통로 입구를 지난다. 걸음의 중점과 끝점 모두 [이동 가능한 바닥](../Assets/Scripts/Core/BakerPath.cs) 안에 있어야 한다.
- 이동한 프레임만 방향을 판정한다. 제자리 회전에서는 이동 벡터가 없기 때문이다. 바닥 좌표의 이동 방향과 캐릭터 방향 차이가 45°를 넘으면 먼저 회전한다. 도착 후 작업대 쪽으로 0.01° 미만까지 돌고 한 번만 조작한다. [플레이어 검사](../Assets/Scripts/Atelier/WorkshopCheck.cs)는 glTF 좌우 변환 뒤의 실제 Unity 루트 이동과 전방 벡터도 별도로 비교한다.
- 화덕 정면에 서면 치즈의 모자가 쟁반을 가렸다. 화덕 중심에서 왼쪽으로 0.724만큼 이동한 지점에서 쟁반을 바라본다. [시야 검사](../Assets/Tests/EditMode/WorkshopTests.cs)는 대기 동작을 12번 샘플링해 카메라에 투영한 스킨 메시의 오른쪽 끝이 쟁반 중앙을 넘어가는지 확인한다.
- [경로 검사](../Assets/Tests/EditMode/BakerPathCoreTests.cs)는 24·30·60·120Hz의 고정 간격과 시드 1017의 5,000개 경로를 사용한다. 로컬 .NET 측정은 이동 462,785프레임, 최대 44.99817°, 바닥 이탈·중복 도착 0건이다. 가장 긴 4.126초는 먼 출발점에서 걸어가 돌아서는 모의 시간이다. 기기의 입력 지연과 프레임률은 별도 측정한다.

## 저장과 재개

- [영업 상태](../Assets/Scripts/Core/OvenDay.cs)는 현재 주문, 굽기 경과 시간, 다음 불 조절 시점, 하트와 최고 기록을 보존한다. 매출은 완료한 주문의 가격을 더해 계산한다. 재개 시 지급 동작을 반복하지 않는다.
- 단계 전환, 홈으로 돌아가기, 앱 일시 중지와 정상 종료 때 위치·방향과 함께 `cheesecat.atelier.v1`에 저장한다. 홈과 백그라운드에서는 영업 시간이 흐르지 않는다. 이동 중 돌아오면 원래 목적지로 자동 이동하지 않는다. 원할 때 다시 누를 수 있다.
- [이전 2D 시안](counter-study.md)은 에디터에서 회귀 검사할 수 있다. 기존 저장을 그대로 두며 3D 영업으로 가져오지 않는다. 새 빌드의 활성 씬은 하나다.

## 확인 방법

| 기준 | 적용 위치 | 판정 |
|---|---|---|
| 글자와 터치 | [공통 상수](../Assets/Scripts/Core/Acceptance.cs) · [원화 대조](../Assets/Tests/EditMode/PaperContrast.cs) | 대비 4.5 이상, 터치 44pt 이상, 1080p 환산 30px 이상, 겹침·잘림 0건 |
| 이동 | [이동 경로](../Assets/Scripts/Core/BakerPath.cs) · [회귀 검사](../Assets/Tests/EditMode/BakerPathCoreTests.cs) | 24·30·60·120Hz에서 방향 오차 45° 이내, 가구 통과와 중복 도착 0건 |
| 치즈 | [Unity 임포트](../Assets/Tests/EditMode/CheeseRigTests.cs) · [영상 대조](../Tools/CI/verify_cheese.py) | 스킨 메시 3개, 관절 27개, 8클립 각 12구간, 길이 0.45초 초과, 관절 이동 0.01 초과. MP4는 1280×720, 60fps, 32.2초 |
| 플레이어 | [실행 스크립트](../Tools/CI/check_player.sh) · [플레이 동선](../Assets/Scripts/Atelier/WorkshopCheck.cs) | 640×360 및 852×393, 양옆 44 또는 59, 하단 21의 모의 안전 영역. 각 12개 장면과 다음 날 시작 확인 |
| 화덕과 진열대 | [장면 검사](../Assets/Scripts/Atelier/WorkshopCheck.cs) | 개점과 굽기에서 진열 소품의 경계를 확인한다. 굽기 730ms 직후인 `06-oven`과 부채질이 가능한 `fan-ready`에서 회색·노랑·초록과 남은 초를 확인한다. `heat-warning`은 빨강과 초록을 검사한다. `07-golden`에서는 막대가 사라지고 꺼내기 버튼이 보여야 한다. |

### 매장 검수용 화면

| Unity 플레이어 | 문을 연 뒤 첫 주문 | 굽기 | 정산 |
|---|---|---|---|
| 852×393 | [삼색 손님과 주문](renders/shop-open.jpg) | [3초 남음 · 부채질](renders/shop-baking.jpg) | [매출 148골드](renders/shop-settle.jpg) |
| 640×360 | [삼색 손님과 주문](renders/640x360/shop-open.jpg) | [6초 남음 · 버튼 대기](renders/640x360/shop-baking.jpg) | [매출 148골드](renders/640x360/shop-settle.jpg) |

[CI #37](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/50184967343)의 Unity Linux 플레이어가 두 해상도에서 개점·굽기·정산을 직접 촬영했다. 위 JPEG 6장은 촬영 해상도와 구도를 유지한 품질 80이다. `01-welcome`은 문을 열기 전이다. 개점은 문을 연 뒤 1.7초에 첫 손님이 카운터에서 치즈빵을 주문하는 `02-order`다. [플레이어 검사](../Assets/Scripts/Atelier/WorkshopCheck.cs)는 손님이 카메라에 보이는지, 중심이 안전 영역에 있는지, 주문이 표시되는지 확인한다.

#### 굽기 게이지 G1~G7과 정산 배경

[검수표와 원본 8장](renders/CI-37-90b4ffe/README.md) · [두 해상도 전후 확대](renders/shop-gauge.png) · [이전 검사 기록](https://github.com/kkssn55/cheese-cat-bakery-unity/blob/90201e0a261b8334a86fd7c0ce37b4697b1782ef/docs/bakery-loop.md#L57-L74)

위 표의 굽기 JPEG 두 장은 서로 다른 시점이다. 같은 시각의 게이지 비교에는 `06-oven.png`(733ms), `detail/fan-ready.png`(3,733ms), `detail/heat-warning.png`(5,500ms)를 쓴다.

[회색 잔여 칸](../Assets/Art/Atelier/OvenRemainder.png)과 [초록 완벽 칸](../Assets/Art/Atelier/OvenPerfect.png)은 [원화 변환 도구](../Tools/Migration/derive_oven.cjs)로 미리 만든다. 원본 `oven_track.png`의 바늘땀 행·알파와 표시 UV `(.38, .195, .434, .43)`는 그대로 둔다. 폭 9~10px인 초록 칸에는 원본의 x=181~232 구간에서 가져온 땀을 쓴다. `oven_fill.png`에서 모자를 제외한 줄무늬를 흑백으로 바꿔 평균을 뺀 밝기 변화만 더한다. 노랑과 빨강 진행부는 원본을 사용한다. [정산 배경](../Assets/Art/Atelier/ReceiptPaper.png)은 `panel.png` 안쪽 종이에서 가져와 불투명도 0.35로 표시한다.

[편집기 검사](../Assets/Tests/EditMode/ShopPaperTests.cs)는 세 이미지 연결과 원본 경로·UV·색차·정산 표시 순서를 확인한다. [플레이어 검사](../Assets/Scripts/Atelier/WorkshopCheck.cs)는 기존 공통 면적 하한 25%를 유지하고, 보이는 각 칸의 분류율 80%와 양쪽 바늘땀 및 안쪽의 밝기 편차를 별도로 검사한다. 첫 주문은 두 해상도의 `oven/`에서 164×55 PNG 90장씩 비교한다. 852 화면의 첫 주문 전체 JPEG 511장도 유지한다. 실기기와 최종 눈 검사는 별도다.

#### 서빙 모델

[Unity 서빙 장면 6컷](renders/shop-serving.png)은 두 해상도의 `detail/serve-Cheese.png`, `serve-Croissant.png`, `serve-Cake.png`에서 카운터를 잘라 2배 확대했다. [로컬 모델 4방향 보기](renders/pastries-views.jpg)는 [Pastries.glb](../Assets/Models/Atelier/Pastries.glb)의 정점색을 사용한 별도 렌더다. [부품별 검수 기록](https://github.com/kkssn55/cheese-cat-bakery-unity/pull/6#issuecomment-7812281596)에 제품 대응과 메시 수를 남겼다.

#### 이전 렌더와 비교 및 재촬영

[CI #30](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/50071042027)은 `6ba6ceb`에서 8개 작업을 통과했다. 당시 커밋의 세 장은 로컬 OpenGL 렌더였고 Unity 실촬영본은 CI에만 있었다. 852×393의 동일 시점 두 렌더를 비교한 RGB 채널별 평균 절대 차이는 255 기준으로 문 열기 전 6.26, 굽기 6.84, 정산 21.74였다. 특히 로컬 정산 화면의 배경이 더 어둡게 보였다. 화면 검수 기준은 Unity 플레이어 실촬영본이다.

새 개점 시점에 맞춰 #31 실촬영본과 로컬 렌더를 같은 크기와 JPEG 품질로 다시 비교했다. 첫 손님, 주문, 게이지, 행동 버튼, 정산 금액은 일치했으나 픽셀은 달랐다. 위 표의 개점·굽기·정산 순서로 RGB 평균 절대 차이는 852에서 5.92·5.75·21.52, 640에서 6.77·6.61·21.01이었다.

Unity 2022.3.62f1의 Linux Build Support로 StandaloneLinux64를 빌드한다. Ubuntu에서 Xvfb를 준비한 뒤 `build/StandaloneLinux64/CheeseCatBakery.x86_64`를 두고 루트에서 `bash Tools/CI/check_player.sh`를 실행한다. 검사 전용 입력은 Linux 플레이어에서만 동작한다. CI가 `workshop-frames`에 캡처를 모으고 3일 동안 보관한다. 검사 시뮬레이션은 저장 파일을 쓰지 않는다. 모바일 실기기의 성능, 안전 영역, 가독성, 재미는 별도 검수 대상이다.
