# 2026-09-01 이미지 생성 기록

## 제작 방식

- Codex 내장 ImageGen을 사용했다. 별도 API·CLI는 사용하지 않았다.
- 프로젝트 원본은 덮지 않고 장면형은 `A`, 실제 알파 무배경 적용본은 `B`, 일반 HP 단계는 `Status` 접미 이름으로 편입했다.
- 캐릭터 정체성은 기존 Stage 1·2·3 원화, 배경은 각 스테이지 배경, 적은 기존 유닛 이미지를 참조했다.
- 모든 패배 묘사는 비유혈로 유지했다.

## 최종 프롬프트 세트

### HP 상태 초상화

`2:3 세로 Unity 우측 HUD 전신 초상화. 원본 캐릭터의 얼굴·종족·의상·장비·실루엣을 고정하고, HP 단계만 건강함 → 피로 → 부상 → 전투 불능으로 변화시킨다. 귀·뿔·지팡이·꼬리·양발을 프레임 안에 모두 넣는다. 단순한 밝은 배경, UI·문자·워터마크·추가 인물·유혈 없음.`

- `Portraits/Stage1/Stage1_Status_HP3`~`HP0`
- `Portraits/Stage2/Stage2_Status_HP3`~`HP0`

### 몬스터·함정별 HP0 초상화

`2:3 세로 Unity 우측 HUD용 전신 패배 초상화. 주인공의 정체성과 의상을 유지하고 마지막 공격자의 승리 원인을 작은 크기에서도 즉시 읽히게 한다. 주인공의 머리부터 발끝과 종족 실루엣을 모두 노출한다. 비유혈, UI·문자·워터마크·절단 없음.`

- Stage 1: 오크 위압, 고블린 운반, 켄타우로스 제압, 식물 덩굴 포획.
- Stage 2: 슬라임 구체, 아이볼 시선 마비, 그림자 손 구속, 골렘 충격, 촉수 함정 구속.
- Stage 3: 대마법사 인형화, 마력 줄 함정, 별나방 최면, 도플갱어 교체.

켄타우로스 보스 적용본은 `Portraits/Stage1/Stage1B_HP0_Centaur`이다. 강한 복부 발굽 공격 직후 주인공이 배를 감싸고 무릎을 꿇은 전신 구도이며, 발굽·충격선·지팡이를 제외한 배경은 실제 알파 투명이다. 기존 장면형 `Stage1A_HP0_Centaur`는 폴백으로 보존한다.

골렘 보스 적용본은 `Portraits/Stage2/Stage2B_HP0_Golem`이다. 작은 주인공을 몸통째 붙잡아 공중에 든 거대한 룬 돌손과 짧은 손목만 보이며, 주인공의 긴 귀부터 양발까지 전신이 드러나는 실제 알파 투명 구도다. 기존 장면형 `Stage2A_HP0_Golem`은 폴백으로 보존한다.

사용자 결정에 따라 나머지 특수 HP0도 동일한 B 규격으로 통일했다. 공통 프롬프트는 `주인공 전신을 중앙의 압도적 주제로 유지하고, 패배 원인을 설명하는 적·함정 요소만 최소한으로 남기며, 환경·바닥·프레임 없이 실제 알파 투명 배경으로 출력`이다.

- Stage 1 B: `Orc`, `Goblin`, `Centaur`, `BriarHound`, `Trap`
- Stage 2 B: `Slime`, `Eyeball`, `ShadowHand`, `Golem`, `EclipseMarten`, `Trap`
- Stage 3 B: `ArchmageDoll`, `Trap`, `StarMoth`, `Doppelganger`, `ChronoOwl`

ImageGen이 체크무늬를 실제 RGB 픽셀로 출력한 11개 생성본은 가장자리와 연결된 밝은 무채색 배경 영역만 선택하는 후처리로 32비트 RGBA PNG로 변환했다. 흰 털과 밝은 의상은 외곽선 안쪽에 유지되며, 원본 생성본과 기존 A 리소스는 삭제하지 않았다.

### 패배 결과 화면

`16:9 Unity 게임오버 결과 원화. 기존 주인공·적·스테이지 배경을 참조하고, 패배 원인을 화면 중앙 사건으로 명확히 구성한다. 결과 UI 제목과 버튼이 올라갈 가장자리 여백을 확보한다. 비유혈, 텍스트·워터마크 없음.`

- `Defeat/Stage1/GameOver_Stage1A_Orc`, `Goblin`, `Centaur`, `BriarHound`, `Trap`
- `Defeat/Stage2/GameOver_Stage2A_Slime`, `Eyeball`, `ShadowHand`, `Golem`, `EclipseMarten`, `Trap`
- `Defeat/Stage3/GameOver_Stage3A_StarMoth`, `Doppelganger`, `ChronoOwl`, `Archmage`, `Trap`

### Stage 1 신규 몬스터 · 가시 사냥개

Codex 내장 ImageGen을 세 번 호출해 `BriarHound`의 본체, 패배 초상화, 패배 장면을 별도로 제작했다.

- 본체: `Assets/Resources/Units/Stage1/BriarHound.png`
- 실제 알파 패배 초상화: `Assets/Resources/Portraits/Stage1/Stage1B_HP0_BriarHound.png`
- 16:9 패배 장면: `Assets/Resources/Defeat/Stage1/GameOver_Stage1A_BriarHound.png`

본체 프롬프트는 `습한 고대 숲 유적의 가시 사냥개. 이끼색 털, 덩굴 갈기와 뿌리 꼬리, 청록색 눈, 어깨의 호박색 룬석, 작은 토큰에서도 읽히는 사족 실루엣, 실제 투명 배경`으로 구성했다.

패배 초상화 프롬프트는 `Stage 1 황금빛 고양이 마법사의 전신 정체성을 유지하고 지팡이·손목·발목이 살아 있는 잎사귀 덩굴에 안전하게 묶인 비유혈 패배 자세를 표현한다. 가시 사냥개와 지팡이를 모두 포함하고 세로 2:3 실제 알파를 유지한다`로 구성했다.

패배 장면 프롬프트는 `푸른 황혼의 숲 신전 16:9 전장에서 덩굴이 주인공과 지팡이를 붙잡고 가시 사냥개가 곁을 지키는 순간. 가장자리 UI 여백, 비유혈, 무문자, 무워터마크를 유지한다`로 구성했다.

### Stage 2 신규 몬스터 · 월식 담비

Codex 내장 ImageGen을 세 번 호출해 본체, 패배 초상화, 패배 장면을 별도로 제작했다.

- 본체: `Assets/Resources/Units/Stage2/EclipseMarten.png`
- 실제 알파 패배 초상화: `Assets/Resources/Portraits/Stage2/Stage2B_HP0_EclipseMarten.png`
- 16:9 패배 장면: `Assets/Resources/Defeat/Stage2/GameOver_Stage2A_EclipseMarten.png`

본체 프롬프트는 `달빛 유적의 빠른 근접형 월식 담비 정령. 검은 담비 몸, 초승달 꼬리, 황동 목걸이와 보랏빛 월식 보석, 금빛·보랏빛 도난 불꽃 두 개, 굵은 외곽선과 넓은 셀 채색 면, 작은 원형 토큰에서 읽히는 단일 실루엣, 투명 배경`으로 구성했다.

패배 초상화 프롬프트는 `Stage 2 토끼 귀 주인공의 전신을 유지하고 비유혈 전투 불능 자세로 배치한다. 양손의 불꽃은 사라지고 곁의 월식 담비 목걸이 보석에 금빛·보랏빛 불꽃이 갇힌다. 세로 2:3, 실제 알파, 귀와 양발 및 담비 꼬리까지 자르지 않는다`로 구성했다.

패배 장면 프롬프트는 `달빛 유적 16:9 전장에서 주인공이 무릎을 꿇고 양손의 두 속성 불꽃을 월식 담비의 보석에 빼앗긴 순간. 금빛·보랏빛 마력 궤적으로 원인을 즉시 읽히게 하며 가장자리 UI 여백을 확보하고 비유혈·무문자·무워터마크를 유지한다`로 구성했다.

본체와 초상화는 배경 추출 편집을 추가로 실행했다. 초상화가 RGB 체크무늬로 평탄화된 결과는 가장자리 연결 밝은 무채색 영역만 알파 0으로 바꾸는 후처리를 거쳐 32비트 RGBA로 검증했다.

### Stage 3 신규 몬스터 · 시계 부엉이

Codex 내장 ImageGen을 세 번 호출해 `ChronoOwl`의 본체, 패배 초상화, 패배 장면을 별도로 제작했다.

- 본체: `Assets/Resources/Units/Stage3/ChronoOwl.png`
- 실제 알파 패배 초상화: `Assets/Resources/Portraits/Stage3/Stage3B_HP0_ChronoOwl.png`
- 16:9 패배 장면: `Assets/Resources/Defeat/Stage3/GameOver_Stage3A_ChronoOwl.png`

본체 프롬프트는 `자정 천문대의 시계 부엉이 사역마. 남색 금속 깃털, 상아색 부엉이 가면, 자홍빛 눈, 황동 아스트롤라베 날개와 청록색 모래시계 심장, 원거리 적으로 읽히는 비행 실루엣, 실제 투명 배경`으로 구성했다.

패배 초상화 프롬프트는 `Stage 3 흰 양 학자의 뿔·안경·니트·책 정체성을 유지하고, 시계 부엉이가 만든 청록색 시간 고리 속에 전신과 펼친 마도서가 정지한 비유혈 패배 장면을 세로 2:3 실제 알파로 표현한다`로 구성했다.

패배 장면 프롬프트는 `자정의 천문대 도서관 16:9 장면에서 양 학자와 마도서가 거대한 시간 고리 안에 정지하고 시계 부엉이가 곁에 떠 있는 순간. 바깥쪽 UI 여백, 비유혈, 무문자, 무워터마크를 유지한다`로 구성했다.

Stage 1·3 신규 본체와 패배 초상화는 ImageGen 출력 단계에서 32비트 RGBA와 실제 알파가 생성되어 별도 배경 제거가 필요하지 않았다.

### Stage 3 제작 기준 시트

`스테이지 1·2의 선명한 선화와 셀 채색에 맞춘 Stage 3 양 마법사 제작 시트. 망토와 지팡이는 제거하고 뿔 장식, 안경, 종, 의상 구조를 고정한다. 흉상 삽입 없이 전신 턴어라운드 또는 표정·상태 격자로 구성한다. 문자·워터마크 없음.`

- `Assets/Art/Concepts/Stage3/Stage3A_Character_Turnaround.png`
- `Assets/Art/Concepts/Stage3/Stage3A_Expression_State_Sheet.png`

## 파일 단위 시각 감사

- HP 및 특수 HP0 41종: 전신 안전 영역, 귀·뿔·꼬리·발끝 노출, 적·함정 식별성 확인.
- 결과·스테이지 화면 18종: 주인공과 패배 원인이 분리되어 읽히는지 확인.
- 특수 HP0 B 16종은 UI 패널과 자연스럽게 합성되도록 실제 알파 투명으로 통일했다. 장면형 A 리소스는 안전한 폴백으로 유지한다.
- 실제 HUD 크롭과 UI 겹침은 Computer Use QA가 허용될 때 최종 확인한다.
