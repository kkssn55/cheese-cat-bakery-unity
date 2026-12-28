# 한 장의 영업 장부로 보이는 UI

[비교 화면과 측정표](renders/interface/README.md) · [처음 1분](renders/interface/first-minute.webm) · [경영과 재미 검증](trading.md#재미-검증-체크리스트)

주문과 치즈의 동선이 먼저 보이도록 가게 가운데를 비웠다. 위에는 날짜, 잔고와 최근 분당 수익, 치즈가 하는 일, 자동 상태, 수첩과 설정이 있다. 아래에는 선택한 빵과 다음에 할 수 있는 행동을 놓았다. 창을 닫으면 보던 가게로 돌아온다. 설정·장부를 읽는 동안에는 시간이 멈춘다. 매장 안에서 둘러보거나 가구를 옮기는 중에는 손님도 움직인다.

## 재료와 글자

[테마 자산](../Assets/Art/Atelier/BakeryTheme.asset)이 색, 글꼴과 크기, 그림자, 종이 원본, 공통 프리팹을 한 번씩 소유한다. 화면을 추가할 때 개별 색상표나 별도 글꼴을 만들지 않는다.

| 인쇄색 | HEX | 쓰는 곳 |
|---|---|---|
| cream-50 | `#FFF9EF` | 맨 위 종이와 말풍선, 어두운 바탕 위의 글자 |
| cream-100 | `#FFF1D6` | 카드와 보조 버튼 |
| cream-200 | `#FFE3B3` | 빈자리, 비활성, 보조 버튼 눌림 |
| cheese-400 | `#FFC93C` | 첫 행동, 선택한 항목 |
| cheese-500 | `#FFB340` | 첫 행동을 누르는 동안 |
| cheese-600 | `#E8930C` | 선택 테두리, 단추 아래 |
| cocoa-900 | `#4A3428` | 본문, 그늘, 알림 바탕 |
| cocoa-600 | `#7A5C48` | 보조 글자, 외곽선 |
| cocoa-300 | `#C9A689` | 분리선, 종이 테두리 |
| berry-500 | `#E56B8C` | 교감 |
| mint-500 | `#6FBF9A` | 완료, 활성, 배치 가능 |
| sky-400 | `#7EC3E8` | 안내 |
| danger-500 | `#D9534F` | 경고 |

13색은 UI가 지정하는 잉크와 바탕색이다. 별도 어두운 색을 추가하지 않고 cocoa-900을 불투명도 45%로 덮는다. HUD 기본 불투명도는 92%다. [종이 셰이더](../Assets/Art/Atelier/PaperPrint.shader)와 한 장의 `ReceiptPaper.png`를 공유한다. 종이 결, 가장자리의 부드러운 혼합, 투명도, 실제 가게와 고양이의 조명까지 포함한 스크린샷에는 중간색이 생긴다. 13색 중 임의의 두 색을 글자와 배경으로 섞어 쓰면 안 된다. 실제로 보이는 바탕에서 글자 대비 4.5 이상을 따로 확인한다.

[주아체](../Assets/Fonts/OFL.txt) 한 벌을 쓴다. 기준 크기는 화면 제목 40, 창 제목 32, 본문 24, 큰 버튼 26, 작은 버튼 22, 캡션 20, 하한 18이다. 행간은 1.35, 자간은 −1%다. [BakeryText](../Assets/Scripts/Atelier/BakeryText.cs)가 숫자마다 같은 폭을 남겨 잔액이 바뀔 때 흔들림을 줄인다. 그림 글자 대신 이미지와 한국어 이름을 쓴다.

## 공통 부품에서 화면까지

1. [공통 프리팹 10종](../Assets/Art/Atelier/Paper)은 Panel, Dialogue, Card, Chip, Gauge, Tab, Primary, Secondary, Icon, Toast다. [PaperSurface](../Assets/Scripts/Atelier/PaperSurface.cs)가 모서리를 유지하는 아홉 구간 스프라이트를 붙인다. 패널·대화는 반경 24, 테두리 3이며 카드는 20과 2, 버튼은 반경 16이다. 선택선은 4다. 칩은 짧은 변의 절반만큼 둥글게 만든다. 그림자의 아래 이동량, 번짐, 불투명도는 패널 8/24/18%, 카드 4/12/12%다.
2. [PaperButton](../Assets/Scripts/Atelier/PaperButton.cs)은 누르는 순간 그림을 96%로 줄이고 색을 진하게 바꾸며 아래 그림자를 4에서 1로 줄인다. 효과음이 켜져 있으면 소리도 낸다. 손을 뗄 때까지 터치 판정 크기는 그대로다. 짧게 눌러도 한 프레임은 보여 준다. 밖으로 끈 뒤 놓거나 대상이 바뀐 경우에는 새 기능을 실행하지 않는다. 길게 눌러 설명을 읽었다면 바로 선택되지 않는다.
3. [ShopHud.Fit](../Assets/Scripts/Atelier/ShopHud.cs)은 1920×1080 기준, 너비와 높이 비율을 절반씩 반영한다. `Screen.safeArea` 안에 기준 여백 48을 두고 양옆 절개부도 피한다. 터치 하한 56은 화면 밀도를 반영한 포인트로 검사한다. 버튼 사이 16과 텍스트 크기는 기준 캔버스 단위다. 작은 창에서 아이콘을 줄여도 터치 영역은 지킨다.
4. 가게·오븐 러시·마을, 복귀 정산, 가게 장부와 목표, 상점·확장·채용, 수첩·설정·대화에서 같은 부품을 쓴다. 가로 폭이 좁으면 긴 내역을 넘겨 보고 잠시 뜨는 말은 기존 머리글 자리에 보인다. 확인 전까지 목표 수량과 가격을 올려 보아도 실제 판매 조건이 바뀌지 않는다.
5. **가게 한눈에**는 매장 상황에 따라 상단에 메뉴판과 손님 반응, 창가 세트를 나란히 놓는다. `반응 4/4`처럼 인원과 색을 함께 쓰고 아직 없는 항목 자리는 비워 둔다. 메뉴를 바꾼 순간에는 바뀐 메뉴 수와 적용 시점을 짧게 알린다. [손님 네 명의 반응](trading.md#바꾼-뒤-찾아온-손님-네-명)에서 유지하거나 이전 값으로 돌아간다.

## 입력이 늦을 때

[LiveShop](../Assets/Scripts/Atelier/LiveShop.cs)은 Metal에서 영업 중일 때 카메라로 매장을 직접 그린다. iPhone 17 시뮬레이터에서 같은 매장을 다시 쓸 때 바뀐 픽셀이 72,250개(2.28%)였다. 그래서 화면 차이를 허용하는 한도를 그대로 두고 실시간 매장의 중간 텍스처를 뺐다. Metal 이외에서는 네 프레임 연속 느린 경우에만 원래 해상도와 안티앨리어싱을 유지한 채 3D 화면 사이에 UI를 갱신한다. 카메라 이동, 잔액, 주문, 배치, 손님 또는 화덕에 변화가 있으면 다시 그린다. 여유가 없거나 메모리 경고가 오면 기본 렌더링으로 돌아간다. 장부를 펼쳐서 시간이 멈췄을 때는 [별도의 정지 화면](../Assets/Scripts/Atelier/PausedShop.cs)을 쓴다. 두 방법 모두 영업 시계와 판매 계산에 관여하지 않는다.

- [WorkshopPointerCheck](../Assets/Scripts/Atelier/WorkshopPointerCheck.cs)는 Unity 안에서 입력 처리부터 눌린 화면의 픽셀을 읽을 때까지 잰다. 운영체제의 입력 대기와 실제 디스플레이 지연은 포함하지 않는다.
- [shop_input.py](../Tools/CI/shop_input.py)는 빈 저장 폴더, 가상 X11 화면과 전용 오디오 장치에 일반 플레이어를 띄운다. 테스트 모드나 시간 가속 없이 설정 버튼을 누르는 포인터 이벤트부터 40×40 영역이 어두워질 때까지 잰다. 밖으로 끌어서 취소한 뒤 마지막 한 번만 열거나 닫는다. 가상 화면 결과에는 소프트웨어 렌더링의 부하가 포함된다. 실기에서 엄지로 누르는 검사는 별도다.

- `opening`은 새 가게에서 첫 판을 굽고 테이블 구매 전후로 미리보기와 배치, 진열 상태를 확인한다. `decisions`는 치즈빵 가격을 올렸다 되돌리고 메뉴를 한 종으로 줄인다. 두 번의 손님 반응과 되돌리기 전후를 화면 녹화와 임시 저장 폴더에서 확인한다. 게임에 장부나 시각을 주입하지 않는다. 녹화와 함께 `journey.tsv`에 HUD가 보인 뒤 지난 시간과 원본 영상 시각을 남긴다.

## 다시 확인하기

프로젝트 루트에서 Linux 플레이어와 빈 출력 경로를 지정한다. 화면 수집에는 Xvfb가 필요하다. 별도 포인터 실험에는 Python 3, NumPy, Pillow, python-xlib, XTest와 PulseAudio 도구가 필요하고 영상에는 FFmpeg도 쓴다. 기기용 압축본은 iOS 시뮬레이터 작업의 `ios-interface`다.

```sh
bash Tools/CI/check_interface.sh "$build" "$reference"
python3 Tools/CI/compare_interface.py "$reference" "$phone" comparison.tsv
python3 Tools/CI/shop_input.py "$build/CheeseCatBakery.x86_64" "$opening" opening
python3 Tools/CI/shop_input.py "$build/CheeseCatBakery.x86_64" "$decisions" decisions
python3 Tools/CI/shop_input.py "$build/CheeseCatBakery.x86_64" "$latency" latency
```

[목록](../Tools/CI/ui_states.tsv)의 각 행은 파일명과 예상 화면의 쌍이다. [WorkshopInterfaceCheck](../Assets/Scripts/Atelier/WorkshopInterfaceCheck.cs)는 프리팹과 재질, 글꼴, 버튼, 간격과 주 행동 수를 확인한다. 글자가 찍힌 화면과 글자만 걷어 낸 화면을 비교해 가장 약한 대비와 해당 글자를 남긴다. `ui_review.py`가 원본 PNG와 측정표를 점검하고, `compare_interface.py`가 두 벌을 대조한다. 다음 검수 때는 같은 형식의 이전 비교표를 `--baseline`으로 넘겨 어떤 상태가 바뀌었는지 확인한다. 글이 어울리는지, 손가락이 대상을 가리는지, 빵과 고양이의 그림에 문제가 있는지는 화면과 플레이로 다시 본다.
