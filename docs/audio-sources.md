# 마을 음악과 가게 효과음

매장 왼쪽에서 **마을**을 누르면 어쿠스틱 기타가 들린다. **둘러보기**로 전환하거나 지도를 끌고 확대할 때도 같은 연주가 이어진다. 본점이나 다른 영업 화면으로 나가면 0.65초에 걸쳐 작아지고 멈춘다. 같은 실행 중 다시 들어오면 멈춘 위치에서 이어진다. 앱을 백그라운드로 보내면 소리도 멈춘다.

## 가게 설정에서 듣기

- **마을 음악**의 기본값은 30%다. 막대를 끌거나 **−**, **+**를 눌러 0~100% 사이에서 10%p씩 바꾼다. **미리 듣기**로 확인하고 **듣기 중지**를 누르거나 설정을 닫으면 된다.
- **음악 음소거**는 현재 음량을 기억하며 탭과 판매 효과음은 계속 들린다. 같은 스위치를 끄면 지정한 값으로 돌아온다. 0%일 때는 음량을 올려야 들린다.
- **전체 소리**를 끄면 음악과 효과음이 모두 꺼진다. 마을 음악과 전체 소리 중 하나라도 꺼져 있으면 새로 미리 듣기를 시작할 수 없다. 오븐 러시의 소리 단추도 이 전체 설정을 공유한다.

## 출처와 사용 범위

| 소리 | 출처 | 게임에 들어간 파일 |
| --- | --- | --- |
| 마을 지도와 산책 | **ElevenLabs Music**으로 생성한 어쿠스틱 기타 연주곡. 사용자가 제공한 후보 중 냥펭이 확정한 한 곡 | [AcousticWalk.ogg](../Assets/Audio/Village/AcousticWalk.ogg) · [출처 기록](../Assets/Audio/Village/Source.txt) |
| 가게의 재료, 반죽, 오븐, 접시, 판매, 장부, 목표, 보상과 투자 | Kenney 녹음 11개. CC0 | [Kitchen 폴더와 출처](../Assets/Audio/Kitchen/CC0.txt) |
| 매장에서 치즈를 한 번 누르기 | 이 작업에서 OpenAI Sound로 만든 고양이 울음. 여백을 다듬고 모노로 변환 | [meow.ogg](../Assets/Audio/Kitchen/meow.ogg) · 44.1kHz · 0.87초 |
| 치즈를 0.42초 누르기 | 이 작업에서 OpenAI Sound로 만든 골골거림. 여백과 시작·끝 음량을 다듬고 모노로 변환 | [purring.ogg](../Assets/Audio/Kitchen/purring.ogg) · 44.1kHz · 2.21초 |
| 탭과 오븐 러시 | 기존 합성 벨 | [ShopSound.cs](../Assets/Scripts/Atelier/ShopSound.cs) |

마을 음악의 원본은 사용자가 첨부한 스테레오 MP3 `bgm-village-acoustic.mp3`(120.033초)다. 선정된 녹음에서 만든 루프만 저장소에 넣었다. CC0 표기는 Kenney 목록의 11개 파일에만 적용한다. 두 고양이 소리와 기타 연주곡은 별도 출처다. 생성 계정의 상품과 약관에 따른 상업 배포 범위는 이 기록만으로 확인할 수 없다.

## 루프 제작과 음량

[원곡 가공 도구](../Tools/Audio/prepare_village.py)는 입력 파일의 SHA-256을 확인한다. 원본의 마지막 100ms는 평균 −61.6 dBFS로 작아져 그대로 반복하면 한 번씩 연주가 쉬어 간다. 마지막 음 뒤의 잔향 4.268초를 첫 구절과 포개서 다음 박에 맞췄다. 시작 24ms에 첫 소리를 올리고 겹친 구간에 걸쳐 잔향을 줄였다. 인코딩 전에 2dB 여유를 두었다.

| 검사 | 저장된 루프에서 잰 값 |
| --- | --- |
| 파일 형식 | Ogg Vorbis, 44.1kHz 스테레오, 채널당 5,105,224 샘플 |
| 한 바퀴 | 115.764717초 |
| 이음새 전후 20ms RMS | −30.81 → −30.57 dBFS |
| 마지막 샘플과 첫 샘플 차이의 최대 절댓값 | 0.00172 (−55.28 dBFS) |
| 루프 전체 RMS와 피크 | −17.53 / −2.10 dBFS |
| 기본 30%에서 예상한 루프 RMS | −38.44 dBFS |
| Kenney 주방 효과음 11개 각각의 RMS 범위 | −29.81 ~ −18.90 dBFS |

표는 Unity로 가져오기 전 파일을 디코딩해 양쪽 채널 전체에서 잰 값이다. 기본값 계산에는 [음량 곡선](../Assets/Scripts/Core/VillageMix.cs)의 이득 0.30² = 0.09를 적용했다. 같은 기준에서 가장 조용한 오븐 효과음보다 약 8.6dB 낮다. 기기 스피커의 실제 음압이나 모든 순간의 음량 차이를 뜻하지 않는다.

원본이 있으면 FFmpeg의 libvorbis와 Python 3으로 다음처럼 별도 파일에 다시 만들 수 있다. 출력 바이트는 FFmpeg와 코덱 버전에 따라 다를 수 있다.

```sh
python3 Tools/Audio/prepare_village.py bgm-village-acoustic.mp3 --output /tmp/AcousticWalk.ogg
```

## 실행과 저장

[마을 음악 재생기](../Assets/Scripts/Atelier/VillageMusic.cs)는 Main 씬에 2D AudioSource 한 개를 추가한다. 루프는 구워 둔 한 파일을 Unity가 반복한다. 음량을 바꾸거나 음소거할 때는 0.14초에 걸쳐 조절한다. 전환 중 방향이 바뀌면 그 순간의 음량에서 이어 간다. [화면 갱신](../Assets/Scripts/Atelier/WorkshopEntry.cs)은 영업 시간이 멈춘 마을에서도 실제 프레임 시간을 쓴다.

두 설정은 기기별 PlayerPrefs의 `cheesecat.village.music.percent`와 `cheesecat.village.music.mute`에 저장한다. 장부, 오프라인 정산 시각, 목표 보상, 오븐 러시 저장 형식은 변경하지 않았다. 새로 앱을 열면 재생 위치는 처음부터 시작한다.

## 실플레이 확인

[Unity 플레이어 검사](../Assets/Scripts/Atelier/WorkshopMusicCheck.cs)는 가게 설정에서 실제 버튼을 누르고 매장으로 돌아가서 마을에 들어간다. 산책을 마치고 지도로 돌아온 뒤 한 바퀴가 끝날 때까지 기다린다. 검사 중 재생 위치와 속도를 지정하지 않는다.

[녹화와 검사 도구](../Tools/CI/village_audio.py)는 격리한 Xvfb 화면과 해당 프로세스가 출력하는 PulseAudio 장치의 소리를 한 번에 기록한다. 화면은 852×393 전체이고 영상 인코딩을 위해 아래 한 줄만 채웠다. CI의 `village-playback`에는 원본 MP4, 스테레오 PCM, 재생 위치와 음량을 기록한 CSV, 입력 시작 시각과 구간별 측정값이 담긴다. Linux 플레이어를 빌드하고 실행 권한을 준 뒤 저장소 루트에서 다음 명령으로 반복할 수 있다. Xvfb, xauth, PulseAudio와 유틸리티, FFmpeg, 소프트웨어 OpenGL이 필요하다.

```sh
python3 Tools/CI/village_audio.py
```
