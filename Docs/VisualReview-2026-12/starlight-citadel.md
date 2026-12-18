# 별빛 성채 · 관측실의 밤

[배경 단독](starlight-citadel-B.mp4) · [실제 전투 8초](starlight-citadel-unity.mp4) · [Q 조준](Unity/starlight-citadel-aim.png) · [보스 맵](Unity/starlight-citadel-boss.png)

3-1부터 3-3까지 기존 Arena3에 30fps, 8초 반복으로 빛을 더했다. 원본, 카메라, 바닥 별자리와 타일 위치는 고정이다. A 시안에서 천장 은하, 행성의 표면, 창과 등불을 시험했다. 자율 작업에서는 양쪽 아래 관측기의 황동 고리와 서가 별가루를 추가한 B를 채택했다. 유리와 금속의 반사는 원본의 밝은 면으로 한정했다.

## Unity 6000.3.13f1 확인 기록

- [재현 코드](StarQA.cs)는 [격리 프로젝트 설정](eclipse-combat.md#재현) 후 `StarQA.Run`으로 실행한다. `-magicReel`을 주면 NoxReel/star.rgb에 1280×720 RGB24가 240프레임 저장된다. 영상은 상하 반전해 인코딩한 무음 녹화다.
- 셰이더 지원, 4096×1576 텍스처, Point, 밉맵 없음, 재생·정지·절약 설정의 원본 복귀와 풍부 설정의 재개 확인.
- HUD의 순간이동과 마나탄 선택 코드를 호출해 조준을 켜고 다시 눌러 취소했다. 두 번 모두 위치와 행동 수가 유지됐다.
- 3-2와 3-3, 재도전 뒤 같은 아틀라스를 재사용한다. 홈 복귀 뒤 머티리얼과 로드된 텍스처 목록에서 제거된 것을 확인했다. 에디터에서는 UnloadAsset 뒤에도 관리 객체 참조가 남을 수 있어 로드된 인스턴스를 기준으로 검사했다.
- 3-3 첫 배치까지 확인했다. 파동 안전 칸과 도플갱어 등 개별 적 연출은 작업표로 관리한다.

## 파일

[생성기](starlight-citadel.mjs)는 Node 22 이상에서 sharp와 두 스킬의 소스를 사용한다. 프로젝트 루트에서 pixelfx 경로, pixelcore 경로, 출력 폴더, 모드 순으로 전달한다. `checks`는 반복 경계와 시안 프레임, `B`는 ffmpeg 영상, `unity`는 [게임용 텍스처](../../Assets/Resources/Stage/Shared/StarlightCitadelMotion.png)를 만든다. [아틀라스 생성 코드](battle-atlas.mjs)와 [셰이더](../../Assets/Resources/Rendering/BattleBackdropMotion.shader)는 세 스테이지가 공유한다.
