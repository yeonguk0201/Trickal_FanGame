# 샤샤 실시간 물줄기 비교 프로토타입

작성: 2026-10-12. 갱신: 2026-10-13. 상태: **사용자 실제 Play 비교에서 개선 확인·제작 방향 채택, 커밋 전 Unity 전용 검사·공격/원본 에셋 회귀 통과, 물다운 표현 보강·미확인 Play 조건 대기**.
샤샤 하나를 대표 효과로 비교한 뒤, 사용자는 메시·셰이더·월드 입자 합성을 앞으로의 제작 방향으로 결정했다. 최종 미술 완성이나 모든 검증 완료를 의미하지 않는다.

## 구성과 범위

- 대상: `artifact-shasha-jar`의 기본 공격, 다중 줄기와 커터·팽이의 짧은 연결 줄기.
- `ProceduralWaterStream.cs`: 월드 좌표 띠 메시 80구간, 분출 시간 곡선, 외곽 파동, 별도 물방울 Particle System.
- `ProceduralWaterStream.shader`: URP Universal2D 패스, 시간에 따라 흐르는 노이즈·물결·끊어진 포말, 어두운 외곽과 청록색 내부. 텍스처·프레임 시트·AI 이미지 생성 없이 계산한다.
- 원본 진행 방향은 +X이며 런타임 경로 방향으로 배치한다. v1은 중심선이 직선이고 외곽만 바뀌었으며, 아래 v2에서 양 끝을 고정한 진행 물결로 보강했다. 몸통 장식 폭은 판정 폭의 약 1.44배에 파동을 적용한다.
- 피해 폭·공격 주기·최대 사거리·관통·넉백·시너지 규칙은 유지한다. 본체 표시는 기존 최대 0.12초, 분열·튕김은 0.08초다. 표시 중 발사점과 벽 끝점만 갱신하며 피해를 다시 계산하지 않는다. 방향은 해당 발사 시점 방향을 유지한다.
- 물방울은 World 공간, 최대 96개/줄기로 제한한다. 본체보다 짧게 남아 날아가며 별도 프레임 에셋을 쓰지 않는다. 벽 물보라는 방 안쪽 방향으로 방출하고 현재 벽 끝 평면 밖을 자른다.
- 공격 불가·사망·비활성화·A/B 전환에서 본체와 입자를 제거한다. 위치가 한 프레임에 4월드 단위를 넘게 바뀌면 방 이동/텔레포트로 간주해 잔여 표시를 지운다.
- 시각 효과는 `UnityEngine.Random`을 사용하지 않는다. 입자는 별도 고정 시드로 생성한다.
- 기존 PNG·GUID·씬·프리팹은 교체하지 않았다. 이전에 생성한 분리형 원화 초안은 이번 구현에서 사용하지 않는다.
- 2026-10-13 사용자 비교로 제작 방향은 채택했다. 기존 효과의 일괄 교체와 샤샤 최종 미술 완성은 범위에 포함하지 않는다.

## 실제 게임 비교

1. `Assets/Scenes/SampleScene.unity`를 열고 Play한다.
2. `F1 > — Artifact — > Show artifact drops > Drop 샤샤의 항아리`로 얻는다. 기존 에셋 자동 수집 목록을 사용한다.
3. 획득 후 같은 섹션의 `Shasha: realtime water (off = original)`을 켜면 새 효과, 끄면 기존 이미지다. 기본값은 새 효과이며 전환은 다음 발사부터 적용한다. 전환해도 공격 쿨다운을 초기화하지 않는다.
4. 방향키로 쏘면서 이동하고, 정지·수직·수평·대각선·벽 근처에서 비교한다. 새 효과의 시작점이 플레이어에 붙고 끝점은 벽에 닿는지, 물결이 흐르며 물방울은 플레이어와 별개로 날아가는지 확인한다.
5. 칸나의 대포·다중 투사체·다야의 다이아몬드 커터·칸타의 팽이를 F1 Drop으로 조합한다. 매우 짧은 벽 경로, 여러 줄기, 분열·튕김을 확인한다.
6. 방 이동·사망·일시정지·비교 토글 후 잔여 효과가 남지 않는지 확인한다. 피해 횟수와 발사 주기는 두 표시에서 같아야 한다.

사용자 미술 검수 기준: 실제 게임 크기의 물 가독성, 캐릭터 가림, 이동 중 연결, 벽 접촉, 분출 리듬, 기존 표현보다 자연스러운지. 사용자 확인이 있는 범위만 완료 표시한다.

## 비교 결과와 원인·해결 (2026-10-13)

- 사용자 실제 Play 평가: 새 효과가 기존보다 훨씬 좋다고 확인했다. 더 물줄기처럼 보이도록 모습·보조 효과를 다듬을 여지는 남겼다. 개별 방향·시너지·취소 조건 전체를 확인했다고 확대 해석하지 않는다.
- 기존 방식: 완성된 단일 PNG 전체를 경로 길이에 맞춰 늘렸다. 표면과 외곽이 정적이고 길이에 따라 시작/끝 모양도 함께 변형되어 흐르는 물보다 늘어난 그림처럼 보일 수 있었다.
- 이동 관련 코드상 원인 후보: 플레이어의 자식인 그림이 움직이는 동안 길이는 발사 순간 계산값을 유지했다. 벽 끝점이 갱신되지 않아 접촉 위치가 어긋날 수 있었다. 이 후보를 사용자 영상으로 단독 입증한 것은 아니다.
- 해결: 직선 중심선 위의 메시 외곽·내부 물결을 시간에 따라 변화시키고, 월드 공간 물방울과 벽 물보라를 독립적으로 표시했다. 표시 중 발사점과 벽 끝점을 갱신한다. 공격 판정은 분리해서 유지했다.
- 초기에 정적 분리 원화부터 만든 접근은 사용자가 요청한 실시간 VFX 대안과 달라 제작 방향을 바꿨다. 분리 원화를 런타임에 적용하거나 실패한 애니메이션으로 검증한 것은 아니다.
- 확인 근거: 사용자 실제 비교 발언과 제작 방식 채택 요청. C# 컴파일 확인은 기존 실행 기록을 따른다. 수정 후 전용 검사·기존 공격/원본 에셋 회귀는 2026-10-13 커밋 전 배치에서 통과했다. 개별 Play 조건 전부를 확인한 것은 아니다.

## 확정한 제작 방향과 유지 범위

- 새 효과·어색한 효과 개선은 메시 + 시간 변화 셰이더 + 독립 파티클 합성을 우선 검토한다. 각 요소는 필요한 경우에만 사용한다.
- 모든 효과를 같은 방식으로 강제하거나 이미지·프레임 재료를 폐기하지 않는다. 에르핀 저학년은 현재 사용자가 무난하다고 평가한 표현을 유지하는 후보이며, 폭탄도 현재 외형을 살리는 시간 변화 보강을 우선 검토한다.
- 폭탄은 실제 표시 경로별 프레임 수를 확인한 뒤 발생·팽창·소멸을 보강한다. 이 기록은 폭탄 재제작 완료나 현재 모든 폭발이 단일 프레임이라는 검증을 뜻하지 않는다.
- 현재 기준은 `docs/reference/25-combat-effects-guide.md`에 반영했다.

## 검증과 렌더 메뉴

- 단독: `Trickal Fan Game > Effects > Verify Shasha Realtime Water Prototype`.
- 배치: `TrickalFanGame.Editor.ShashaWaterPrototypeVerification.Verify`, `-batchmode -quit`, 그래픽 장치 사용.
- 커밋 전 회귀 배치: `TrickalFanGame.Editor.ShashaWaterPrototypeVerification.VerifyWithRegressionsBatch`. 전용 검사와 기존 물줄기 공격 규칙, `FairyKingdomArtworkVerification.Verify`의 원본 에셋 연결을 함께 확인한다.
- 검사: 셰이더 오류, 6방향·길이 0.02/0.2/3/40의 제한된 중심 물결·고정 끝점·움직이는 외곽·벽 안쪽 접촉 포말, 부모 반전/스케일과 독립, 종료/취소, 월드 입자 제한, 비교 전환의 쿨다운 보존. 기존 `Week23Passive4Verification.Verify`의 공격 규칙 검사도 같은 호출에서 실행한다.
- 기대 성공 로그: `Shasha realtime water prototype verification passed`.
- 정지 비교 렌더: `Trickal Fan Game > Effects > Export Shasha Water Comparison`. Edit Mode에서 실행한다. 원본 씬을 저장하지 않는 임시 Preview Scene을 사용한다. 결과는 `output/art-review/shasha-water/unity-comparison.png`이며 위가 기존 이미지, 아래가 새 본체다. 입자·실제 배경·움직임 검수는 별도다.
- 검사+렌더 배치: `TrickalFanGame.Editor.ShashaWaterPrototypeVerification.VerifyAndExportBatch`.

실행 기록:

- Unity 배치를 처음 시도했을 때 같은 프로젝트의 `Week25Trap1Verification.VerifyWithRegressionsBatch`가 실행 중이어서 시작 전에 종료 코드 1로 막혔다. 기존 프로세스를 종료하지 않았다.
- 잠금이 풀린 뒤 실행한 전용 검증에서 `MaterialPropertyBlock`의 MonoBehaviour 필드 초기화 오류를 발견해 `Initialize`로 옮겼다.
- 수정 후 재시도는 사용자가 연 Unity Editor가 프로젝트를 점유해 시작 전에 종료 코드 1로 막혔다. 최종 셰이더·동작 검증 성공으로 처리하지 않는다. 로그: `output/shasha-water-prototype-verify.log`.
- Unity에 포함된 Roslyn 컴파일러와 프로젝트 응답 파일을 사용해 런타임·Editor C#를 별도 `output/shasha-compile/`에 컴파일했다. 두 종료 코드 0. 기존 `TestRunSender.sendAsCleared` 미사용 경고가 있으며 이번 코드의 오류는 없다. 이는 Unity 검증 실행·셰이더 렌더·Play 검수를 대체하지 않는다.
- 2026-10-13 커밋 전 `ShashaWaterPrototypeVerification.VerifyWithRegressionsBatch`를 그래픽 장치가 있는 Unity 6000.3.22f1에서 실행했다. 종료 코드 0과 `Shasha realtime water regressions passed` 성공 로그를 확인했다. 전용 메시·셰이더 검사, 기존 공격·시너지 규칙, 원본 에셋 연결 회귀를 통과했다. 로그: `output/shasha-water-precommit.log`. 이전 잠금으로 미실행했던 자동 검사 상태를 이 결과로 갱신하며, 사용자 미술 확인은 앞 절의 범위만 유효하다.

## 다음 작업

샤샤의 물다운 실루엣·포말·물보라를 보강하고 비교한다. 변경 후 영향받는 자동 검증과 미확인 Play 조건을 확인한다. 용사용 등 다른 효과는 각각의 개선 작업 때 같은 기준을 적용하며 일괄 전환하지 않는다.

2026-10-13 Scene 뷰 미리보기 제작 기준을 확정했다. 샤샤에도 게임 Play 없이 전체 재생·시간 조절·본체/물방울/물보라 개별 표시와 경로 조절을 할 Editor 미리보기를 후속으로 마련한다.
현재는 미구현이며 기존 정지 PNG 출력과 구분한다. 기준은 `docs/reference/25-combat-effects-guide.md` §5.D, 도구 계획은 `docs/plans/active/13-development-tooling-plan.md`의 Scene 뷰 미리보기 항목을 따른다.

## v2: 펌프 물결과 접촉 포말 (2026-10-13)

- 본체: 진행 방향으로 이동하는 굵기 맥동과 중심선 굴곡을 합성했다. 양 끝은 경로에 고정하고, 중심 굴곡은 판정 폭의 0.4배 이내로 제한한다. 판정은 기존 직선을 유지한다. 시작·끝에서 0.24월드 단위에 걸쳐 굴곡을 줄여 짧은 경로의 과도한 꺾임을 피한다.
- 표면: 평행한 포말 외에 굽은 가로 물결 마루가 발사 방향으로 흐른다. 본체 길이·공격 주기·피해·시너지는 변경하지 않았다.
- 접촉: 벽 끝점에 별도 메시·셰이더의 부채꼴 청록 포말을 배치하고, 접촉면에서 양옆으로 퍼지는 흰 포말과 방 안쪽으로 되튀는 물방울을 합성한다. 접촉 메시 깊이는 경로 길이로 제한한다. 자유 끝점·분열/튕김 연결에는 벽 충돌 포말을 만들지 않는다. 적은 관통 대상이므로 적 위치에서 본체가 끊어지는 연출은 추가하지 않았다.
- 물방울: 분출 중 최대 초당 60회 방출 기회를 두며 프레임당 몸통 1~5개·접촉 4개, World 공간·최대 96개 제한을 유지한다. 게임의 전역 난수는 소비하지 않는다. 본체/포말은 기존 0.12초 표시 후 사라지고 물방울은 자체 수명으로 감쇠한다.
- Edit Mode 미리보기: `Trickal Fan Game > Effects > Preview Shasha Water`에서 `Open / reset Scene preview`를 누른다. 임시 Preview Scene에 같은 런타임 효과를 만든다. 길이·굵기·방향·벽 접촉, 본체/물방울/접촉 포말 표시, 반복·속도·시간 슬라이더·재시작을 제공한다. 시간 변경마다 고정 시드와 1/60초 간격으로 같은 방출 규칙을 재시뮬레이션한다. 원본 씬 저장이나 피해 로직 호출은 하지 않는다.
- 미리보기 한계: 현재 효과 단독 보기다. 실제 캐릭터·배경 및 기존 이미지 A/B는 SampleScene Play로 확인한다. 시작점 이동 조작과 실제 배경 합성은 후속이다. Unity 6000.3의 내부 `SceneView.customScene` 연결을 지원 여부 확인 후 사용하며, 미지원 Editor에서는 오류를 안내하고 임시 리소스를 정리한다.
- 수동 검수: `SampleScene` Play → `F1 > — Artifact — > Show artifact drops > Drop 샤샤의 항아리` → `Shasha: realtime water` 켜기. 이동·수직/대각선·벽 가까이·짧은 줄기에서 물결이 앞으로 흐르는지, 접촉 포말이 벽 안쪽으로 퍼지는지, 여러 줄기가 캐릭터를 과하게 가리지 않는지 확인한다. 비교 토글의 끄기는 최초 원본 PNG이며, v1 절차적 효과와의 비교 토글은 아니다.
- 자동 검증: 최종 `ShashaWaterPrototypeVerification.VerifyAndExportBatch` 결과는 아래 실행 기록에 남긴다. Scene 뷰 조작·Play 미술 수용은 자동 검증과 구분하며 아직 확인 대기다.
v2 최종 실행 기록: Unity 6000.3.22f1에서 `ShashaWaterPrototypeVerification.VerifyAndExportBatch` 종료 코드 0. `Shasha realtime water prototype verification passed`와 `Passive-4 verification passed`를 확인했다. 로그: `output/shasha-water-wave-verify.log`. 본체·접촉 포말의 정지 PNG를 직접 확인했다(위 원본/아래 v2). 처음 실행의 미리보기 내부 API 접근 컴파일 오류를 가드된 어댑터로 수정했고, 이후 검사 다음 렌더에서 발생한 리소스 소실은 렌더를 먼저 실행하도록 호출 순서를 수정했다. 최종 결과는 두 문제 수정 후의 실행이다. 이미지로 포말·물결 형태를 확인한 것이며 실제 Play 미술 승인이나 미리보기 UI 조작 확인을 뜻하지 않는다.

## v3: 벽 충돌 물보라 개선 (2026-10-13, 미술 검수 대기)

- 요청: 끝부분이 벽에 부딪혀 터지는 느낌이 약하다는 사용자 피드백. 기존 삼각형 접촉 포말을 교체했다. 대표 형태는 접촉점을 중심으로 방 안쪽에 퍼지는 반원형 물보라이며, 갈라진 외곽·흰 포말 테두리·부분적으로 뚫린 내부를 같은 실시간 셰이더로 만든다. 새 PNG는 사용하지 않는다.
- 움직임: 접촉 메시가 초기 크기 45%에서 빠르게 펼쳐진다. 깊이와 옆 퍼짐은 별도로 계산하고 깊이는 경로 길이로 제한한다. 벽 끝에서는 본체의 끝 알파 감쇠를 제거해 포말까지 물이 이어지도록 한다. 자유 끝점은 기존 감쇠를 유지한다.
- 물방울: 첫 벽 접촉 방출을 18개 묶음으로 만들고 이후 방출은 3개씩 유지한다. 옆과 뒤로 되튀는 속도·크기 차이를 늘리고 수명에 따라 축소한다. World 공간, 총 96개 제한, 벽 평면 클리핑, 전역 난수 미사용을 유지한다. 미리보기 재시뮬레이션도 최초 방출 상태를 초기화한다.
- 범위: 피해·공격 주기·본체/포말 표시 종료 시점은 변경하지 않았다. 기존 Scene 미리보기의 시간·방향·길이·레이어 조작을 그대로 사용한다. 기존 PNG 및 GUID는 유지한다.
- 자동 검증: `ShashaWaterPrototypeVerification.VerifyAndExportBatch` 실행을 시도했으나 Unity가 프로젝트 경로 확인 직후 종료 코드 1로 끝났다. 검증 성공/렌더 로그가 없고 구체 원인은 로그에 없어 잠금으로 단정하지 않는다. 로그: `output/shasha-water-impact-verify.log`. 이전 v2의 성공 결과를 v3에 적용하지 않는다.
- 대체 확인: 현재 Unity Bee 응답 파일과 포함된 Roslyn으로 런타임 C#를 별도 출력 위치에 컴파일하여 종료 코드 0. 기존 `TestRunSender.sendAsCleared` 미사용 경고만 확인했다. `git diff --check` 통과. 셰이더 컴파일·실제 렌더·Play 미술 검수는 미확인이다.
- 수동 확인: Edit Mode의 `Trickal Fan Game > Effects > Preview Shasha Water` → `Open / reset Scene preview` → `Wall contact` 켜고 `Loop playback` 재생. 접촉점에서 빠르게 펼쳐지는 포말과 뒤로 튀는 물방울을 확인한다. 길이 0.02/0.2/5.5, 수평/수직/대각선에서도 벽 바깥으로 핵심 메시가 넘어가지 않아야 한다. `Verify Shasha Realtime Water Prototype` 메뉴의 기대 로그는 `Shasha realtime water prototype verification passed`다.
- 실제 크기 검수: SampleScene Play → `F1 > — Artifact — > Show artifact drops > Drop 샤샤의 항아리` → `Shasha: realtime water` 켜기. 벽 근처·다중 줄기에서 충돌 타격감과 캐릭터 가림을 확인한다. 현재 상태는 구현 적용·사용자 미술 검수 대기이며 승인 완료로 처리하지 않는다.

## v4: 발사구 분출·물안개·실루엣 보강과 미리보기 합성 (2026-10-18, 미술 검수 대기)

- 발사구 분출: 시작점에 별도 메시·셰이더(`_Muzzle`)로 물 덩어리와 옆으로 갈라지는 꽃잎형 물살을 만든다. 본체보다 한 단계 아래 정렬로 그려 본체 시작을 감싸고, 첫 0.3 구간에 크게 열린 뒤 펌프 박자에 맞춰 숨쉰다. 앞쪽 길이는 경로 길이로 제한해 벽을 넘지 않는다. 커터·팽이의 연결 줄기(transient)는 적에서 시작하므로 표시하지 않는다.
- 물안개: 물방울과 별도인 World 공간 Particle System(`_Mist`, 최대 32개). 벽 접촉 첫 방출 6개 뒤 2틱마다 1개, 본체에서 3틱마다 1개, 발사구에서 첫 틱 2개. 벽 평면 밖은 자른다. 별도 시드 카운터를 써서 기존 물방울 배치를 바꾸지 않는다.
- 실루엣: 띠 메시를 판정 폭 기준 1.18배 넓혀(셰이더 `HALO`와 일치) 테두리에 맺혀 흐르는 물방울을 그린다. 물 테두리 자체의 화면 크기는 유지한다. 한쪽에 끊어진 반사광, 양쪽 테두리에 따로 흐르는 굴곡, 둥근 시작부, 자유 끝점의 노이즈 부서짐을 추가했다. 벽 끝은 계속 포말까지 이어진다.
- 벽 물보라: 충돌 물방울 크기를 판정 폭의 0.24~0.66배에서 0.14~0.42배로 줄였다. 확대 렌더에서 비눗방울처럼 보였기 때문이다.
- 피해·공격 주기·판정 경로·본체 표시 종료 시점은 바꾸지 않았다. `UnityEngine.Random`은 쓰지 않는다. 기존 PNG·GUID는 유지한다.
- 미리보기: `Trickal Fan Game > Effects > Preview Shasha Water`에 `Source motion`(이동 속도·방향, 벽은 고정하고 매 단계 경로를 다시 계산), `Nozzle gush`·`Mist` 레이어, `Room floor, wall, Erpin` 배경 합성(요정마을 `floor.png`의 grass, `vertical-walls.png`의 wall-right, `Erpin_Walking`)을 추가했다. 시간 슬라이더는 0~0.6초로 늘려 물안개 소멸까지 본다. 배경은 임시 Preview Scene에만 만들고 저장하지 않는다.
- 렌더 출력: `Export Shasha Water Comparison`이 기존 `unity-comparison.png` 외에 0.06초 시점의 전체 레이어(`unity-layers.png`), 발사구·벽 확대(`unity-layers-nozzle.png`, `unity-layers-wall.png`), 단독 레이어(`unity-layer-nozzle-gush.png`, `unity-layer-mist.png`)를 `output/art-review/shasha-water/`에 저장한다.
- 자동 검증: Unity 6000.3.22f1에서 `ShashaWaterPrototypeVerification.Verify` 종료 코드 0과 `Shasha realtime water prototype verification passed` 확인. 발사구 분출의 표시·경로 내 범위·만료·연결 줄기 비표시, 물안개 World 공간·개수 제한·벽 방출, 취소 시 제거를 새로 검사한다. 로그: `output/shasha-water-extras-verify.log`. 렌더 PNG는 직접 확인했다. 물안개는 의도적으로 옅어서 정지 렌더에서는 잘 드러나지 않는다.
- 미확인: 미리보기 창 조작(이동·배경 토글)과 실제 Play 미술 검수. 확인 경로: Edit Mode `Preview Shasha Water` → `Open / reset Scene preview` → `Move speed` 5, `Loop playback`. Play는 `SampleScene` → `F1 > — Artifact — > Show artifact drops > Drop 샤샤의 항아리` → `Shasha: realtime water` 켜기.
- 커밋 전 회귀: `ShashaWaterPrototypeVerification.VerifyWithRegressionsBatch` 종료 코드 0, `Shasha realtime water regressions passed` 확인. 로그: `output/shasha-water-extras-precommit.log`. 사용자는 2026-10-18 결과물을 보고 이 수준으로 수용했다.
- 사용자 수동 확인(2026-10-18): 미리보기와 실제 Play를 포함한 v4 수동 확인 항목을 모두 확인했고, 다중 줄기의 캐릭터 가림 정도도 괜찮다고 확인했다. 샤샤 물줄기의 물다운 보강은 이 v4로 완료한다.
