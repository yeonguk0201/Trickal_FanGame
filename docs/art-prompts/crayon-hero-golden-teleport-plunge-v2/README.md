# 황금 크레용사용 수직 내려찍기 v2

게임의 황금 스탠딩 `CrayonHero_Awakened.png`를 기준으로 낙하와 착지 자세를 다시 만들었다. 등 날개는 원화처럼 어깨 뒤에서 좌우로 펼쳐지는 둥근 세 갈래 날개로 그리고, 프레임별 폭을 정렬했다. 검신은 스탠딩 원화에서 분리해 아래로 돌려 합성했다. 원화의 넓은 면, 비대칭 검끝, 금색 세 잎 문양을 사용하며, 손잡이와 가드는 낙하 자세 원화에서 가져왔다. 착지 프레임에서는 바닥 아래에 들어가는 검신을 가렸다.

프레임은 `game/Assets/Art/Bosses/FairyKingdom/Movement/`에 있다.

| 동작 | 프레임 파일 접두사와 순서 |
| --- | --- |
| 순간이동 도약 | 기존 `CrayonHero_Golden_TeleportLeap_`의 `0 → 1 → 2 → 3` |
| 공중 재등장 | 기존 `CrayonHero_Golden_SwordPlungeArrival_0.png` → 새 `CrayonHero_Golden_SwordPlungeArrivalV2_1.png` |
| 수직 내려찍기 | 새 `CrayonHero_Golden_SwordPlungeV2_`의 `0 → 1 → 2` |

새 PNG 4장은 960×1024 RGBA, 중앙 피벗, PPU 400이다. 재등장 두 번째 프레임은 첫 낙하 프레임의 몸과 검신을 세로로 나눠 만들어, 새 자세로 바로 이어지게 했다. [전체 연결 미리보기](./teleport-to-plunge.gif)는 v1과 같은 재생 시간을 사용한다.

내장 ImageGen으로 스탠딩 원화의 날개를 크게 옆으로 펼친 낙하와 착지 자세를 제작했다. 날개 폭을 정렬하고 원화 검신을 합성한 뒤 프레임 여백, 검끝 높이 변화, 착지선 y=732px에서의 접지를 PNG와 GIF에서 확인했다. Unity Play 검수는 패턴 연결 후 진행한다.
