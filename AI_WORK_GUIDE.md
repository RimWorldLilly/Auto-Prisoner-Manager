# AI_WORK_GUIDE.md — Auto Prisoner Manager

> 작업 시작 전 [RimWorldModBase README.MD](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)를 처음부터 끝까지 읽는다. 공통 빌드·경로·버전·CHANGELOG 규칙은 베이스 문서를 따른다.

## 1. 프로젝트 정보

- 표시 이름: Auto Prisoner Manager
- 저장소: https://github.com/RimWorldLilly/Auto-Prisoner-Manager
- PackageId: lilly.autoprisonermanager
- 지원 게임: RimWorld 1.7
- TargetFramework: net10.0
- Assembly: AutoPrisonerManager.dll
- Namespace: AutoPrisonerManager
- Harmony ID: lilly.autoprisonermanager
- 필수 의존성: Harmony
- 선택 연동: Auto Seller (Package ID: Supes.AutoSeller.Core)
- Auto Seller Plus By Lilly는 필수 의존성이 아님
- 현재 모드 버전: 1.1.32

## 2. 핵심 동작

### 2.1 우호도 우선 석방

AutoPrisonerManagerLogic은 플레이어 정착지의 수감 폰을 검사한다. 포로의 원래 세력은 Pawn.Faction, 수감한 세력은 Pawn.HostFaction이며, 실제 석방 보상은 원래 세력에서 HostFaction으로 적용된다.

보상 예상치는 RimWorld의 Faction.Notify_MemberExitedMap 흐름을 따르도록 계산한다.

- 정신 상태가 아니고 출혈률이 0.001 미만이면 기본 12점
- 해당 폰이 세력 지도자면 추가 40점
- mindState.timesGuestTendedToByPlayer를 최대 10점까지 추가
- 예상 점수가 양수이고 Faction.TryAffectGoodwillWith의 거부 조건에 해당하지 않으며 현재 우호도가 100 미만일 때 대상이 된다. 정착지 공격 여부를 확인할 수 없는 경우는 안전하게 석방 후보에서 제외한다.

실제 기본 게임의 보상은 Pawn이 Released 상태로 안전하게 맵을 떠날 때 적용된다. 모드는 GuestTracker의 interactionMode를 PrisonerInteractionModeDefOf.Release로 변경해 기본 WorkGiver_Warden_ReleasePrisoner 작업을 사용한다.

같은 원래 세력의 포로는 한 번에 한 명만 모드가 우선 석방 대상으로 지정한다. 이미 우호도 보상 석방이 진행 중인 폰이 있으면 해당 폰이 맵을 떠난 뒤 다시 평가한다.

### 2.2 선택적 Auto Seller 연동

AutoSellerIntegration은 Auto Seller 어셈블리가 로드된 경우에만 RWAutoSell.ASTrade.SetTradables를 Harmony Postfix로 패치한다. Auto Seller가 없으면 초기화를 조용히 건너뛰며, 이 모드의 필수 기능인 우호도 보상 석방에는 영향을 주지 않는다. 석방 처우인 포로와 우호도 석방 대상 포로는 판매 수량을 0으로 돌리고 통화 수량을 다시 계산한다.

AutoPrisonerManagerMapComponent는 250틱마다 다음을 검사한다.

1. Auto Seller의 ASMapComp가 있고 기존 규칙이 존재하는지 확인한다.
2. Auto Seller AI가 켜져 있으면 원본 AI 작업자에 거래를 맡긴다.
3. AI가 꺼져 있으면 거래 가능 방문 상인/상선과 협상자를 확인하고 RWAutoSell.ASTrade.CreateTrade를 리플렉션으로 호출한다.
4. 동일 거래자에 대한 재시도는 60,000틱 동안 제한한다.

ASTrade.CreateTrade는 Auto Seller의 현재 정착지 규칙 전체를 처리한다. 이 경로는 포로 판매 외의 기존 판매 규칙도 실행할 수 있으므로, 사용자의 Auto Seller 규칙을 임의로 수정하거나 좁히지 않는다.

### 2.3 RimWorld 1.7 GuestTracker API

RimWorld 1.7의 `Pawn_GuestTracker.interactionMode`는 private 필드이므로 직접 읽거나 쓸 수 없다.

- 현재 단일 처우는 읽기 전용 공개 속성 `ExclusiveInteractionMode`로 확인한다.
- 처우 변경은 공개 메서드 `SetExclusiveInteraction(PrisonerInteractionModeDef)`를 호출한다.
- Release 여부 비교는 `ExclusiveInteractionMode == PrisonerInteractionModeDefOf.Release` 또는 필요한 경우 `IsInteractionEnabled(...)`를 사용한다.
- private backing field에 대한 리플렉션이나 직접 접근으로 우회하지 않는다.

### 2.4 외부 API 방어

Auto Seller는 선택 연동이며 Auto Seller 어셈블리나 API가 없어도 모드 전체가 초기화된다. 직접 컴파일 참조하지 않고 런타임 리플렉션으로 메서드와 ASMapComp를 찾는다. API 이름 또는 시그니처가 바뀌면 판매 연동만 안전하게 건너뛰고 로그를 기록한다. Auto Seller Plus By Lilly는 이 모드에서 직접 참조하지 않는다.

## 3. 파일 구조

| 경로 | 역할 |
|---|---|
| Source/AutoPrisonerManager.cs | Mod 진입점, 설정 등록, Harmony 시작 |
| Source/AutoPrisonerManagerSettings.cs | 두 기능의 사용자 설정 |
| Source/AutoPrisonerManagerMapComponent.cs | 맵 주기 검사, 처우 변경, 자동 거래 시도 |
| Source/AutoPrisonerManagerLogic.cs | 우호도 예상 및 포로 자격 판정 |
| Source/AutoSellerIntegration.cs | Auto Seller 리플렉션 연동 및 판매 보호 패치 |
| Source/AutoPrisonerManager.csproj | net10.0 프로젝트 및 게임/Harmony 참조 |
| Build.bat | 템플릿 상대경로 빌드 진입점 |
| About/About.xml | 패키지 메타데이터, 의존성, 소스 링크 |
| Languages/ | 영어·한국어 설정 UI 번역 |
| CHANGELOG.txt | 버전별 변경 이력 |

## 4. 수정 시 주의사항

- 우호도 점수를 직접 지급하지 않는다. 처우만 Release로 바꾸고, 실제 보상은 기본 게임의 석방·맵 이탈 처리에 맡긴다.
- 한 세력당 한 명씩 처리하는 동작을 유지한다. 여러 포로를 동시에 Release로 바꾸면 우호도 최대치에서 과잉 석방할 수 있다.
- 우호도 검사 시 원래 세력과 HostFaction의 방향을 혼동하지 않는다. 기본 게임은 member.Faction에서 member.HostFaction으로 우호도를 변경한다.
- Auto Seller 거래를 실행하기 전에 Release 폰을 ASTrade.SetTradables 단계에서 제외한다. 거래가 완료된 뒤 ResolveTrade에서만 차단하면 결제 통화가 남을 수 있다.
- Auto Seller의 ASTrade.CreateTrade는 현재 규칙 전체를 실행한다. 임의로 호출 범위를 늘리거나 규칙 데이터의 의미를 변경하지 않는다.
- EnableAutoSeller가 false이면 SetTradables Postfix에서 모든 수감 폰 판매를 차단해 Auto Seller 자체 AI와 직접 거래 보조 모두를 제어한다. 일반 물품 거래는 그대로 둔다.
- Auto Seller의 리플렉션 대상 이름/시그니처를 바꾸기 전에 현재 Auto Seller 저장소 소스를 다시 확인한다.
- Auto Seller가 없거나 연동 초기화에 실패해도 우호도 석방 및 모드 옵션 창이 정상 작동하는지 유지한다.
- MapComponentTick은 플레이어 소유 정착지 맵에서만 처리한다.
- 소스에서 컴파일 가능해 보이는 것과 실제 RimWorld 1.7 빌드/런타임 검증은 구분한다.

## 5. 알려진 검증 한계

- 이 변경을 GitHub에 반영한 뒤 로컬 RimWorld 설치본의 게임 DLL이 연결되지 않은 환경에서는 실제 Release 빌드와 인게임 테스트를 완료했다고 기록하지 않는다.
- Auto Seller AI가 켜져 있으면 Auto Seller의 원본 WorkGiver/JobDriver 흐름에 판매 실행을 위임한다. 해당 AI 작업 조건(협상자, 거래자 접근, 설정된 규칙)이 충족되어야 한다.
- Auto Seller의 자동 거래 API는 공개 API가 아니므로 버전 업데이트 후 리플렉션 호환성을 확인해야 한다.

## 6. 작업 체크리스트

- [ ] RimWorldModBase README.MD 재확인
- [ ] About.xml, CHANGELOG.txt, 버전 동기화
- [ ] Release 설정 대상과 세력별 한 명 처리 검증
- [ ] 우호도 최대치·영구 적대·숨겨진·패배 세력 예외 검증
- [ ] 석방 대상 포로가 Auto Seller 거래에서 빠지는지 검증
- [ ] Auto Seller 미설치 상태에서 모드 초기화·설정 UI·우호도 석방 확인
- [ ] Auto Seller 설치 시 AI 켬/끔 양쪽에서 규칙 기반 거래 확인
- [ ] 영어·한국어 번역 파일 동기화
- [ ] 실제 빌드/게임 테스트 여부를 구분해 기록
