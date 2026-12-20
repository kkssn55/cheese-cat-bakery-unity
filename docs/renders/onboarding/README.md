# 첫 3분 안내 대표 렌더

[PR #15](https://github.com/kkssn55/cheese-cat-bakery-unity/pull/15)에서 후속으로 남긴 대표 컷이다. [안내 문서](../../bakery-loop.md)의 "첫 3분 안내" 절에 대응한다.

- 출처: [CI 실행 50476515165](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/50476515165)의 3D player smoke. Unity Linux 플레이어가 [안내 동선](../../../Assets/Scripts/Atelier/WorkshopLessonCheck.cs)을 따라 직접 찍었다.
- 게임 상태: `lesson-02`~`04`와 `lesson-11-free`를 빼면 main `cdd8b32`(PR #17 병합 후)과 같다. `lesson-11-free`는 PR #21(가게 투자) 뒤의 화면이고, `lesson-02-order`·`03-oven`·`04-assist`는 주문 말풍선에 빵 그림이 생긴 뒤의 화면이다(아래 두 줄 참고). 화분은 계산대 앞 끝에 있고 행동 버튼은 아래 가운데에 있다. 이 실행의 커밋은 여기에 문서와 로그 출력만 더한 것이다.
- 형식: 검사가 쓰는 검수용 JPEG(품질 80) 그대로다. 다시 인코딩하지 않았다. 무손실 PNG는 CI의 `workshop-frames` 아티팩트에 있다.
- 공유 카드 `first-shift.png`는 **공유하기**를 눌렀을 때 저장되는 파일 그대로다.
- `lesson-11-free`는 정산 카드에 **가게 투자** 버튼([투자 화면](../../bakery-loop.md#가게-투자-이슈-14))이 생겨 [CI 실행 50542756364](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/50542756364)에서 다시 찍었다. 나머지는 그대로다.
- `lesson-02-order`, `lesson-03-oven`, `lesson-04-assist`는 [주문 말풍선에 빵 그림](../../bakery-loop.md#주문-말풍선-빵-그림-이슈-14)이 생겨 [CI 실행 50580528316](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/50580528316)에서 다시 찍었다. 말풍선이 넓어지고 치즈빵 그림이 들어간 것 말고는 같은 장면이다.
- 파일 해시는 [SHA256SUMS](SHA256SUMS)에 있다.
- 실기기에서 찍은 화면이 아니다.

| 시점 | 화면 | 640×360 | 852×393 |
|---|---|---|---|
| 0:00 | 시작 화면. 이름과 털색을 고르는 카드 | [lesson-01-profile](640x360/lesson-01-profile.jpg) | [lesson-01-profile](852x393/lesson-01-profile.jpg) |
| 0:15 | 첫 손님의 치즈빵 1개 주문. 아래 안내 띠 | [lesson-02-order](640x360/lesson-02-order.jpg) | [lesson-02-order](852x393/lesson-02-order.jpg) |
| 0:30 | 반죽을 든 채 오븐으로. 안내 띠 "오븐에 넣어요" | [lesson-03-oven](640x360/lesson-03-oven.jpg) | [lesson-03-oven](852x393/lesson-03-oven.jpg) |
| 0:30 | 첫 꺼내기 보정 구간(4.9초). 꺼내기 버튼이 민트색, 안내 띠 "지금 꺼내요!" | [lesson-04-assist](640x360/lesson-04-assist.jpg) | [lesson-04-assist](852x393/lesson-04-assist.jpg) |
| 0:45 | 빵을 들고 계산대로. 안내 띠 "손님께 건네요" | [lesson-05-serve](640x360/lesson-05-serve.jpg) | [lesson-05-serve](852x393/lesson-05-serve.jpg) |
| 1:00 | 첫 판매 직후. 판매 골드 17, 안내 띠 "곧 첫 정산해요" | [lesson-06-payday](640x360/lesson-06-payday.jpg) | [lesson-06-payday](852x393/lesson-06-payday.jpg) |
| 1:00 | 첫 판 정산 카드. 버튼은 **첫 선물 받기** | [lesson-07-receipt](640x360/lesson-07-receipt.jpg) | [lesson-07-receipt](852x393/lesson-07-receipt.jpg) |
| 1:20 | 첫 영업 선물 40골드와 **화분 놓기**. 화분은 아직 없음 | [lesson-08-pot](640x360/lesson-08-pot.jpg) | [lesson-08-pot](852x393/lesson-08-pot.jpg) |
| 2:00 | 화분이 놓인 뒤 꾸미기 보상 30골드 | [lesson-09-decor](640x360/lesson-09-decor.jpg) | [lesson-09-decor](852x393/lesson-09-decor.jpg) |
| 2:20 | 첫 영업 카드. **공유하기**와 **다음에** | [lesson-10-share](640x360/lesson-10-share.jpg) | [lesson-10-share](852x393/lesson-10-share.jpg) |
| 3:00 | 일반 정산 카드로 복귀. **가게 투자**와 **다음 판 시작** | [lesson-11-free](640x360/lesson-11-free.jpg) | [lesson-11-free](852x393/lesson-11-free.jpg) |
| 2:20 | 저장되는 공유 카드 | [first-shift](640x360/first-shift.png) (282×188) | [first-shift](852x393/first-shift.png) (310×207) |

## 다시 찍어야 하는 경우

- 화분 자리, 행동 버튼 자리, 안내 띠 자리가 바뀌면 `lesson-02`~`06`과 `lesson-09`~`11`을 다시 찍어야 한다. PR #17 병합 때 한 번 다시 찍었다.
- [공유 라벨 결정](../../share-label-decision.md)에 따라 버튼 문구가 바뀌면 `lesson-10-share`를 다시 찍어야 한다.
