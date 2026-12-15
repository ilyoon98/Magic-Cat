# 전투 연출 확인표 · 2026년 12월 15일

[스테이지별 작업표](../Stage_Polish_Checklist.md) · [세 명의 체력별 초상화](Unity/portrait-health.png)

Unity 6000.3.13f1 플레이 모드에서 동작별로 적·벽·게이지를 배치해 녹화했다. 영상은 1280×720, 30fps이며 사운드를 포함하지 않는다. 각각의 장면을 보여 주기 위해 준비 시간을 뺐다.

| 검토 순서 | 확인 내용 | 재현 코드 |
|---|---|---|
| [녹스](nox-unity.mp4) | [상세 조건](eclipse-combat.md)과 피격, 신성 지역, 강화 초기화 | [EclipseCombatQA](EclipseCombatQA.cs), [HeroQA](HeroQA.cs) |
| [월식 회랑 적 5종](eclipse-enemies-unity.mp4) | [원화와 키 프레임](eclipse-enemies.png), 아이볼 시야, 손·담비의 준비와 공격, 슬라임 분열 0~2마리 | [MoonEnemyQA](MoonEnemyQA.cs) |
| [골렘](eclipse-golem-unity.mp4) | [벽 경로](Unity/golem-route.png), 즉시 직격, 벽 충돌, 중간 적 차단과 경고 정리 | [SlamQA](SlamQA.cs) |
| [별빛 성채](starlight-citadel-unity.mp4) | [배경 단독과 조준·정지·재도전](starlight-citadel.md) | [StarQA](StarQA.cs) |
| [아스터](aster-unity.mp4) | [평타·이동·본체와 잔상 시트](astral-effects.png), [두 줄 발사](Unity/aster-echo.png), 한 줄에서 총 피해 3, 다음 턴 단독 발사 | [ArcanaQA](ArcanaQA.cs) |

[격리 프로젝트 설정](eclipse-combat.md#재현)에 따라 필요한 검사 파일을 복사본의 Assets/Editor에 둔다. 각 클래스에 대해 `-executeMethod 클래스명.Run`으로 별도 실행한다. 영상 재현에는 `-magicReel`을 추가한다. 전투, 일반 적, 골렘, 배경, 아스터의 원본 출력은 NoxReel 폴더의 nox, mobs, slam, star, astral 이름으로 저장되는 RGB24 파일이다. 상하 반전이 필요하다.

## 픽셀 자산 재생성

Node 22 이상, @napi-rs/canvas와 [pixelfx](pixelfx-LICENSE.txt), pixelcore 소스 폴더를 준비한다. 아래 예시의 출력은 비교용 별도 폴더다. Unity의 실제 파일은 Assets/Resources/Effects와 Assets/Resources/Stage/Shared에 있다.

```sh
node Docs/VisualReview-2026-12/eclipse-effects.mjs <pixelfx> <pixelcore> out nox.png
node Docs/VisualReview-2026-12/eclipse-enemies.mjs <pixelfx> <pixelcore> out enemies.png
node Docs/VisualReview-2026-12/portrait-seals.mjs <pixelfx> <pixelcore> out seals.png
node Docs/VisualReview-2026-12/eclipse-effects.mjs <pixelfx> <pixelcore> out stars.png --astral
```

편집기의 Tools → Magic Cats → Validate Combat FX Assets에서 36개 시트의 경로·가로 프레임 수·기준 해상도·Point·밉맵을 함께 검사한다. 실제 스피커 음량과 각 해상도에서의 성능, 물리 키보드·마우스 입력, 모든 패배 분기는 별도 검증 항목이다.
