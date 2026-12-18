Handed over at min 8 of 6 (134 %), OVER BUDGET. Open: 7 (lone-px 7.3 %, limit 1 %; view-drawn not ticked; side-parts not ticked; limb-split not ticked; marks-hold not ticked; whole-px not ticked; and 1 more).

# 원소 바닥 B안 · Unity 적용 기록

위 문장은 pixelcore의 캐릭터 시트 검사 결과다. 6분은 제작 중 시트 검사용으로 설정한 시간이다. 오크를 제외한 이펙트 레이어만 검사했으며 캐릭터 자세 항목은 미검사 상태다. 불티·잎·물방울·파편이 흩어지는 장면의 단독 픽셀 비율은 7.3%로 캐릭터 기준인 1%를 넘었다. 작은 입자를 유지하고 실제 게임의 오크와 겹쳐 확인했다.

[Unity 녹화](floor-pixels.mp4) · [짧은 반복 영상](floor-pixels.gif) · [생성 스크립트](render-floor-pixels.mjs) · [pixelfx 라이선스](pixelfx-LICENSE.txt)

## 제작

pixelfx의 불꽃 시뮬레이션과 불길, 뿌리와 잎의 나선, 파도와 물보라, 지면 충격과 돌 파편을 각각 겹쳤다. pixelcore의 색상 단계와 조명 팔레트를 만든 뒤 Oklab 색상표로 정리했다. Unity에서는 128×128px 16프레임을 초당 24프레임으로 재생한다. 바닥 발동과 후속 피해를 구분해 피해 시점에는 앞쪽 레이어를 짧게 한 번 더 재생한다.

프로젝트 루트에서 Node.js 24와 `@napi-rs/canvas`가 있는 환경으로 아래 명령을 실행한다. pixelfx는 `5294518ce7c72e48b6100a744596e0acf57f2826`, pixelcore는 0.2.0을 사용했다.

```sh
node Docs/VisualReview-2026-12/render-floor-pixels.mjs <pixelfx 경로> <pixelcore 경로> <기존 출력 폴더>
```

출력 중 `Floor*Back.png`와 `Floor*Front.png` 8개만 `Assets/Resources/Effects`에 넣는다. 프레임 크기, 파일명과 기존 메타 파일을 유지한다. `contact.png`는 오크와 겹침을 비교하는 검토용이다.

## 확인

Unity 6000.3.13f1의 별도 프로젝트 복사본에서 오크와 원소를 배치했다. 영상은 비교를 위해 카메라를 확대하고 이동과 상태 갱신 시점을 지정했다. 효과음은 게임에서 재생된 클립을 해당 프레임에 맞춰 합쳤다.

| 시작 | 장면 | 확인 결과 |
|---|---|---|
| 0초 | 불 | 밟을 때 HP 5 유지, 화상 후 4 |
| 3.6초 | 나무 → 불 | 전도 소비, 화상 후 HP 3 |
| 7.2초 | 물 → 맵 끝 | 2칸 이동 후 HP 3 |
| 10.8초 | 물 → 땅벽 | 1칸 이동 후 HP 1, 벽 유지 |

좌우·상하 밀치기, 일시정지 중 프레임 유지, 재개, 절약 모드, 앞뒤 레이어 소멸을 확인했다. 원소 바닥의 피해 계산과 발동 조건은 기존 코드를 사용한다. 에디터 시작 중 검색 인덱스 예외가 별도로 기록됐으며 플레이 검증은 끝까지 통과했다.
