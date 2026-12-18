# 이미지 자산 정리 기준

2026-09-01 기준으로 프로젝트에서 직접 제작한 이미지 자산을 용도와 스테이지별로 정리했다. Unity 에셋 참조를 유지하기 위해 이동한 파일의 기존 `.meta`는 이미지와 함께 이동했고, 새 폴더와 신규 이미지에만 새 GUID를 부여했다.

## 폴더 구조

```text
Assets/Resources/
├─ Defeat/Stage1, Stage2, Stage3
├─ FloorObjects/Shared, Stage1, Stage2, Stage3
├─ Portraits/Stage1, Stage2, Stage3
├─ SkillIcons/Stage1, Stage2, Stage3
├─ Stage/Shared, Stage1, Stage2, Stage3
├─ UI/Frames, StageSelect
└─ Units/Stage1, Stage2, Stage3

Assets/Art/Concepts/
├─ Stage3
└─ StyleGuides

Docs/ArtReferences/Stage1, Stage2, Stage3
Screenshots/YYYY-MM-DD
```

`Layer Lab`, `PixPlays`, `ToonFX`, `KayKit` 등 외부 패키지는 업데이트와 재임포트 안정성을 위해 원래 구조를 유지한다.

## Resources 경로 규칙

- 코드에서는 확장자를 빼고 `Resources.Load` 경로를 작성한다.
- 스테이지 전용 이미지는 항상 용도 다음에 `StageN`을 넣는다.
- 공용 이미지는 `Shared`, UI 프레임은 `Frames`, 스테이지 선택 이미지는 `StageSelect`를 사용한다.
- 파일을 옮길 때는 같은 이름의 `.meta`도 반드시 같이 옮긴다.

예시:

```text
Units/Stage2/EclipseMarten
Portraits/Stage2/Stage2B_HP0_EclipseMarten
Defeat/Stage2/GameOver_Stage2A_EclipseMarten
Units/Stage1/BriarHound
Portraits/Stage3/Stage3B_HP0_ChronoOwl
FloorObjects/Shared/HeartPickup
Stage/Shared/AllClear
UI/StageSelect/StageSelect_Stage2
```

## 전투 몬스터 스프라이트

`Units/Stage1`부터 `Units/Stage3`까지 전투에 등록된 몬스터의 제작·임포트·검수 기준은 [몬스터 아트 브리프](Monster_Sprite_Art_Direction.md)를 사용한다. 종별 프롬프트와 출처는 [몬스터 에셋 매니페스트](Monster_Sprite_Manifest.json)에 기록한다.

## 패배 이미지 규칙

- `StageNA_HP0_*`: 배경이 포함된 갤러리·폴백용 초상 이미지
- `StageNB_HP0_*`: 투명 배경의 패배 오버레이 초상화
- `GameOver_StageNA_*`: 16:9 패배 장면
- `StageN_Status_HP0..3`: 일반 상태 HUD 초상화

신규 몬스터 `BriarHound`(Stage 1), `EclipseMarten`(Stage 2), `ChronoOwl`(Stage 3)도 같은 규칙으로 본체, 투명 패배 초상화, 16:9 패배 장면을 연결했다.

## 정리 메모

- 기존에 삭제 상태였던 구형 `GameOver_Stage1_*`, `GameOver_Stage2_*`, `Stage1_HP0..2`, `Stage2_HP0..2` 원본은 복원하지 않았다.
- `Tutorial/Guide_01.png`와 2026-08-28 스크린샷 한 장은 내용이 같지만, 하나는 런타임 튜토리얼 자산이고 하나는 촬영 기록이라 모두 보존했다.
- 빈 `Generated` 중간 폴더는 제거했고, 실제 파일은 새 용도·스테이지 폴더로 이동했다.
