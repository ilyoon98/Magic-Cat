# Magic Cats 이미지 작업 현황과 백로그

원래 작성일 2026-09-01 · 게임 방법과 UI 배율 점검 2026-12-18

> 캐릭터 초상화·패배 원화의 최신 완료 현황과 우선순위는 `Docs/Image_Production_Backlog.md`를 기준으로 한다. 이 문서는 바닥 오브젝트·스킬 아이콘·튜토리얼 캡처 작업을 중심으로 유지한다.

## 작업 원칙

- 플레이 중 가장 중요한 시각 우선순위는 `플레이어와 적 > 위험 오브젝트 > 바닥 타일 > 장식`이다.
- 작은 보드 오브젝트는 굵은 검은 외곽선, 큰 실루엣, 5개 이하의 주요 색상으로 제작한다.
- 생성 이미지는 실제 알파 투명 PNG인지 모서리 픽셀까지 확인한다. 체크무늬가 이미지에 포함된 결과는 사용하지 않는다.
- 기존 확정 원화를 덮지 않는다. 대체안은 별도 파일명으로 저장하고 코드에서 명시적으로 선택한다.
- 로컬에서 작업을 위해 빼둔 `Portraits`와 `Defeat` 파일 삭제는 커밋하지 않는다. 원본과 `.meta`는 Git에 계속 보존한다.
- 다른 작업에서 동시에 수정한 파일은 통째로 스테이징하지 않고, 이번 작업의 hunk만 선택적으로 커밋한다.

## 2026-09-01 완료

| 항목 | 적용 경로 | 상태 |
|---|---|---|
| 불 원소 바닥 | `FloorObjects/Shared/Element_Fire` | 전용 이미지 우선, 절차적 도형 폴백 유지 |
| 땅 원소 벽 | `FloorObjects/Shared/Element_Earth` | 이동 차단이 읽히는 큰 바위 실루엣 |
| 나무 원소 바닥 | `FloorObjects/Shared/Element_Wood` | 잎과 덩굴로 전도 효과 표현 |
| 물 원소 바닥 | `FloorObjects/Shared/Element_Water` | 방향성 있는 소용돌이로 밀쳐내기 표현 |
| 신성 지역 | `FloorObjects/Shared/HolyGround` | 흰빛 중심과 금빛 고리, 기존 마름모 폴백 유지 |
| Stage 2 Q 강화 | `SkillIcons/Stage2/Stage2_Q_Empowered` | 중앙과 좌우 3줄 관통 공격 표현 |
| Stage 2 E 강화 | `SkillIcons/Stage2/Stage2_E_Empowered` | 중심과 주변 8개 노드로 9칸 범위 표현 |
| Stage 3 Q/E | `SkillIcons/Stage3/Stage3_Q`, `Stage3_E` | 공간문·잔상과 본체·잔상 마나탄 구분 |

## 다음 작업 우선순위

### P0 · 게임 방법과 실제 전투 대조

[HowToPlayPanel](../Assets/Scripts/UI/SettingsPanel.cs)은 `BuildDiagram`으로 예시 보드를 그린다. 기존 `Guide_01~03` 캡처 교체 작업은 종료한다. 원본 파일은 보존한다.

1. 기본 전투에서 이동과 두 번 클릭 공격이 실제 입력과 일치하는지 확인한다.
2. 스킬 탭에서 조준 취소와 행동 소모 설명을 루미·녹스·아스터의 실제 조작과 대조한다.
3. [위험 신호 예시](VisualReview-2026-12/guide-one-step.mp4)는 붉은 공격 범위에서 방패 칸으로 한 칸 이동한다. 불 바닥과 강타의 개별 표시는 실제 전투에서 확인한다.

### P1: 스타일 선택 후 적용할 작업

1. `Docs/ArtReferences`의 SD/LD 픽셀 캐릭터 중 런타임 대체 스타일을 하나 선택한다.
2. 선택 전에는 현재 `Units/Stage1~3/Player_*`를 덮지 않고 픽셀 이미지를 참고 자료로만 유지한다.
3. 스테이지 선택 카드의 캐릭터 크기와 배경 밀도를 통일한다. Stage 1은 스태프 포함, Stage 2는 긴 귀 포함, Stage 3은 뿔 포함 전신 안전 영역을 별도로 잡는다.
4. Stage 1·2 HP3·2·1·0 상태 초상화와 몬스터별 HP0 초상화는 `Portraits/Stage*_Status_HP*`, `Portraits/Stage*B_HP0_*` 우선·`Stage*A` 폴백 규칙으로 제작·연결·감사 목록 등록을 완료했다.

### P2: 가독성 마감

1. [원소 선택](Playtest/BossReview/hud-elements.png)에서 불꽃, 바위, 잎, 물결 형태와 이름을 확인했다. 실제 바닥에 설치된 원소와 적이 겹칠 때의 가독성은 별도로 확인한다.
2. [녹스 강화 스킬](Playtest/battle-hud.md)은 64px 크기에서 아이콘과 최대 범위를 함께 확인했다.
3. 아스터 Q/E는 비정방형 원본 비율을 유지하고 [조준 중에도](Playtest/BossReview/hud-sony.png) 두 아이콘을 구분할 수 있다.
4. 게임 타이틀 로고와 실행 파일 아이콘은 현재 텍스트 타이틀 방향이 확정된 뒤 별도 세트로 제작한다.

### P3: 정리 보류

- `Units/Stage1`, `Units/Stage2` 안의 저해상도 원본은 같은 폴더의 `_Stage*` 적용본 실패 시 사용하는 호환 폴백이므로 삭제하지 않는다.
- Stage 3와 Stage 3A의 중복 원화는 갤러리·인트로·패배 분기 검증이 끝날 때까지 유지한다.
- `Portraits`와 `Defeat` 원본의 Git 보존 상태를 바꾸는 커밋은 만들지 않는다.

## 검증 체크리스트

- [x] 새 바닥 오브젝트 PNG 5종 실제 알파 투명 확인
- [x] Stage 2 강화 아이콘 2종 실제 알파 투명 확인
- [x] Unity import 메타와 고유 GUID 추가
- [x] `ResourceAudit` 핵심 경로 등록
- [x] C# 빌드 경고 0 / 오류 0
- [x] Unity 실제 HUD에서 스킬 아이콘 64px 가독성 확인
- [x] 게임 방법 세 탭의 이동 거리와 조준 중 위치를 실제 전투와 대조
- [x] 1280×720에서 게임 방법 세 탭의 100%, 112%, 125% UI 배율 확인
- [x] 실제 전투 HUD에서 세 배율의 스킬 아이콘 잘림 확인
