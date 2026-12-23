# 타이틀 A · 전장 선택 A · 그림 모음 B

2026-12-23 · Unity 6000.3.13f1 · SampleScene · 기존 런타임 uGUI

| 화면 | 적용한 동작 |
|---|---|
| [타이틀](Unity/title.png) | 게임 시작과 그림 모음을 왼쪽에 두고 현재 수집 수를 표시한다. 원래 캐릭터 대기 동작과 마법 효과를 유지한다. |
| [전장 선택](Unity/stages.png) | 세 전장의 스킬, 기록, 잠금을 비교한다. 우측 상단에서 선택한 전장의 그림으로 이동한다. |
| [그림 모음](Unity/gallery.png) | 처음에는 가장 최근 열린 전장부터 보여 준다. 이후에는 마지막 선택을 기억한다. 오른쪽 그림에 마우스를 올리거나 방향키로 이동하면 왼쪽에서 원본 비율로 미리 본다. |
| [잠긴 그림](Unity/defeat-locks.png) | 잠금 조건을 아래에 표시한다. 전장을 클리어하면 해당 그림이 모두 열린다. |
| [확대 보기](Unity/expanded.png) | 볼 수 있는 그림만 넘겨 보고 페이지 수를 표시한다. 닫으면 마지막으로 본 그림으로 돌아간다. |

F1의 이미지 보기가 꺼져 있어도 이미 본편에 쓰는 공용 전장 풍경과 승리 화면을 볼 수 있다. 기존 초상화, 패배 그림, 예전 대체 일러스트는 표시 설정을 따른다. 표시를 끄면 확대 중인 해당 그림도 닫힌다.

## 선택 동작 B

[다섯 줄 타이틀](Unity/selection.gif) · [전장 카드와 갤러리 탭까지 이어서 보기](Unity/selection.mp4)

전술 교본과 설정을 각각 한 줄로 배치했다. 위아래로 게임 시작, 그림 모음, 전술 교본, 설정, 게임 종료를 차례로 이동한다. 선택한 항목의 배경만 오른쪽으로 펼쳐지고 문구, 수집 수, 클릭 영역은 유지된다. 마우스를 움직이면 해당 항목으로 선택이 옮겨 간다.

| 대상 | 기본 너비 → 선택 너비 | 반동 후 정지 |
|---|---|---|
| 타이틀 다섯 줄 | 555 → 641 | 0.216초 |
| 전장 카드 | 562 → 584 | 0.187초 |
| 갤러리 전장 탭 | 274 → 286 | 0.187초 |
| 갤러리 분류 탭 | 264 → 276 | 0.187초 |

너비는 1920×1080 기준이다. 0.092초에 최대 너비에 도달한다. 늘어나는 길이의 23%만큼 더 뻗는 타이틀에 비해 카드와 탭은 9%만 더 뻗는다. 절약 모드에서는 확장과 복귀가 즉시 끝난다.

[MenuSelectionMotion.cs](../../../Assets/Scripts/UI/MenuSelectionMotion.cs)가 선택된 배경을 그린다. [UIButtonFeedback](../../../Assets/Scripts/UI/GameUI.cs)과 [MenuFocusOutline](../../../Assets/Scripts/UI/MenuFocusOutline.cs)은 이 동작을 연결한 버튼에서 기존 전체 확대와 사각 테두리를 생략한다.

## 검증

별도 저장 공간을 쓰는 테스트용 프로젝트에서 [MenuReviewQA.cs](MenuReviewQA.cs)를 `-motionReview` 옵션으로 실행했다. [최종 검사 79건](Unity/checks.txt)이 통과했다. 입력은 Unity Input System의 가상 키보드, 마우스, 게임패드를 사용했다. 본편의 저장 데이터와 해금 코드는 수정하지 않았다.

- 선택 동작은 페이지가 등장한 뒤 측정했다. 녹화 618프레임과 매 프레임 선택을 바꾼 75회 동안 왼쪽 끝, 글자와 입력 영역의 좌표가 유지됐고 인접 카드·탭과 겹치지 않았다. 전장 카드의 최대 너비는 586, 잠긴 카드는 562였다. 절약 모드의 즉시 선택과 해제도 확인했다.

- 첫 화면의 수집 수, 해금 예시 14장·27장·37장, 2스테이지 진행 예시 16장, 전체 그림 37개의 스프라이트를 검사했다.
- 첫 검토에서 그림 아래 글자가 배경에 묻혀 어두운 바탕을 추가하고 원소 아이콘을 시안에 맞췄다. [4:3 전장 선택](Unity/stages43.png)과 [21:9 그림 모음](Unity/galleryWide.png)에서도 카드와 미리보기를 확인했다.
- 다음 검토에서 확대 보기가 잠긴 칸도 페이지 수에 포함하던 문제를 수정했다. 전장 그림 두 장만 열렸을 때 두 번째에서 다음으로 넘기면 첫 번째 그림과 1 / 2 표시가 나온다. 설정 닫기, 전장 복귀, 그림 표시 전환, 전투 시작 버튼의 화면 전환도 확인했다.
- 기존 UnityEditor.Search.SearchDatabase 초기화 예외가 에디터 시작 시 재현됐다. 메뉴 검사 실행은 정상 종료됐다. 실제 물리 장치 조작감과 Windows 실행 파일은 이번 검증 범위에 포함하지 않았다.

## 구현

[TitleScreen.cs](../../../Assets/Scripts/UI/TitleScreen.cs), [StageSelectScreen.cs](../../../Assets/Scripts/UI/StageSelectScreen.cs), [GalleryScreen.cs](../../../Assets/Scripts/UI/GalleryScreen.cs), [StarLayout.cs](../../../Assets/Scripts/UI/StarLayout.cs)를 수정했다. 씬과 패키지는 유지했다.

프로젝트에 설치된 uGUI 문서의 Basic Layout, Rect Transform, Designing UI for Multiple Resolutions, Canvas Scaler, Event System, Input Modules, Graphic Raycaster, Button, Navigation Options를 참고했다. 기존 [A/B 시안](index.html)은 비교용으로 보관한다.
