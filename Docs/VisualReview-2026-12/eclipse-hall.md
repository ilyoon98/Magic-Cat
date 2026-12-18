# 월식 회랑 · B안 달의 행렬

[Unity 2-1 전투 영상](eclipse-hall-unity.mp4) · [1920×1080 공격 조준](Unity/eclipse-hall-aim.png) · [남은 2스테이지 작업](../Stage_Polish_Checklist.md#stage2)

## 적용 범위

- 2-1, 2-2, 2-3의 원본 Arena2에 일식 테두리, 두 화로의 보라색 불꽃, 어둠의 입자, 바닥 반사와 달 문양의 빛을 합성한다. 보드와 캐릭터는 기존 순서대로 그린다.
- 룬의 숲과 [배경 코드](../../Assets/Scripts/Board/BoardBackground.cs), [셰이더](../../Assets/Resources/Rendering/BattleBackdropMotion.shader), [아틀라스 생성기](battle-atlas.mjs)를 공유한다. 2스테이지는 [전용 텍스처](../../Assets/Resources/Stage/Shared/EclipseHallMotion.png)를 사용한다.
- 기본·풍부 설정은 초당 30프레임, 8초 반복이다. 절약 설정은 정지 배경이다. 일시정지하면 효과도 멈춘다. 같은 전장에서는 재도전해도 재생 위치를 유지하며 다른 전장과 홈에서는 전용 머티리얼과 텍스처를 해제한다.
- 이번 적용 범위는 전장 배경이다. 녹스와 몬스터의 동작, 스킬, 피해, 행동 수, 소리는 기존 설정을 유지했다.

## 확인 기록

Unity 6000.3.13f1 플레이 모드에서 1-1 → 2-1 → 2-2 → 2-3 → 3-1 → 1-1 → 2-1 → 홈 순서로 전환했다. 1·2스테이지의 머티리얼 교체, 3스테이지의 기존 배경, 일시정지·재개, 절약·기본·풍부 전환, 재도전 중 중복 생성 방지를 확인했다.

1280×720 녹화는 시간 간격을 1/30초로 고정했고 240개 프레임을 모두 확인했다. 1920×1080에서 공격 조준 상태도 확인했다. 실제 기기별 성능과 입력 전수 검사는 [공통 점검](../Stage_Polish_Checklist.md#shared)에 남겨뒀다. 에디터 시작 중 기존 UnityEditor.Search 검색 인덱스 예외가 한 번 기록됐고 플레이 검증은 통과했다.

## 시안과 재생성

[A/B 비교 페이지](eclipse-hall.html) · [확대 비교](eclipse-hall-details.mp4) · [배경 B](eclipse-hall-B.mp4) · [UI 합성 시안](eclipse-hall-battle.mp4)

비교 페이지의 전투 UI는 [기존 제안 화면](proposal-2.png)을 합성했다. 실제 플레이 화면은 맨 위 Unity 영상에서 확인한다.

프로젝트 루트에서 Node 22 이상, sharp, pixelcore 0.2와 pixelfx 5294518을 사용한다. [pixelfx 라이선스](pixelfx-LICENSE.txt)

```
node Docs/VisualReview-2026-12/eclipse-hall.mjs <pixelfx> <pixelcore> Assets/Resources/Stage/Shared unity
```

결과는 4096×2248 RGBA32 텍스처 한 장으로 약 35.1 MiB다. 4×4 크기의 고유 블록 359,391개와 프레임별 위치 표를 담는다. 위치 표의 색상값을 보존하려면 기존 .meta의 선형 색상·무압축·밉맵 끄기·최대 크기 4096을 유지한다.
