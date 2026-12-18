# Magic Cats 몬스터 스프라이트

## 적용 범위

Unity 6.3(6000.3.13f1)의 8×8 전투 보드와 남은 적 목록에서 사용하는 몬스터 14종을 다룬다. `Assets/Resources/Table/Enemy.csv`의 14종과 `EnemySpawn.csv`의 9개 맵 편성을 기준으로 삼는다. 소형 슬라임은 전투 중 분열로 등장하며, 별나방은 대마법사가 소환하기도 한다. 사용 경로와 종별 생성 프롬프트는 [몬스터 에셋 매니페스트](Monster_Sprite_Manifest.json)에 기록한다.

## 시각 기준

- 정면에 가까운 3/4 시점에서 약간 내려다보고 대체로 화면 왼쪽을 향한다. 한 칸과 HUD의 작은 아이콘에서 먼저 윤곽, 다음으로 얼굴이나 핵심 장비가 보이도록 한다.
- 숲은 올리브, 나무색, 황토색을 사용한다. 오크의 푸른 피부는 고블린의 초록과 구분하며, 켄타우로스의 붉은 갈기와 창은 보스의 표식이다.
- 그림자 동굴은 짙은 자주와 남색에 얼음빛 포인트를 얹는다. 슬라임은 낮고 넓은 돔, 소형 슬라임은 작은 물방울이다. 골렘의 넓은 어깨와 청록 코어, 아이볼의 큰 눈, 그림자손의 뻗은 손톱, 월식 담비의 초승달 꼬리가 종을 구분한다.
- 비전 스테이지는 진남색과 보라색에 청록, 상아색, 옛 금색을 사용한다. 별나방은 X자 날개, 시계 부엉이는 둥근 얼굴과 가슴의 시계, 도플갱어는 비대칭 그림자, 대마법사는 높은 후드와 보석 지팡이로 구분한다.
- 왼쪽 위에서 빛을 받는 넓은 색면과 어두운 유색 윤곽을 공통으로 사용한다. 얼굴과 종을 식별하는 요소에 가장 밝은 색을 배치한다. 배경, 문자, 받침대와 독립 파티클은 게임에서 따로 처리한다.
- 고블린을 이번 작업의 기준 도안으로 채택했다. 나머지 종은 고블린의 시점과 색면 처리를 참조했고, 소형 슬라임은 성체 슬라임을 참조했다. 프로젝트의 [스테이지 1 픽셀 원화](ArtReferences/Stage1/Stage1_Player_Pixel_SD_Elements.png)와 기존 전투 화면을 함께 보며 명암을 맞췄다.
- 이동, 피격 및 공격은 유닛의 기존 위치·크기·색 변화를 따른다. 도플갱어의 기본 형태는 복제 때 남는 그림자에도 쓰인다.

## Unity 규격

| 항목 | 규격 |
| --- | --- |
| 원본 출력 | 에셋별 64×64 RGBA PNG, 단일 프레임, 불투명/완전 투명 픽셀, 투명색 포함 최대 48색 |
| 피벗 | 중앙 (32, 32). 지상형은 위에서 57번째 행 경계에 접지하고, 공중형은 위쪽 여백과 아래쪽 여백을 조정한다. |
| 임포트 | Sprite (2D and UI), Single, Full Rect, 64 PPU, Point, Uncompressed, sRGB, Mipmap·Read/Write·자동 물리 모양 끔 |
| 플레이 화면 | Windows 1920×1080 검수 기준. 런타임은 1월드 유닛 높이를 기본으로 사용하며 종별 기존 스케일을 적용한다. HUD 이미지 원래 박스는 34×34 UI 단위다. |
| 텍스처 크기 | RGBA32 기준 몬스터당 16 KiB, 14개 텍스처 합계 224 KiB. |
| 경로 | `Assets/Resources/Units/Stage{N}`의 기존 전투 경로를 사용하고 Unity GUID로 연결한다. |

맨 윗줄에서는 체력바를 조금 위로 올리고 크기를 83%로 줄인다. 인접한 적의 체력바 사이 여백을 확보하고 보스의 얼굴과 체력 수치를 동시에 읽기 위한 배치다.

## 제작과 검수

1. 이 워크스페이스의 몬스터 아트 작업은 `router`로 Unity 버전을 확인하고 `create-game-assets`로 범위와 규격을 정한다. 게임 스크린샷, 보드, HUD와 CSV를 확인한다.
2. Codex의 내장 `imagegen`에서 고블린 기준 도안을 선택한다. 종별 생성 입력과 참조 도안은 매니페스트를 사용하며 실제 투명 배경을 요청한다.
3. 알파 128 이상 영역으로 원화를 자르고, 종별 상자에 원본 비율을 유지해 축소한다. 알파를 0/255로 고정한 뒤 불투명 픽셀을 디더링 없이 최대 47색으로 줄인다. 64×64 캔버스에 가로 중앙과 종별 하단 기준선을 맞춰 배치한다.
4. 기존 Unity 경로와 GUID로 임포트한다. 일반 스폰·보스 스폰·슬라임 분열의 렌더러와 남은 적 HUD가 동일한 이미지를 읽는지 확인한다.
5. 가이드에 포함된 `asset_report.py`에 대상 14개를 전달하고 `--expect-size 64x64 --require-alpha --max-colors 48 --json`으로 검수한다. `build_preview_sheet.py`로 콘택트 시트를 만들고, 게임 화면의 타일·체력바·HUD와 함께 확인한다.

저장소 루트에서 매니페스트에 나열된 에셋을 한 번에 검사한다. Pillow가 설치된 Python 환경에서 실행한다.

```powershell
$artSkill = Join-Path $env:USERPROFILE '.codex/skills/create-game-assets'
$sprites = (Get-Content -Raw 'Docs/Monster_Sprite_Manifest.json' | ConvertFrom-Json).assets.path
python "$artSkill/scripts/asset_report.py" $sprites --expect-size 64x64 --require-alpha --max-colors 48 --json
python "$artSkill/scripts/build_preview_sheet.py" $sprites --out 'Builds/MonsterSpritePreview.png' --columns 5 --cell-size 128
```

가이드와 임포트 설정 출처. [Create Game Assets 가이드](https://github.com/gamedev-skills/awesome-gamedev-agent-skills/blob/main/skills/disciplines/create-game-assets/SKILL.md) · [Unity 6.3 Sprite 임포트 설정](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/textures/textures-reference/texture-type-sprite)

## 적용 검수

- 14종의 PNG 규격, 알파, 팔레트, Unity 임포트 설정과 기존 GUID를 검증했다. 대상 PNG 합계는 약 22.9 MB에서 50 KB로 줄었다.
- 기본 전투 경로의 9개 맵을 1920×1080, 1280×720, 1440×900에서 검수했다. 작은 슬라임 분열, 대마법사 소환, 도플갱어 변신과 고블린 패배 연출에서 새 이미지가 사용되는 것을 확인했다.
- 30개 시드로 270개의 맵 시작, 90번의 재도전과 90번의 보스 피격을 확인했다. 1280×720의 100%·125% UI 크기에서 맨 윗줄 체력바가 한 칸 너비 안에 들어가고 줄을 벗어나면 원래 크기로 돌아오는 것을 확인했다.
- 144회의 적 턴에서 이동과 공격 중에도 종별 스프라이트와 도플갱어의 기본 형태가 유지되는 것을 확인했다.
- Windows x64 빌드와 플레이어의 리소스 초기화를 확인했다.
