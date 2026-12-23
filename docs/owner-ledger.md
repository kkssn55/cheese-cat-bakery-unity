# 오늘 팔 빵과 내일 남길 돈

[8일 차부터 열리는 달력과 시즌, 새 경영 화면](season-counter.md)

[첫 영업부터 증축까지 · 1분 38초](renders/management/open-to-expand.webm)

[첫날 플레이 검사](../Assets/Scripts/Atelier/WorkshopStoreCheck.cs)의 `TradingDay`를 로컬 Linux Unity 플레이어에서 852×393으로 녹화했다. 처음부터 치즈냥 식빵과 버터롤을 골라 굽는 예시다. 아래의 추천 장보기와는 빵 종류가 다르다. 음성 없이 메뉴를 읽는 시간은 늘리고 반복 생산은 빠르게 돌렸다. 마지막 대기는 생략해도 게임 안에서 150초는 전부 진행한다.

| 영상 구간 | 볼 것 |
| --- | --- |
| 시작~20초 | 500G로 오늘의 목표·예보·가격표를 보고 첫 재료를 산다. |
| 20~45초 | 치즈냥 식빵에 달걀을 더 넣으면 조합창이 뜬다. **레시피대로**를 누른 뒤 반죽하고 굽는다. |
| 45초~1분 19초 | 버터롤로 메뉴를 바꾸고 예산을 맞춰 준다. 6개를 팔고 빵 3개를 남긴다. |
| 1분 20초~끝 | 매출 720G에서 원가 420G를 빼면 순이익 300G다. 3개는 간식으로 돌린다. 두 번째 오븐의 600G 견적을 보고 돌아와, 보상은 남겨 두고 800G 중 400G를 본점 증축에 쓴다. 다음 날엔 400G와 창가 테이블 두 개가 남는다. |

개점 전 **경영**을 열면 이번 행사의 주문과 남은 재료를 볼 수 있다. 첫날은 산책 손님들이 식빵을 찾는다. 버터롤은 오늘의 인기 메뉴다. 추천 재료비 195G로 두 종류를 세 개씩 준비하면 305G가 남는다. 영업은 시작 버튼을 눌러야 흐른다.

| 준비 | 마감 |
| --- | --- |
| ![행사와 가게 경영](renders/management/90-desk-852.png) | ![둘째 날 소풍 단체 주문을 받은 장부](renders/management/122-outing-receipt-852.png) |

## 아침에 내리는 세 가지 결정

1. **가격 조정**에서 빵마다 기본가의 80%, 100%, 120% 중 하나를 고른다. 세 값마다 남은 주문 중 팔릴 빵의 개수와 예상 이익이 나온다. 계산 담당이 있으면 깎아 줄 값까지 센다. 저장 후 다시 열어도 같은 주문이다. 버터롤을 90G에서 108G로 올린 사례에서는 한 개당 재료 차익이 50G에서 68G로 늘고, 계산 담당이 없으면 남은 여덟 명 중 네 명만 108G에 산다.
2. **재료 창고**에서 소진·부족·오늘까지 수량과 폐기 위험액을 본다. 밀가루 8G는 5일, 우유 9G는 2일, 달걀 10G는 3일 보관한다. 빵 아홉 종의 전용 재료도 각각 2~5일이다. 사 온 날이 첫날이고 기한이 가까운 재료부터 쓴다. 같은 밀가루를 두 종류의 빵에 동시에 쓸 수 없다. 식빵 한 개분을 사둔 상태라면 치즈냥 식빵에 필요한 우유와 치즈만 42G에 채운다. 반죽 원가는 여전히 50G이고 17G어치 꿀이 남는다.
3. **직원 배치**와 **좌석 꾸미기**로 오늘의 주문에 대비한다. 구입한 가구는 준비 중 테이블에 놓아야 적용된다. 본점을 두 번 넓히면 창가 테이블이 한 개에서 세 개로 늘어난다. 긴 의자는 두 접시를 모두 차려야 다음 회전까지의 시간이 흐른다. 예약한 접시는 계산대·지점·위탁에서 가져갈 수 없다.

| 가구 | 구입 | 좌석 | 체류 | 최대 회전 | 만족도 | 접시당 팁 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 기본 | 0G | 1 | 35초 | 1 | 0 | 0G |
| 긴 의자 | 180G | 2 | 18초 | 2 | +5 | 0G |
| 꽃병 | 160G | 1 | 32초 | 2 | +12 | 12G |
| 독서등 | 240G | 1 | 10초 | 4 | +3 | 5G |

### 식빵 네 개를 창가에서만 판다면

[가구별 판매 실험](../Assets/Tests/EditMode/DiningRoomCoreTests.cs)에서는 미리 구운 식빵 네 개를 들고 500G에서 시작한다. 계산대 손님은 다른 빵을 찾게 하고 창가 한 테이블에만 55G짜리 식빵을 낸다. 좌석을 모두 채우고 다음 손님을 받을 때마다 기다려야 한다. 식빵 네 개의 원가 100G는 당일 손익에 들어가고, 가구 구입은 투자로 따로 기록한다.

| 가구 | 판매량 | 팁 포함 매출 | 순이익 | 가구 구입 후 마감 잔액 |
| --- | ---: | ---: | ---: | ---: |
| 기본 | 1개 | 55G | −45G | 555G |
| 긴 의자 | 4개 | 220G | +120G | 540G |
| 꽃병 | 2개 | 134G | +34G | 474G |
| 독서등 | 4개 | 240G | +140G | 500G |

독서등으로는 매출이 가장 높았다. 같은 네 접시를 내도 긴 의자는 마련하는 데 60G 덜 들어 첫날 잔액은 오히려 40G 더 많다. 다음 날에도 산 가구가 그대로 남아 있으면 둘의 차이를 팁으로 좁힐 수 있다.

### 가격만 바꾸면 얼마나 남을까

첫날 500G로 식빵 세 개분을 75G에 샀다. 다른 빵을 굽지 않고, 황금빵 시간이 끝나고 나서 진열했다. 할인 응대, 직원, 가구 구입과 목표 보상 수령 없이 같은 영업을 반복했다. 구매 가능 인원은 개점 전 식빵 주문 여덟 건을 대상으로 하고, 실제 판매는 준비한 세 개가 한도다.

| 식빵 가격 | 구매 가능 | 실제 판매 | 매출 | 순이익 | 만족도 | 다음 날 평판 | 남긴 간식 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 44G | 8/8 | 3개 | 132G | 57G | 95 | 54 | 0 |
| 55G | 6/8 | 3개 | 165G | 90G | 87 | 54 | 0 |
| 66G | 3/8 | 1개 | 66G | −9G | 40 | 47 | 2 |

66G일 때 처음 세 손님 중 두 명이 떠난다. 뒤이어 다른 빵을 찾는 손님에게 내줄 상품이 없어 남은 식빵 두 개도 그날은 팔리지 않는다. [같은 조건을 재현하는 검사](../Assets/Tests/EditMode/ShopGuestsCoreTests.cs)에서 저장 후 다음 날의 잔액, 평판과 가격표까지 확인한다.

## 영업 중에 생기는 일

150초 동안 빠르게 구워 많이 팔지, 갓 구운 빵을 2초 안에 꺼내 25%를 더 받을지 선택한다. 조합창과 장부를 읽는 동안은 영업과 조리가 멈춘다. 이동 명령까지 합친 재료가 넘치면 창 안에서 양을 바꾸거나 빵을 바꿀 수 있다. 창을 취소하면 원래 작업으로 돌아간다.

| 손님 | 좋아하는 빵 | 보통 예산 | 인내심 | 평가에 유리한 조건 |
| --- | --- | ---: | ---: | --- |
| 출근길 삼색이 | 식빵 | 100% | 10초 | 서둘러 전달 |
| 이웃 | 오늘의 빵 | 130% | 15초 | 간판 메뉴 |
| 독서가 | 인기 메뉴 | 110% | 24초 | 유행하는 빵 |
| 학생 | 버터롤 | 초반 100%, 이후 80% | 18초 | 할인 |
| 미식가 | 치즈냥 식빵 | 120% | 30초 | 황금빵 |

세 명씩 0·18·39·64·84초부터 입장한다. 앞 손님을 먼저 보낸다. 선호와 실제 주문은 다를 수 있다. 싸게 팔면 만족도 +8, 비싸게 팔면 −12에 개인별 조건과 기다린 시간이 더해진다. [줄에서 기다린 시간](line-wait.md)도 들어간다. 빵이 준비됐는데 예산이 모자라고 계산 담당도 그 값까지 깎아 줄 수 없으면 손님이 흥정한다. 응대 시간 안에 가격을 맞추거나 다른 빵을 권할 수 있다. 재료가 없어 기다리는 동안에는 흥정 시간이 줄지 않는다.

| 5일 주기 | 매장에 미치는 영향 |
| --- | --- |
| 산책 모임 | 날씨에 맞는 빵을 산 세 손님 만족도 +5 |
| 소풍 단체 | 세 명이 인기 메뉴에 120%까지 지불 |
| 목장 직송 | 그날 산 우유 한 개당 3G, 최대 10개까지 마감 때 환급 |
| 동네 축제 | 세 명이 오늘의 빵에 120%까지 지불 |
| 하굣길 | 세 명이 버터롤을 72G까지 구매 |

직원은 한 명당 실제 근무 5초에 1G를 받는다. 하루 종일 일하면 30G이며 보유금과 환급액 안에서 지출한다. 근무 4초에 피로 1점이 쌓이고 실적에도 피로가 붙는다. 50점과 80점에서 효율이 100%에서 80%, 60%로 떨어진다. 제빵 담당은 반죽을 1.5초에서 1.0~1.2초로 줄인다. 서빙 담당은 황금빵 기회가 끝난 빵을 진열한다. 계산 담당은 손님 예산에 맞춰 받으며 피곤하면 늦어진다. 8일 차부터는 가격표에서 한 단계까지만 깎는다. 재고 담당은 효율 100% 기준 20초마다 기한이 다 된 재료 중 비싼 것부터 한 개씩 살린다. 쉬면 초당 2점, 다음 날 20점 회복한다.

## 정산과 성장

- 순이익은 매출 + 목장 환급 − 사용 재료비 − 인건비 − 폐기 원가다. 8일 차부터는 재료 시세 차액과 오븐 수리비도 넣는다. 행사 매출은 총매출 안에 들어 있다. 마감 때 남는 빵은 간식이 되며 사용 원가를 두 번 빼지 않는다. 인기 빵은 판매량, 동률이면 매출로 가린다. 이익을 보고 **확장**을 누르거나 **내일 준비**로 넘어간다.
- 예를 들어 소풍 날 9개를 팔아 975G를 받았다. 이 중 단체 손님이 낸 돈이 450G다. 재료비가 375G이고 인건비와 폐기가 없으면 순이익은 600G다. 아래의 목장 직송 사례는 별도 저장이다. 매출 144G에 환급 9G를 더하고 재료비 80G, 인건비 35G를 빼면 38G가 남는다.
- 평판은 50에서 시작한다. 마감 만족도 85점 이상이면 +4, 75점부터 +2, 65점부터 +1, 50점부터 −1, 그 아래는 −3이다. 평가가 없으면 변하지 않는다. 줄에서 기다리다 떠난 손님도 35점짜리 평가를 남긴다. 8일 차부터 평판이 80을 넘은 가게는 [더 까다로운 기준](season-counter.md#평판이-오르고-내리는-기준)을 쓴다. 다음 날 평판 60이면 한 명, 80이면 두 명 더 찾아온다.
- 첫 판매 10G, 인기 메뉴 두 개 15G, 순이익 목표 달성 25G가 일일 보상이다. 첫 순이익 목표는 150G다. 세 가지를 모두 달성하면 단골이 한 명 늘고 다음 날부터 단골 한 명당 방문객이 한 명, 순이익 목표가 50G씩 늘어난다. 단골은 네 명까지다. 7영업일에 35개 판매하면 100G, 인기 메뉴 두 개를 판 날이 3일이면 75G를 받는다. 첫 증축 50G, 첫 채용 75G, 평판 60 달성 100G, 첫 지점 150G는 각 한 번이다. 수령 전 돈은 이월되며 영업이익에 넣지 않는다.
- 마감 장부의 **50G 받기**를 한 번 누르면 바로 지급된다. 둘째 날 소풍 예시에서는 보유금이 1,475G에서 1,525G로 늘어난다. 순이익은 그대로 600G다. 버튼은 같은 자리에 **50G 받음**으로 바뀐다. 다시 눌러도, 장부를 다시 불러와도 보상은 한 번만 들어온다. 수령하지 않고 내일로 넘어가면 보유금 1,475G와 미수령 50G가 이어진다.

### 마감 뒤에 남은 재료

[이전 마감 장부](renders/management/devices/date-before-640.png)에서는 오늘 폐기한 우유와 내일 쓸 수 있는 버터가 모두 오늘 기한으로 읽혔다. 기한 계산은 마감할 때 한 번만 한다. [마감 재고](renders/management/117-losses-640.png)와 상세창에서는 우유 1개만 9G 손실로 기록하고 남은 버터 1개는 **내일까지**로 구분한다. 다음 날 창고를 열면 같은 버터가 **오늘까지**로 바뀌며 그날의 폐기 위험액은 15G다.

## 재투자 속도

500G로 시작해 같은 기준으로 60영업일을 운영한 별도 로컬 모의 플레이다. 준비 중 간판 메뉴 세 개분을 확보하고, 문을 연 뒤에는 맨 앞 손님이 찾는 빵을 한 판에 최대 세 개씩 구웠다. 지점에 보낼 수 있는 여분은 납품했다. 직원은 기본 배치로 일하고 창가석과 위탁 판매는 이용하지 않았다. 마감 때 보상을 받고 150G 이상을 남길 수 있으면 하루에 한 번 투자했다. 아래 간격은 새 조작을 시도한 주기다. 한 판 준비처럼 여러 동작이 이어지므로 사람이 누르는 횟수나 실제 소요 시간과는 다르다.

| 조작 시도 간격 | 계산대 판매 | 납품 | 매출 | 마감 뒤 잔액 |
| ---: | ---: | ---: | ---: | ---: |
| 1초 | 671개 | 394개 | 136,798G | 67,472G |
| 3초 | 620개 | 382개 | 116,132G | 49,629G |
| 5초 | 574개 | 373개 | 115,325G | 50,786G |
| 7초 | 503개 | 363개 | 102,995G | 40,857G |

네 경우 모두 1일째 증축, 2일째 고용, 3일째 두 번째 오븐, 4일째 첫 지점 순서로 커졌다. 증축·직원·지점 각 두 번, 오븐·반죽기·진열대 각 한 번을 합친 아홉 번의 투자가 9일째에 끝났다. 재투자가 빠르면 이후에 돈을 쓸 이유가 얼마나 남는지 확인할 필요가 있다. 가구와 레시피 값은 이 아홉 단계에 포함하지 않았다.

예를 들어 5초마다 조작한 경우 500G + 매출 115,325G + 환급 336G + 보상 4,925G − 재료 매입과 투자 66,940G − 급여 3,360G = 50,786G다. 각 경로에서 장부 복원 304회, 일일 잔액과 판매 수량 대조 60회를 통과했다.

## 복귀와 저장

영업 중 위탁을 켜 두고 매장이 조작 대기 상태일 때 자리를 비우면 30분에 한 개, 최대 4시간, 영업일 합계 여덟 개까지 판다. 기본가의 80%에 진열품을 먼저 내며 황금빵 가산이 붙는다. 진열품이 없고 제빵 담당이 있을 때는 진행 중인 반죽이나 굽기를 건드리지 않는 범위에서 남은 재료를 쓴다. 재고가 없으면 매출도 없다. 직원은 5분에 한 점씩 회복한다. 30분 미만은 요약창 없이 처리한다. 영업 시계와 빵 굽기는 멈춰 둔다.

저장 장부는 5형식이다. 1~4형식은 이전 재고의 원가와 구입 기록을 유지해 옮기고, 옮긴 날의 영업은 이전 규칙으로 마친다. [달력과 시즌](season-counter.md)은 다음 날부터, 아직 첫 주라면 8일 차부터 쓴다. 이미 수령한 목표 보상과 복귀 정산을 다시 지급하지 않는다. 마지막 처리 UTC보다 이른 시각은 무시한다. 기기 시각에 의존하므로 미래로 돌린 시계를 서버에서 검증하지는 않는다.

### 위탁을 마친 뒤 매장에서 남은 빵 팔기

[위탁 한도에 닿은 장면](renders/management/133-away-limit-852.png)은 식빵 10개와 500G로 시작한 별도 검사다. 4시간 뒤 식빵 8개를 44G씩 맡겨 팔면 보유금이 852G가 된다. 같은 영업일에 다시 30분 자리를 비웠을 때는 더 팔 수 없으므로 852G와 진열 재고 2개가 그대로다. 이전에는 이번 판매가 0개면 진열대가 비었다고 안내했다. 이제는 남은 수량과 오늘의 한도를 함께 표시한다. 창을 닫은 뒤 첫 매장 손님에게 한 개를 55G에 팔면 남은 빵 1개와 보유금 907G가 장부에 저장된다.

## 목도리 고양이의 자세

원본 모델의 높이 축은 로컬 Z이고 매장에 세운 뒤에는 Y다. 원본의 회전을 적용한 자세를 기준으로 머리·앞발·뒷발·꼬리 위치와 관절별 영향 범위를 구했다. 표면과 색상 원본은 같다. 아래는 매장과 동일한 관절을 적용하고 같은 카메라를 가까이 옮긴 검사용 장면이다.

| 수정 전 | 수정 후 |
| --- | --- |
| ![잘못된 축으로 기울어진 얼굴과 양발](renders/management/scarf-before.png) | ![정면을 보는 얼굴과 바닥에 닿은 양발](renders/management/scarf-after.png) |

실제 매장에서 다섯 손님이 주문을 기다리는 순간에 각 원본 모델 높이로 관절 위치를 나눠 측정한다. [플레이어 검사](../Assets/Scripts/Atelier/WorkshopManagementCheck.cs)는 얼굴 중심 관절 60~66%, 양발 관절 각 8%에서 오차 1%p 미만을 확인한다. 발바닥과 바닥 사이의 거리와는 다른 값이다.

## 저장 후 다시 열어 보기

### 실제 30분 뒤 다시 연 매장

Linux Unity 플레이어의 일반 매장을 852×393에서 마우스로 조작했다. [종료 직전](renders/management/devices/before-close-852.png) 저장한 2일 차 장부를 같은 사용자 폴더에서 30분 10초 뒤 새 화면으로 불러왔다. 이때 테스트 시각과 장부를 편집하지 않았다.

| 시점 | 보유금 | 누적 매출 | 진열한 황금 치즈냥 식빵 |
| --- | ---: | ---: | ---: |
| 가게 종료 | 611G | 420G | 2개 |
| [첫 복귀](renders/management/devices/return-852.png) | 731G | 540G | 1개 |
| 복귀창을 둔 채 다시 종료하고 실행 | 731G | 540G | 1개 |
| [복귀창을 닫은 뒤 손님에게 판매](renders/management/devices/after-return-852.png) | 881G | 690G | 0개 |

위탁 수입은 정가 120G의 80%인 96G에 황금빵 25%를 더한 120G다. 마지막 한 개는 손님에게 150G에 팔았다. 두 번 열린 복귀창의 픽셀은 같았고 영업 경과 시간은 모두 89,139ms였다.

### 같은 저장에서 직원에게 재고 맡기기

1. [둘째 날 마감](renders/management/devices/second-close-852.png)에서 6개를 팔아 매출 690G, 재료비 270G, 순이익 420G, 만족도 76점, 평판 54(+2)를 확인했다. 남은 재료 9G는 이익에서 빼지 않았다.
2. 보상 버튼을 두 번 누른 뒤 [상세 장부](renders/management/devices/cashbook-852.png)를 열었다. 첫 증축 50G와 당일 목표 50G가 한 번씩 들어와 881G가 981G가 됐다. 재시작 뒤 원래 버튼 위치를 다시 눌러도 잔액은 변하지 않았다.
3. [쿠키 고용](renders/management/devices/hire-852.png)에 350G를 쓰자 다음 날 아침 631G와 첫 고용 보상 75G가 따로 남았다. [계산대에 있는 쿠키](renders/management/devices/third-day-852.png)와 [당일 폐기 예정인 우유 1개](renders/management/devices/milk-852.png)를 확인했다.
4. [직원 수첩에서 재고 담당으로 변경](renders/management/devices/pantry-job-852.png)한 뒤 앱을 종료했다. [다시 연 3일 차](renders/management/devices/restored-role-852.png)에는 쿠키가 재료 선반 앞에 있고 우유 경고가 유지됐다. 근무 전이라 급여나 냉장 효과는 아직 적용되지 않았다.

### 구버전과 한도 확인

별도 Linux 플레이어에서 테스트용 사용자 폴더를 지정했다. 각 단계는 프로세스를 끝내고 같은 폴더에서 다시 시작했다. 기기 시각과 실제 이용자 데이터는 바꾸지 않았다. 경과 시간은 테스트 장부의 마지막 기록 시각으로 만들었다.

| 시험 | 결과 |
| --- | --- |
| 첫 버전 장부 열기 | `3396228`의 1형식으로 치즈냥 식빵 3개를 굽던 장부를 만들었다. 4형식으로 옮긴 뒤에도 25G와 남은 시간 5,223ms가 같았다. |
| [영업 중 4시간 10분 뒤 복귀](renders/management/devices/return-640.png) | 제빵 담당 피로 80, 식빵 12개분, 200G로 시작했다. 240분만 계산해 8개를 개당 44G에 판매했다. 매출 352G, 원가 200G, 잔액 552G, 남은 재료 4개분, 피로 32였다. |
| 복귀창에서 종료 | 다시 실행했을 때 안내창이 남고 잔액은 552G였다. 닫은 뒤 일시 정지와 재실행을 거쳐도 다시 받지 않았다. |
| 저장 오류 | 현재 장부가 깨진 경우 직전 사본에서 552G를 되찾았다. 더 높은 버전의 장부는 덮어쓰지 않았다. |

별도 로컬 검증에서 1형식 장부 85,747개를 Unity JSON으로 불러와 다시 저장하고 열었다. 오븐 사용 중 18,229개와 마감 후 768개를 포함해 복원 오류가 없었다. 운영 시뮬레이션은 96개 시작값으로 90일씩 진행했다. 8,640영업일 동안 잔액과 재고, 판매, 목표, 복귀 기록 등을 대조했다. 이 두 검증의 분량은 CI 단위 테스트 수에 포함하지 않았다.

## 화면 배율과 터치 확인

[검사 실행 지점](../Assets/Scripts/Atelier/WorkshopCheck.cs) · [글자·버튼·매장 동선 판정](../Assets/Scripts/Atelier/WorkshopStoreCheck.cs)

[장면별 최소 대비 665개](renders/management/screen-contrast.csv)는 아래 로컬 실행의 로그를 장면 번호 순으로 묶은 값이다. 일반 CI는 640×360과 852×393에서 전체 검사를 실행한다. 배율 검사는 Linux Unity 플레이어에서 경영 화면 133장씩을 별도로 재생한다. 가상 화면과 안전영역을 사용하므로 실제 iPhone, iPad의 제스처나 손맛은 별도로 확인해야 한다. 경영 화면을 [시즌에 맞춰 바꾼 뒤](season-counter.md)에는 CI의 두 해상도에서 161장을 다시 쟀고, 아래 세 배율은 바꾸기 전 화면의 기록이다.

- 조작 버튼의 짧은 변을 화면 배율로 나눠 44pt 이상인지 본다. 오븐과 작업대, 진열대, 창가 등은 가운데와 네 모서리, 변의 가운데 네 곳에서 손님이나 말풍선이 터치를 가로채는지 검사한다.
- 글자를 켠 장면과 끈 장면의 같은 위치를 대조해 글자색과 바탕색의 대비를 재고 최솟값 4.5를 지킨다. 글자 크기는 화면 높이 1,080px 환산 30px 이상, 보행 방향 차이는 45° 이하다.
- 재료 구입 창의 제목이 **부족분** 버튼 아래로 들어가던 경우를 고쳤다. 태블릿의 숨은 조합 구입 화면에서 최소 대비가 4.407에서 7.66으로 올랐다. 첫 수량 버튼과 **부족분** 사이, 제목과 **부족분** 사이가 실제로 벌어졌는지 확인한다. [수정 전](renders/management/devices/market-2160-before.png) · [수정 후](renders/management/devices/market-2160.png)

| 화면 | 배율 | 좌우 각각·하단 여백 | 최소 버튼 변 | 최소 대비 | 글자 환산 | 장면 |
| --- | --- | --- | ---: | ---: | ---: | ---: |
| [640×360](renders/management/81-queued-excess-640.png) | 1배 | 44·21pt | 47.08pt | 5.62 | 39.00px | 133/133 |
| [852×393](renders/management/122-outing-receipt-852.png) | 1배 | 59·21pt | 51.67pt | 5.57 | 38.47px | 133/133 |
| [1334×750](renders/management/devices/market-1334.png) | 2배 | 0·0pt | 52.08pt | 5.48 | 41.76px | 133/133 |
| [2556×1179](renders/management/devices/ovens-2556.png) | 3배 | 59·21pt | 51.67pt | 5.47 | 39.39px | 133/133 |
| [2160×1620](renders/management/devices/kitchen-2160.png) | 2배 | 0·20pt | 96.09pt | 5.47 | 35.33px | 133/133 |

두 차례 증축하고 2번 오븐을 사면 [오븐 두 대가 모두 돌아가는 모습](renders/management/devices/ovens-1334.png)을 볼 수 있다. 작업할 오븐을 직접 고르려면 위쪽 빵 그림을 누른다. 아직 굽고 있으면 상태를 알려 주고, 완성됐으면 꺼내기와 진열을 차례로 예약한다. 다섯 해상도에서 매장 보행 방향의 가장 큰 차이는 24°였다. 640·852 화면은 한 픽셀을 1pt로 놓은 기준 검사다.

같은 Linux 빌드에서 추가로 실행하는 예시다. `-bakery-check`도 함께 전달하면 원래의 전체 검사가 우선한다. 결과 PNG는 해상도별 출력 폴더 안의 `bakery`에 저장된다.

```bash
set -e
player="$PWD/build/StandaloneLinux64/CheeseCatBakery.x86_64"
for size in 1334x750 2556x1179 2160x1620
do
  export BAKERY_FRAMES="$PWD/check-$size"
  mkdir -p "$BAKERY_FRAMES"
  xvfb-run -a -s "-screen 0 2880x1800x24" "$player" \
    -force-glcore -screen-fullscreen 0 -screen-width "${size%x*}" \
    -screen-height "${size#*x}" -bakery-density-check -noaudio \
    -logFile "$BAKERY_FRAMES/player.log"
done
```

## 확인 자료

[21영업일 연속 검사](../Assets/Tests/EditMode/OwnerJourneyCoreTests.cs) · [과거 장부와 실제 화면 조작](../Assets/Scripts/Atelier/WorkshopManagementCheck.cs) · [가격과 방문](../Assets/Tests/EditMode/ShopGuestsCoreTests.cs) · [보관과 폐기](../Assets/Tests/EditMode/IngredientStockCoreTests.cs) · [가구](../Assets/Tests/EditMode/DiningRoomCoreTests.cs) · [근무](../Assets/Tests/EditMode/WorkforceCoreTests.cs) · [목표](../Assets/Tests/EditMode/BakeryGoalsCoreTests.cs) · [복귀](../Assets/Tests/EditMode/AwayTradeCoreTests.cs)

아래는 로컬 Linux Unity 플레이어에 이번 스크립트와 저장소 원본 리소스를 연결해 자동 조작으로 찍은 PNG다. CI에서 새로 빌드한 플레이어의 원본은 해당 실행의 `workshop-frames`에 있다. 실제 휴대폰의 터치 감각, 장시간 발열, 성장 속도와 재미는 별도 검수 대상이다. 가격 선택 폭, 임금, 가구 수치, 행사와 보상 한도는 플레이 테스트용 값이다.

| 화면 | 640×360 | 852×393 |
| --- | --- | --- |
| 첫날 아침([CI #159](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/51339317586)) | [640](renders/first-visit/2-morning-640.jpg) | [852](renders/first-visit/2-morning-852.jpg) |
| 첫 황금빵 | [640](renders/management/09-ready-640.png) | [852](renders/management/09-ready-852.png) |
| 500G로 시작한 날의 정산 | [640](renders/management/15-receipt-640.png) | [852](renders/management/15-receipt-852.png) |
| 400G 본점 증축 | [640](renders/management/51-new-wing-640.png) | [852](renders/management/51-new-wing-852.png) |
| 첫 증축 다음 날 | [640](renders/management/26-expanded-640.png) | [852](renders/management/26-expanded-852.png) |
| 이동 중 재료 초과 | [640](renders/management/81-queued-excess-640.png) | [852](renders/management/81-queued-excess-852.png) |
| 공유 재료를 뺀 구입비 | [640](renders/management/126-shared-flour-640.png) | [852](renders/management/126-shared-flour-852.png) |
| 구입 후 조합 재개 | [640](renders/management/127-resume-mix-640.png) | [852](renders/management/127-resume-mix-852.png) |
| 가게 경영 | [640](renders/management/90-desk-640.png) | [852](renders/management/90-desk-852.png) |
| 가격별 구매 인원과 마진 | [640](renders/management/94-buyers-640.png) | [852](renders/management/94-buyers-852.png) |
| 예산 초과 응대 | [640](renders/management/106-budget-640.png) | [852](renders/management/106-budget-852.png) |
| 손님 수첩 | [640](renders/management/91-reader-640.png) | [852](renders/management/91-reader-852.png) |
| 출근길 삼색이 | [640](renders/management/101-guest-Commuter-640.png) | [852](renders/management/101-guest-Commuter-852.png) |
| 이웃 흰냥이 | [640](renders/management/102-guest-Neighbour-640.png) | [852](renders/management/102-guest-Neighbour-852.png) |
| 안경 쓴 독서가 | [640](renders/management/103-guest-Reader-640.png) | [852](renders/management/103-guest-Reader-852.png) |
| 학생 검은냥이 | [640](renders/management/104-guest-School-640.png) | [852](renders/management/104-guest-School-852.png) |
| 목도리 미식가 | [640](renders/management/105-guest-Foodie-640.png) | [852](renders/management/105-guest-Foodie-852.png) |
| 오늘까지인 우유 | [640](renders/management/114-use-milk-640.png) | [852](renders/management/114-use-milk-852.png) |
| 폐기 내역 | [640](renders/management/117-losses-640.png) | [852](renders/management/117-losses-852.png) |
| 오늘 버린 우유의 수량과 비용 | [640](renders/management/130-milk-loss-640.png) | [852](renders/management/130-milk-loss-852.png) |
| 남긴 버터의 기한 | [640](renders/management/131-keep-butter-640.png) | [852](renders/management/131-keep-butter-852.png) |
| 다음 날 창고의 버터 | [640](renders/management/132-use-butter-640.png) | [852](renders/management/132-use-butter-852.png) |
| 가구 효과와 구입가 | [640](renders/management/96-bench-640.png) | [852](renders/management/96-bench-852.png) |
| 직원과 매장 | [640](renders/management/99-counter-640.png) | [852](renders/management/99-counter-852.png) |
| 직원 배치 | [640](renders/management/98-team-640.png) | [852](renders/management/98-team-852.png) |
| 피로와 휴식 | [640](renders/management/107-break-640.png) | [852](renders/management/107-break-852.png) |
| 근무 기록 | [640](renders/management/110-payroll-640.png) | [852](renders/management/110-payroll-852.png) |
| 일일·주간 목표 | [640](renders/management/111-goals-640.png) | [852](renders/management/111-goals-852.png) |
| 장기 목표 | [640](renders/management/112-career-640.png) | [852](renders/management/112-career-852.png) |
| 영업 전 행사 안내 | [640](renders/management/118-picnic-640.png) | [852](renders/management/118-picnic-852.png) |
| 소풍 단체 영업 | [640](renders/management/121-outing-640.png) | [852](renders/management/121-outing-852.png) |
| 행사 매출과 정산 | [640](renders/management/122-outing-receipt-640.png) | [852](renders/management/122-outing-receipt-852.png) |
| 보상 수령 후 재실행 | [640](renders/management/128-collected-640.png) | [852](renders/management/128-collected-852.png) |
| 혼자 운영할 때의 위탁 판매 | [640](renders/management/129-away-shelf-640.png) | [852](renders/management/129-away-shelf-852.png) |
| 위탁 한도와 남은 진열 수량 | [640](renders/management/133-away-limit-640.png) | [852](renders/management/133-away-limit-852.png) |
| 다음 날 아침 | [640](renders/management/123-morning-640.png) | [852](renders/management/123-morning-852.png) |
| 복귀 요약 | [640](renders/management/100-welcome-640.png) | [852](renders/management/100-welcome-852.png) |
| 직송 환급과 인건비 | [640](renders/management/108-receipt-640.png) | [852](renders/management/108-receipt-852.png) |
| 위탁 판매와 장부 | [640](renders/management/109-profit-640.png) | [852](renders/management/109-profit-852.png) |
