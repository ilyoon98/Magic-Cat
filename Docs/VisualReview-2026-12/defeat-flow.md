# 패배 연출과 수집 기록 · 2026-12-16

[DefeatFlowQA.cs](DefeatFlowQA.cs)를 별도 저장 공간을 사용하는 Unity 프로젝트에서 실행했다. 원인별 마지막 피해를 고정하고 바로 다른 적의 타격을 넣어 처치자가 바뀌지 않는지 확인했다. 함정은 실제 발동 함수를 사용했다. 적의 전체 이동·공격 AI는 이 검사 범위에서 제외했다.

이미지 보기 옵션을 켠 상태에서 보드 연출 진행, 표시된 HP 0 스프라이트, 결과 그림, 첫 해금 문구와 갤러리 칸을 검사했다. 시간은 마지막 피격 이후 경과한 초이며, 결과는 전환이 **시작된** 시점이다. 첫 그림 이후에는 재도전으로 같은 전장에 복귀하고, 각 스테이지의 마지막 검사에서는 타이틀로 복귀했다.

| 전장 | 적 ID | 기록 키 | HP 0 텍스처 | 공개(초) | 결과 스프라이트 | 전환(초) | 새 그림 |
|---|---|---|---|---:|---|---:|---|
| 1 | 1 | Goblin | Stage1B_HP0_Goblin | 0.72 | GameOver_Stage1A_Goblin | 1.56 | 표시 |
| 1 | 2 | Orc | Stage1B_HP0_Orc | 0.48 | GameOver_Stage1A_Orc | 1.21 | 표시 |
| 1 | 13 | BriarHound | Stage1B_HP0_BriarHound | 0.48 | GameOver_Stage1A_BriarHound | 1.21 | 표시 |
| 1 | 3 | Centaur | Stage1B_HP0_Centaur | 0.68 | GameOver_Stage1A_Centaur | 1.40 | 표시 |
| 1 | 함정 | Trap | Stage1B_HP0_Trap | 0.48 | GameOver_Stage1A_Trap | 1.20 | 표시 |
| 1 | 1 | Goblin | Stage1B_HP0_Goblin | 0.72 | GameOver_Stage1A_Goblin | 1.45 | 중복 없음 |
| 2 | 4 | Slime | Stage2B_HP0_Slime | 0.48 | GameOver_Stage2A_Slime | 1.20 | 표시 |
| 2 | 5 | Slime | Stage2B_HP0_Slime | 0.48 | GameOver_Stage2A_Slime | 1.20 | 중복 없음 |
| 2 | 7 | Eyeball | Stage2B_HP0_Eyeball | 0.48 | GameOver_Stage2A_Eyeball | 1.20 | 표시 |
| 2 | 8 | ShadowHand | Stage2B_HP0_ShadowHand | 0.48 | GameOver_Stage2A_ShadowHand | 1.20 | 표시 |
| 2 | 12 | EclipseMarten | Stage2B_HP0_EclipseMarten | 0.48 | GameOver_Stage2A_EclipseMarten | 1.21 | 표시 |
| 2 | 6 | Golem | Stage2B_HP0_Golem | 0.72 | GameOver_Stage2A_Golem | 1.44 | 표시 |
| 2 | 함정 | Trap | Stage2B_HP0_Trap | 0.48 | GameOver_Stage2A_Trap | 1.20 | 표시 |
| 3 | 9 | StarMoth | Stage3B_HP0_StarMoth | 0.78 | GameOver_Stage3A_StarMoth | 1.50 | 표시 |
| 3 | 10 | Doppelganger | Stage3B_HP0_Doppelganger | 0.58 | GameOver_Stage3A_Doppelganger | 1.30 | 표시 |
| 3 | 14 | ChronoOwl | Stage3B_HP0_ChronoOwl | 0.48 | GameOver_Stage3A_ChronoOwl | 1.20 | 표시 |
| 3 | 11 | Archmage | Stage3B_HP0_ArchmageDoll | 0.67 | GameOver_Stage3A_Archmage | 1.40 | 표시 |
| 3 | 함정 | Trap | Stage3B_HP0_Trap | 0.62 | GameOver_Stage3A_Trap | 1.35 | 표시 |

갤러리 해금은 룬의 숲 5/5, 월식 회랑 6/6, 별빛 성채 5/5였다. ID 5의 소형 슬라임은 ID 4의 슬라임과 같은 기록을 사용한다. 초상화와 결과 그림의 원본 파일은 그대로 유지했다.
