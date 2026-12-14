# 재화와 자원

골드·열쇠·폭탄·엘리프·스킬 포인트·SP·권능 게이지·체력: 얻는 곳, 쓰는 곳, 모험이 끝나도 남는지.

자세한 규칙: [27 영구 엘리프 계약](../reference/27-permanent-elif-contract.md), [12 스킬·메타 시스템](../reference/12-skill-system-plan.md).

| 화면 이름 | 코드 이름 | 얻는 곳 | 쓰는 곳 | 모험이 끝나면 |
| --- | --- | --- | --- | --- |
| 골드 | `RunResourceType.Gold` | 바닥 골드, 상자·장애물, 아이템 효과 | 상점(시스트·골디) 구매 | 사라짐. 최대 99 |
| 열쇠 | `RunResourceType.Key` | 바닥 열쇠, 상자·장애물, 상점 소모품, 교단 선물 | 잠긴 방 문(보물방·상점), 황금상자, 금고. 닿으면 1개 자동 사용 | 사라짐. 최대 99 |
| 폭탄 | `RunResourceType.Bomb` | 바닥 폭탄, 상자·장애물, 상점 소모품 | F로 놓기. 0.75초 뒤 반경 1.6에서 터지며 빨간 점선 원으로 범위를 보인다. 장애물·비밀 통로·다이아몬드 상자·금고·거미줄 | 사라짐. 최대 99 |
| 엘리프 | `RunResourceType.Elif`, `PermanentElif`, 서버 `User.elifBalance` | 바닥 골드가 일정 확률로 엘리프로 바뀜(`PermanentElif.ConversionChance`), 아이시아의 지갑 | 상점의 엘리프 상품, 상점 업그레이드(투자). **스킬 강화에는 안 씀** | 남음(서버 저장). 포기한 모험의 획득·사용은 없던 일 |
| 스킬 포인트 | `UserCharacterProgress.skillPoints` | 모험 결과 경험치로 레벨업할 때마다 1 | 홈 스킬 강화에서 1회 1 | 남음(캐릭터별) |
| 경험치 | (메타 진행) | 모험 결과 | 캐릭터 레벨업 → 스킬 포인트 | 남음 |
| SP | `PlayerSP` | 소다맛 캡슐(SP 픽업), 상점 소모품, 아이템 효과 | 저학년 스킬(Space) 1회 1 | 사라짐. 기본 최대 3 |
| 권능 게이지 | `PlayerPowerSlot.Charge` | 새 권능은 가득 참, 전투방 첫 클리어 1칸(큰 방 2칸), 보스 2칸, 배터리 1칸 | R로 권능 사용 | 사라짐 |
| 체력(하트) | `Health`, `HealthUnits` | 하트, 상점 소모품, 아이템 효과 | (생존 수치) 1하트 = 2칸, 반 칸 표시. 파란 하트는 보호막 | 사라짐 |

- 상점 소모품: 하트·SP·열쇠·폭탄·배터리. 사면 상점 주인 앞 바닥에 떨어지고 주워서 쓴다(`ShopView.cs`, `game/Assets/Items/Shop/shop-catalog.asset`).
- 마도공학배터리(아티팩트, `artifact-magitech-battery`): 권능 게이지를 필요 칸의 2배까지 저장(`PlayerPowerSlot.cs`).
- 돈과 관련된 스펠·아티팩트는 상점에서 팔지 않는다(배터리는 돈 관련이 아니라 판다).
- 교단 선물은 골드·열쇠·폭탄을 주거나, 스피키의 장난으로 하트·골드·SP를 빼앗는다(`ChapelScript.cs`, `SpeakyGift.cs`).
