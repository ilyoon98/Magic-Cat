Handed over early at min 10 of 90 (11 %), NOT DONE. Open: 9 (flat light: 0.0 stops, floor 100 % of the key (play-band light …; FLAT PLANE — bg1: 0 % of its px carry a normal (under 50 %), it…; two-values the bg3 plane, upper-left, 3 % of the frame: its light spans 0.00 stops, a flat face: 0 % of its px carry a normal; the bg2 plane, upper-left, 14 % of the frame: 0.00 stops, a flat face: 0 % of its px carry a normal; the bg3 plane, upper-centre, 21 % of the frame: its light spans 0.00 stops, a flat face: 0 % of its px carry a normal; and 8 more masses under 0.5, the play plane (lower-right, the bg2 plane, lower-centre and 6 more), a lit and a shade side: 0.5 or more; one area of the play plane, 12.8 % of the frame at 377,112, 263x248, has one light value on px that carry no normal, a flat face, whatever crosses the rest, one such area: under 10 % of the frame; plane-shares the near plane holds 2.1 %, 10 to 20 %; the near plane is one tone, 2 to 3 tones; lone-px 2.0 %, limit 1 %; sky-built not ticked; and 3 more). Reason: 1스트에지 룬의 숲 움직이는 시안 — motion study of new layers composited on the game art. The standalone full-scene blockout is only a lighting reference.

# 1스테이지 룬의 숲 · 나비를 뺀 B안 적용

[Unity 전투 영상](rune-forest-unity.mp4) · [공격 조준 화면](Unity/rune-forest-aim.png) · [배경 구현](../../Assets/Scripts/Board/BoardBackground.cs) · [픽셀 합성 셰이더](../../Assets/Resources/Rendering/BattleBackdropMotion.shader)

1-1부터 1-3까지 같은 배경 머티리얼을 쓴다. 카메라에 맞춘 Arena1의 텍스처 좌표로 셰이더가 픽셀 효과를 합성한다. 일반 맵과 보스 맵 사이를 이동하거나 재도전할 때 재생 위치가 이어진다. 기본과 풍부는 초당 30프레임, 절약은 정지 배경이다. 다른 전장으로 이동하거나 홈에 복귀하면 전용 머티리얼을 해제한다.

Unity 6000.3.13f1 플레이 모드에서 1920×1080 공격 조준 화면과 1280×720 전투 화면을 확인했다. 8초간 240개 프레임이 모두 재생됐고, 일시정지와 재개, 연출 설정 변경, 재도전, 1-1 → 1-2 → 1-3 → 2-1 → 3-1 → 1-1 → 홈 전환 검증을 통과했다. 녹화는 시간 간격을 1/30초로 고정했다. 실제 기기별 프레임 시간은 별도 측정이 필요하다.

프로젝트 정적 검사에서 기존 Layer Lab 자료의 스크립트 참조 오류 35건, DefaultVolumeProfile 참조 오류 4건, EnemyUnit.cs의 클래스명 경고 1건이 보고됐다. 에디터 시작 중 UnityEditor.Search 인덱스 예외가 기록됐다. 이 항목들은 이번 변경 범위에서 수정하지 않았다.

## 초기 시안

위 로그의 대상은 pixelcore가 구도를 분석하기 위해 만든 별도 조명용 초안이다. 전체 숲을 새로 그리는 과정은 여기서 중단했다. 영상은 프로젝트에 있는 Arena1.png 위에 새로 만든 픽셀 애니메이션을 합성했다.

[rune-forest.html](rune-forest.html)을 열면 같은 시점에서 A와 B를 전환할 수 있다. 비교 페이지의 전투 UI는 [기존 시안](proposal-1.png)의 보드와 패널을 분리하고 BoardBackground의 색 배율을 배경에 적용한 합성 예시다.

- A 숲바람 · 잎맥이 뒤집히는 나뭇잎, 반딧불이, 등불과 햇살, 폭포와 개울
- B 룬의 숨결 · A에 룬의 빛, 위로 떠오르는 빛 입자와 반짝이는 물빛을 추가
- MP4 1280×720, 30 fps, 각 240프레임, 무음. 효과는 640×360에서 2배로 합성했다. 원본 프레임 0초와 8초의 RGB 일치를 Node에서 검사하고 MP4 전체를 디코딩했다.
- 데스크톱과 모바일 너비의 Chrome에서 전환, 일시 정지, 탐색, 속도 변경, UI 표시를 확인했다.

배경 MP4는 프로젝트 루트에서 Node 22 이상과 sharp, FFmpeg, pixelcore 0.2 및 pixelfx 5294518 라이브러리로 다시 만들 수 있다. 필요하면 FFMPEG 환경 변수에 실행 파일 경로를 지정한다. [pixelfx 라이선스](pixelfx-LICENSE.txt)

```
node Docs/VisualReview-2026-12/rune-forest.mjs <pixelfx> <pixelcore> Docs/VisualReview-2026-12 A
node Docs/VisualReview-2026-12/rune-forest.mjs <pixelfx> <pixelcore> Docs/VisualReview-2026-12 B
node Docs/VisualReview-2026-12/rune-forest.mjs <pixelfx> <pixelcore> Assets/Resources/Stage/Shared unity
```

마지막 명령은 4×4 픽셀 단위로 빈 영역과 중복을 제외한 RuneForestMotion.png를 만든다. 아래쪽 행부터 각 프레임의 블록 번호를 RGB에 저장하고, 그 위에 고유 블록을 저장한다. 4096×2612 RGBA32 기준 GPU 텍스처 크기는 약 40.8 MiB다. 블록 번호를 그대로 읽으려면 기존 .meta의 선형 색상, 무압축, 밉맵 끄기, 최대 크기 4096을 유지한다.
