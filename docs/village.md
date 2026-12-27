# 개울가의 치즈 마을

매장 왼쪽의 **마을** 그림을 누른다. 첫날부터 갈 수 있다. 지점 장부에서 출발하려면 **매장 확장 → 지점 납품 → 마을 보기**를 누른다.

| 첫날의 시계탑과 정자 | 두 지점에 빵을 보낸 뒤 |
| --- | --- |
| ![가게가 열리기 전의 광장](renders/bakery/village-first-852.jpg) | ![역 앞점과 공원점의 오늘 납품 실적](renders/bakery/growth-street-852.jpg) |
| **역 앞을 지나는 길** | **그네가 보이는 공원** |
| ![역의 빵 진열대와 시계탑](renders/bakery/village-walk-852.jpg) | ![고양이 얼굴 모양의 카페와 그네](renders/bakery/village-park-852.jpg) |

[역에서 공원까지 8초 영상](renders/bakery/village.webm) · [매장의 마을 단추 위치](renders/bakery/village-entry-852.jpg)

| 지도에서 누를 곳 | 출점 전 | 출점 후 |
| --- | --- | --- |
| 분수 뒤 빨간 지붕의 본점 | 매장으로 돌아간다 | 매장으로 돌아간다 |
| 왼쪽 시계탑 옆 역 | 대합실에서 확장 조건을 확인한다 | 역 앞점에서 식빵을 납품한다. 하루 세 개까지 받는다 |
| 오른쪽 그네가 있는 공원 | 정자에서 확장 조건을 확인한다 | 공원점에서 치즈빵을 납품한다. 하루 다섯 개까지 받는다 |

건물과 아래 이름표가 같은 화면을 연다. **역 앞점 1/3**은 오늘 식빵 3개 중 1개를 보냈다는 뜻이다. 건물을 둘러보거나 장부를 열어도 돈이 나가지 않는다. [확장과 납품](shop-growth.md)에서 출점 비용과 자동 납품 기준을 확인할 수 있다.

**둘러보기**를 누르면 간판이 사라진다. 손가락 하나로 지도를 끌고 두 손가락으로 확대한다. 마우스는 드래그와 휠을 쓴다. **마을 지도**를 누르면 세 건물이 다시 한눈에 들어온다. 닫기는 산책에서 지도로, 지도에서 출발했던 매장이나 지점 장부로 돌아간다.

## 가게와 이어지는 방식

- [광장](../Assets/Scripts/Atelier/Village.cs)은 매장과 같은 `Main` 씬 안에 있다. 처음 들어갈 때 만들고 다시 열 때 재사용한다. 출점 수가 바뀌면 역과 공원의 건물을 바꾼다. 매장 창과 같은 방식으로 영업 시계는 지도를 닫을 때까지 멈춘다. 화덕의 남은 시간, 그릇, 이동 순서와 손님의 대기 시간이 그대로 이어진다.
- 분수 양쪽과 다리를 걷는 고양이 세 마리는 이웃이다. 매출과 목표에 들어가지 않는다. 화면을 닫으면 산책도 멈춘다. 기기에서 동작 줄이기를 켜면 고양이와 물결이 멈춘다. 손으로 지도를 움직이는 기능은 유지한다.
- 앱을 내리거나 종료했을 때는 기존 [복귀 정산](return-and-missions.md)을 사용한다. 마을에는 별도의 돈, 저장 키나 보상 처리가 없다. 앱을 완전히 종료하면 가게의 실제 재고와 반죽을 복원하며 실행 중이던 이동과 다음 판 예약은 풀린다.

## 그림과 모델

| 새 원화 | 게임에서 쓰는 위치 |
| --- | --- |
| [마을 단추](../Assets/Art/Atelier/BakeryVillage.png) | 빨간 기와집과 벚나무를 한 손에 들어오는 크기로 그린 매장 바로가기 |
| [광장 바닥](../Assets/Art/Town/BakerySquare.png) | 매장의 분수에서 두 지점과 다리까지 이어지는 돌길, 잔디와 개울 |
| [섬의 길](../Assets/Art/Town/IslandLanes.png) | [전체 섬 카메라를 시험하는 별도 씬](town-camera-p1.md)의 산책로, 텃밭과 수련 연못 |

세 그림은 이미지 생성 도구로 만들었다. 두 바닥은 지면에만 입힌다. 매장과 지점, 분수, 다리, 고양이는 원래 프로젝트에 있던 입체 모델이다. [배치표](../Assets/Scripts/Core/VillageSquare.cs)는 본점·지점 순서, 3D 모델 위치, 광장의 원점과 이웃들의 길을 정한다. [그림자](../Assets/Scripts/Town/TownShade.cs)는 실제 나무와 지붕을 바닥에 투영해서 만든다. 출점하거나 그래픽 자원을 잃을 때만 다시 그린다.

## 검증

위 그림은 [Unity 2022.3.62f1 Linux 플레이어](https://github.com/kkssn55/cheese-cat-bakery-unity/actions/runs/52059915149/job/160972100437)가 커밋 `f771b66`에서 남긴 캡처 원본이다. 매장 입구와 출점 전, 역, 공원 네 장면을 네 크기에서 검사했다. 출점 후의 지점 지도는 확장 검사에 포함한다. [버튼과 글자 측정값](bakery-management.md#그림과-조작-검사)과 [iOS 촬영 방법](ios-launch.md#마을과-재료-준비-화면)을 참고한다.

```sh
dotnet run --project Tools/CoreTests -c Release -- --workers=0 --noresult --test=CheeseCat.Tests.VillageCoreTests
```

[단위 검사](../Assets/Tests/EditMode/VillageCoreTests.cs)는 다리 높이, 확대 중심과 이동 경계를 확인한다. 세 고양이의 산책을 각각 60초씩 따라가며 걷는 방향과 몸이 향하는 방향의 차이가 0.2° 미만인지, 방향을 돌릴 때 제자리에서 미끄러지지 않는지도 확인한다.

[Unity 플레이어 검사](../Assets/Scripts/Atelier/WorkshopVillageCheck.cs)는 출점 전후의 건물과 버튼을 직접 누르고 화면 전환 전후에 같은 장부와 준비 중인 재료가 유지되는지 살핀다. 두 손가락 확대와 드래그에는 실제 게임과 같은 입력 경로를 쓴다. 동작 줄이기는 플레이어 안에서 켜고 꺼서 이웃과 물결이 멈추고 다시 움직이는지 확인한다. 기기 설정은 바꾸지 않는다. [CI](../Tools/CI/check_player.sh)는 네 가지 해상도에서 `continuous/village-*.png`와 `continuous/growth-street.png`를 남긴다.

852×393 검사에서 실제 게임 카메라를 24fps로 8초 동안 움직였다. [산책 영상](renders/bakery/village.webm)은 이때 저장된 192장을 순서대로 담았다. `workshop-frames` 압축을 푼 뒤 아래 명령으로 같은 영상을 만들 수 있다. MP4로 만들 때만 재생 호환성을 위해 아래쪽에 한 줄을 더한다. 이 카메라 동선은 Linux 검증 플레이어에서만 실행한다.

```sh
ffmpeg -framerate 24 -i '852x393/village/walk-%03d.jpg' -c:v libvpx-vp9 -b:v 0 -crf 28 -row-mt 1 -g 48 -speed 2 -threads 4 -pix_fmt yuv420p -an village.webm
ffmpeg -framerate 24 -i '852x393/village/walk-%03d.jpg' -vf 'pad=iw:ih+1:0:0' -an -c:v libx264 -crf 16 -pix_fmt yuv420p -movflags +faststart village.mp4
```
