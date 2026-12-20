# 주문 말풍선 빵 그림 대표 렌더

[이슈 #14](https://github.com/kkssn55/cheese-cat-bakery-unity/issues/14)의 "말풍선 빵 그림"에 대응한다. [안내 문서](../../bakery-loop.md#주문-말풍선-빵-그림-이슈-14)의 같은 이름 절에 설명이 있다.

- 출처: [CI 실행 50580528316](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/50580528316)(`4aacae6`)의 3D player smoke. Unity Linux 플레이어가 [말풍선 동선](../../../Assets/Scripts/Atelier/WorkshopBubbleCheck.cs)을 따라 직접 찍었다.
- 게임 상태: 빵을 모두 산 가게의 1일째 1판. 손님 한 명이 계산대에서 그 빵을 주문한 순간이다.
- 형식: 전체 화면은 검사가 쓰는 검수용 JPEG(품질 80) 그대로다. `-close.png`는 같은 프레임에서 말풍선과 그 둘레 4픽셀만 잘라 낸 무손실 PNG다. 둘 다 다시 인코딩하거나 확대하지 않았다.
- 파일 해시는 [SHA256SUMS](SHA256SUMS)에 있다.
- 실기기에서 찍은 화면이 아니다.

| 주문 | 640×360 | 말풍선만 | 852×393 | 말풍선만 |
|---|---|---|---|---|
| 치즈빵 주세요 | [bubble-cheese](640x360/bubble-cheese.jpg) | [close](640x360/bubble-cheese-close.png) | [bubble-cheese](852x393/bubble-cheese.jpg) | [close](852x393/bubble-cheese-close.png) |
| 크루아상 2개 | [bubble-croissant](640x360/bubble-croissant.jpg) | [close](640x360/bubble-croissant-close.png) | [bubble-croissant](852x393/bubble-croissant.jpg) | [close](852x393/bubble-croissant-close.png) |
| 딸기 케이크 주세요 | [bubble-cake](640x360/bubble-cake.jpg) | [close](640x360/bubble-cake-close.png) | [bubble-cake](852x393/bubble-cake.jpg) | [close](852x393/bubble-cake-close.png) |
| 멜론빵 3개 | [bubble-melon](640x360/bubble-melon.jpg) | [close](640x360/bubble-melon-close.png) | [bubble-melon](852x393/bubble-melon.jpg) | [close](852x393/bubble-melon-close.png) |
| 바게트 주세요 | [bubble-baguette](640x360/bubble-baguette.jpg) | [close](640x360/bubble-baguette-close.png) | [bubble-baguette](852x393/bubble-baguette.jpg) | [close](852x393/bubble-baguette-close.png) |
| 초코 도넛 주세요 | [bubble-donut](640x360/bubble-donut.jpg) | [close](640x360/bubble-donut-close.png) | [bubble-donut](852x393/bubble-donut.jpg) | [close](852x393/bubble-donut-close.png) |

## 이 실행에서 잰 값

그림이 있는 프레임과, 같은 순간 그림만 뺀 프레임을 픽셀로 비교한 값이다(`Bakery bubble shot`).

| 크기 | 주문 | 글자 크기 | 그림 크기 | 그림 픽셀 비율 | 평균 색 차이 | 네 변까지의 틈(왼·오른·아래·위) | 칸 밖 번짐 |
|---|---|---:|---|---:|---:|---|---:|
| 640×360 | 치즈빵 주세요 | 15px | 33.0×26.9px | 71% | 197 | −0.3, 0.2, 0.4, 1.5px | 0 |
| 640×360 | 크루아상 2개 | 15px | 33.0×23.7px | 67% | 253 | 0.7, 0.2, −0.2, −0.1px | 0 |
| 640×360 | 딸기 케이크 주세요 | 13px | 30.5×30.1px | 53% | 225 | 0.5, 0.0, 0.0, 0.1px | 0 |
| 640×360 | 멜론빵 3개 | 15px | 33.0×26.0px | 70% | 125 | 0.7, 0.2, 1.0, 0.1px | 0 |
| 640×360 | 바게트 주세요 | 15px | 31.5×30.1px | 54% | 227 | 0.0, 0.5, 0.0, 0.1px | 0 |
| 640×360 | 초코 도넛 주세요 | 15px | 33.0×28.6px | 73% | 319 | 0.7, 0.2, 0.3, 0.4px | 0 |
| 852×393 | 치즈빵 주세요 | 16px | 36.2×29.5px | 71% | 198 | 0.4, −0.2, 0.2, 1.3px | 0 |
| 852×393 | 크루아상 2개 | 16px | 36.2×26.0px | 68% | 255 | 0.4, −0.2, 0.5, 0.5px | 0 |
| 852×393 | 딸기 케이크 주세요 | 14px | 33.5×33.1px | 52% | 229 | 0.1, 0.4, 0.0, 0.1px | 0 |
| 852×393 | 멜론빵 3개 | 16px | 36.2×28.6px | 70% | 125 | 0.4, −0.2, 0.8, 0.8px | 0 |
| 852×393 | 바게트 주세요 | 16px | 34.6×33.1px | 54% | 228 | 0.6, 0.0, 0.0, 0.1px | 0 |
| 852×393 | 초코 도넛 주세요 | 16px | 36.2×31.4px | 73% | 319 | 0.4, 0.8, 0.2, 0.2px | 0 |

- **그림 픽셀 비율**: 그림을 넣었을 때 세 색 채널 차이의 합이 60 이상 바뀐 픽셀이 그림 칸에서 차지하는 비율이다. 기준은 40% 이상이다. 바게트는 칸을 비스듬히 가로지르고, 딸기 케이크의 흰 크림은 종이와 색이 비슷해 다른 빵보다 낮다.
- **평균 색 차이**: 그 픽셀들의 차이 합의 평균(0~765)이다. 판정 기준은 아니고 참고값이다. 멜론빵이 가장 낮다(125). 원화가 연한 노랑이라 크림색 종이 위에서 다른 빵보다 옅게 보인다.
- **틈**: 그림 칸의 각 변에서 그림의 첫 픽셀까지의 거리다. 기준은 2픽셀(또는 그 변 길이의 5%) 이내다. 한쪽이 잘린 그림은 이 값이 커진다. 음수는 변에 걸친 픽셀까지 그려졌다는 뜻이다.
- 가장 작은 그림은 1080 높이 기준 91.5×71.1px(640), 92.0×71.4px(852)이고 기준은 긴 변 72px, 짧은 변 48px 이상이다. 말풍선의 가장 작은 글자는 1080 기준 39.0px(640), 38.5px(852)이고 기준은 30px 이상이다.
- 같은 배치 검사가 이 실행의 주문이 보이는 다른 모든 플레이 화면에서도 돌았다(크기마다 24번).

## 다시 찍어야 하는 경우

- 말풍선 종이(`speech.png`), 빵 원화 여섯 장, 말풍선 크기나 그림·글자 칸의 자리가 바뀌면 이 폴더 전체를 다시 찍어야 한다.
- 주문 말풍선이 보이는 다른 대표 렌더도 함께 바뀐다: [첫 주문과 굽기](../../bakery-loop.md#매장-검수용-화면), 줄 선 손님 8장, [가게 투자](../../bakery-loop.md#가게-투자-이슈-14)의 `invest-order`, [첫 3분 안내](../onboarding/README.md)의 `lesson-02`~`04`.
