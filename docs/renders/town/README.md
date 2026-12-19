# 마을 P1 캡처

[마을 씬·카메라 P1](../../town-camera-p1.md)의 화면이다. [체크리스트](../../town-camera-p1-checklist.md) 4-6("띠·계단·도형 테두리 0")은 자동 검사가 일부만 보므로 이 캡처를 눈으로 봐야 한다.

- 출처: [CI 실행 50499371957](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/50499371957)(커밋 `7de0ffc`)의 3D player smoke. Unity Linux 플레이어가 `-town-check`로 [정해진 동선](../../../Assets/Scripts/Town/TownCheck.cs)을 따라 직접 찍었다.
- 형식: 검사가 쓰는 검수용 JPEG(품질 86) 그대로다. 다시 인코딩하지 않았다. 무손실 PNG는 CI의 `workshop-frames` 아티팩트에 있다(보관 3일).
- 파일 해시는 [SHA256SUMS](SHA256SUMS)에 있다.
- **실기기에서 찍은 화면이 아니다.** CI의 소프트웨어 렌더링이다.

| 컷 | 화면 | 640×360 | 852×393 |
|---|---|---|---|
| 01 | 처음 화면. 섬 가운데, 배율 1.0. 안개 없음 | [town-01-home](640x360/town-01-home.jpg) | [town-01-home](852x393/town-01-home.jpg) |
| 02 | 가장 멀리(배율 0.8) | [town-02-zoom-out](640x360/town-02-zoom-out.jpg) | [town-02-zoom-out](852x393/town-02-zoom-out.jpg) |
| 03 | 가장 가까이(배율 2.6). 손가락 아래 지점이 고정된 채 확대 | [town-03-zoom-in](640x360/town-03-zoom-in.jpg) | [town-03-zoom-in](852x393/town-03-zoom-in.jpg) |
| 04 | 오른쪽 끝에서 손가락으로 더 당긴 순간. 초과 1.598(상한 1.6) | [town-04-edge-pull](640x360/town-04-edge-pull.jpg) | [town-04-edge-pull](852x393/town-04-edge-pull.jpg) |
| 05 | 손을 뗀 뒤. 경계로 돌아와 멈춤(초과 0) | [town-05-edge-rest](640x360/town-05-edge-rest.jpg) | [town-05-edge-rest](852x393/town-05-edge-rest.jpg) |
| 06 | 위쪽 끝에서 멈춤. 세로 범위 1.3배의 끝 | [town-06-top-rest](640x360/town-06-top-rest.jpg) | [town-06-top-rest](852x393/town-06-top-rest.jpg) |
| 07 | 밤, 처음 화면 | [town-07-night-home](640x360/town-07-night-home.jpg) | [town-07-night-home](852x393/town-07-night-home.jpg) |
| 08 | 밤, 아래쪽 끝 | [town-08-night-edge](640x360/town-08-night-edge.jpg) | [town-08-night-edge](852x393/town-08-night-edge.jpg) |

## 같은 실행에서 잰 값

| 값 | 640×360 | 852×393 |
|---|---|---|
| 조각 / 삼각형 | 162 / 1,168,712 | 162 / 1,168,712 |
| 01~03, 07: 맑은 화면 비율 | 100% | 100% |
| 맑은 픽셀에서 안개 켬/끔 차이(8컷) | 0 | 0 |
| 짙은 안개 안 이웃 픽셀 단차 > 3단계(8컷) | 0 (최대 1단계) | 0 (최대 1단계) |
| 셰이더 마스크와 Core 외곽 일치 | 99.6~100% | 99.7~100% |
| 04 초과 → 05 초과 | 1.598 → 0.000 | 1.598 → 0.000 |
| 렌즈와 Core 투영 차이 | 0.001px | 0.001px |
| 멈춘 카메라의 블러 다시 그리기 | 0회 | 0회 |
| 소프트웨어 렌더링 프레임 시간(기기 수치 아님) | 52ms | 69ms |

## 볼 것

- 안개 가장자리에 띠, 계단, 조각 모양 테두리가 보이는가(04, 05, 06, 08).
- 땅: 승인된 언덕 모델의 그림을 넓게 펼친 잔디다. 길과 광장 바닥이 없다.
- 06, 08: 세로 1.3배의 끝에는 건물 없는 잔디와 안개만 보인다.
- 02 아래쪽의 흰 고양이 등대(`hamlet_cat_lighthouse`)는 원본 모델에 그림이 없어 점토색 그대로다.

## 다시 찍어야 하는 경우

- 배치(`Tools/Migration/derive_town.mjs`), 섬 윤곽, 안개 수치, 땅을 바꾸면 전부 다시 찍는다.
- 길·광장 바닥이나 HUD가 생기면 전부 다시 찍는다.
