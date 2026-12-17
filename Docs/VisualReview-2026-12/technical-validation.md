# Windows 빌드와 기존 경고 점검 · 2026-12-17

**결론** · `429ae434`의 Windows 64비트 빌드 성공. Layer Lab 자료는 현재 전장에 쓰이지 않는다. 기본 볼륨 프로필은 빌드에 들어가지만 미해결 항목 2개는 로드 시 제외된다. 에디터 검색 예외는 재현됐다. 아래 결과는 영향 범위 점검이며 원본 자산과 게임 코드는 변경하지 않았다.

## 빌드 기준

- Unity 6000.3.13f1, URP 17.3.0, StandaloneWindows64, Mono, 개발 빌드 꺼짐. `Assets`, `Packages`, `ProjectSettings`를 별도 경로에 복사하고 새 Library로 검사했다.
- 활성 씬은 `Assets/Scenes/SampleScene.unity` 하나다. 비활성 자식까지 포함해 씬에서 누락된 MonoBehaviour는 0개였다. 이미지, 3스테이지 콘텐츠, 오디오, 녹음 효과음, FX 검사 5개가 통과했다.
- 에디터 전용 검사기로 `BuildPipeline.BuildPlayer`와 `DetailedBuildReport`를 실행했다. 결과는 성공, 오류 0건, 경고 1건, 99.6초, 보고 크기 1,032,300,814바이트다. Unity Cloud 인증 토큰이 없어 네이티브 심벌 업로드를 건너뛴 경고다. 로컬 플레이어 생성은 완료됐다.

## 참조 점검

| 대상 | 재현 결과 | 현재 게임에 미치는 영향 |
|---|---|---|
| Layer Lab · 2D Art Maker | 기존 35건은 파일과 스크립트 GUID의 고유 조합 수다. 총 13개 파일의 88개 참조가 28개 미해결 GUID를 가리킨다. | 씬의 재귀 의존성과 빌드 보고서의 패킹 경로 양쪽 모두 `Assets/Layer Lab/`이 0건이다. 해당 데모를 열거나 프리팹을 재사용할 때는 원래 의존성을 복원해야 한다. |
| DefaultVolumeProfile | 미해결 GUID 4개 중 `OutlineVolumeComponent`와 `OasisFogVolumeComponent`만 [목록](../../Assets/Settings/DefaultVolumeProfile.asset#L445)에 연결됐다. `TestAnimationCurveVolumeComponent`와 `TestVolume`은 목록 밖의 하위 자산이다. | URP 전역 설정이 프로필을 참조하며 두 자산 모두 패킹됐다. URP의 `VolumeProfile.OnEnable`이 null을 제거해 21개 중 19개가 로드됐다. 저장값은 외곽선 `Enabled = 0`, 안개 `Density = 0`이다. 효과를 다시 사용할 때는 해당 구현과 원래 설정을 함께 확인한다. |
| [EnemyUnit.cs](../../Assets/Scripts/Units/EnemyUnit.cs) | `CombatIntentIndicator`가 먼저 선언되고 파일명과 일치하는 `EnemyUnit`이 뒤에 있다. `MonoScript.GetClass()`의 실제 반환값은 `EnemyUnit`이다. | 현재 파일명 경고로 인한 Unity 바인딩 실패는 확인되지 않았다. 별도 표시기는 런타임에 추가한다. |

Layer Lab 프리팹을 로드해 누락 컴포넌트 36개를 확인했다. `Panel_Parts` 27개, `ButtonLink` 4개, `ComonButton` 3개, `ColorButton`과 `@CharacterPrefabUtility` 각각 1개다. 나머지 참조는 `Demo_Casual.unity` 45개와 데이터 자산 7개다. Unity의 `GUIDToAssetPath`로 두 그룹의 미해결 GUID 32개가 모두 빈 경로임을 확인했다.

## 에디터 예외의 재현 조건

1. 같은 프로젝트를 경로 길이가 다른 두 위치에서 각각 임포트했다. Collections 테스트 DLL인 `System.Runtime.CompilerServices.Unsafe.dll`의 전체 경로가 268자인 경우 파일이 있는데도 `DirectoryNotFoundException`이 발생했고 228자인 경우 발생하지 않았다. 긴 경로에서도 빌드는 완료됐다. 다음 격리 검사는 경로를 짧게 잡는다.
2. 두 복사본 모두 즉시 종료하는 배치 검사에서는 검색 예외가 없었다. `-quit`을 빼고 `EditorApplication.EnterPlaymode()`로 씬을 실행하자 양쪽에서 모두 `Start Indexing on Editor startup` 직후 `ArgumentOutOfRangeException`이 발생했다. 호출 경로는 `UnityEditor.Search.SearchInit.IndexationOnStartup` → `GetDefaultSearchDatabase` → `SearchDatabase.EnumerateAll`이다. 패키지 경로를 줄여도 검색 예외는 남는다.
3. 두 실행 모두 예외 이후 타이틀 대기 상태로 16프레임까지 진행했다. 플레이어 로그에서는 같은 예외가 없었다. 검색 인덱스의 내부 원인이나 에디터 전체 검색 결과의 정확성까지 확인한 것은 아니다. 검색 설정과 캐시는 원본에서 변경하지 않았다.

## 독립 실행 검사

실제 플레이어에 검사 코드가 섞이지 않도록 두 번째 복사본의 회사명과 제품명을 각각 `MagicCatsVisualQA`, `ReleaseSmoke17`로 바꿨다. 두 빌드의 패킹 경로 목록을 비교했을 때 테스트 빌드에만 `Assets/ReleaseSmoke17.cs`가 추가됐다. 자동 검사는 이 별도 실행 파일로 진행했다.

| 환경 | 결과 |
|---|---|
| Direct3D 11 · 1280×720 · 배치 | 9개 맵, 재도전 3회, 홈 대기 상태 복귀 3회, 오류 0건, 종료 코드 0 |
| Direct3D 12 · 1920×1080 · 창 모드 | 같은 검사를 모두 통과했다. 오류 0건, 종료 코드 0 |

- 두 환경 모두 런타임의 기본 프로필 19개와 씬 프로필 4개에 null 항목이 없었다.
- 루미와 오크를 가로 두 칸 간격에 배치했다. `CombatIntentIndicator` 생성, 공격 대상 칸의 위험 표시, 루미 일반 공격 후 오크의 체력 감소를 확인했다.
- 각 스테이지의 첫 맵에서 일시정지 후 재도전했다. 맵 전환은 `AdvanceMap()`으로 호출했다. 켄타우로스 8, 골렘 10, 대마법사 12의 초기 체력과 피해 1을 직접 적용한 뒤의 체력 감소를 확인했다.

### 화면 확인

숨긴 창의 기본 캡처가 투명해 별도 검사에서 게임 카메라를 1280×720 렌더 텍스처에 연결하고 UI 캔버스를 카메라 모드로 잠시 전환했다. 아래는 이 방식으로 확인한 화면이다. 원래 창의 화면 출력이나 1920×1080 픽셀 배치 검증에는 사용하지 않았다.

| [오크의 피해 예고](windows-intent.png) | [켄타우로스](windows-boss-1.png) |
|---|---|
| ![오크 머리 위 피해량과 위험 칸](windows-intent.png) | ![룬의 숲 보스 체력 8/8](windows-boss-1.png) |
| [골렘](windows-boss-2.png) | [대마법사](windows-boss-3.png) |
| ![월식 회랑 보스 체력 10/10](windows-boss-2.png) | ![별빛 성채 보스 체력 12/12](windows-boss-3.png) |

## 남은 실기기 확인

스테이지별로 실제 키보드·마우스와 게임패드로 이동, 조준 취소, 공격, 재도전을 해 본다. 스피커나 헤드폰으로 보스 경고가 끝날 때 사이렌이 끊기는지, 여러 적이 동시에 맞을 때 피격음이 묻히거나 과하게 커지지 않는지 듣는다. 이번 검사는 게임 함수를 직접 호출했으므로 수동 플레이로 전 맵을 클리어하거나 실제 장치의 조작감과 음량을 평가한 기록은 없다. 이전 [가상 입력과 전환 검사](battle-checks.md)도 함께 참고한다.
