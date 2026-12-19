# Auto Prisoner Manager

RimWorld 1.7 전용 포로 자동 석방 및 Auto Seller 연동 모드입니다.

## 기능

### 우호도 보상 석방 우선

- 플레이어 정착지에 수감된 외부 세력 폰의 석방 우호도 보상을 계산합니다.
- 해당 세력과 플레이어 사이에 실제 우호도 증가가 가능한 경우, 포로 처우를 Release(석방)로 자동 변경합니다.
- 게임 기본 간수 작업을 이용하므로 처우 변경 직후 폰을 순간이동시키거나 강제로 맵에서 제거하지 않습니다.
- RimWorld 1.7의 공개 GuestTracker API를 사용합니다. 현재 처우는 `ExclusiveInteractionMode`로 확인하고, 석방 처우 변경은 `SetExclusiveInteraction(PrisonerInteractionModeDefOf.Release)`로 요청합니다.
- 한 세력당 우호도 보상을 받을 포로 한 명만 우선 석방 대상으로 지정합니다. 해당 포로가 실제로 떠나 우호도가 반영된 뒤 다음 포로를 평가해, 우호도 100을 초과하는 불필요한 석방을 줄입니다.
- 기본 게임의 석방 보상 조건을 반영합니다. 건강하게 출혈이 없고 정신 상태가 아닐 때의 기본 보상, 세력 지도자 보너스, 플레이어가 치료한 횟수에 따른 보상을 계산합니다.
- 숨겨진 세력, 영구 적대 세력, 패배한 세력, 우호도 최대치, 해당 세력 정착지 공격 중 등 기본 게임에서 우호도 증가가 거부되는 조건은 제외합니다.

### 우호도를 얻을 수 없는 포로 자동 판매

- 석방 우호도 보상을 얻을 수 없는 포로는 수감 처우를 유지합니다.
- Auto Seller의 기존 거래 규칙과 포로 필터를 사용해 판매할 수 있는 거래자가 나타났을 때 자동 판매를 시도합니다.
- Auto Seller AI가 켜져 있으면 Auto Seller의 원래 작업자 시스템이 거래를 처리합니다.
- Auto Seller AI가 꺼져 있으면 이 모드가 Auto Seller의 내부 거래 진입점을 안전하게 검색해 자동 거래를 시도합니다.
- Auto Seller의 판매 규칙에 포로가 포함되어 있지 않거나 거래자가 해당 폰을 거래할 수 없다면 판매되지 않습니다. 이 모드는 Auto Seller의 판매 규칙을 새로 만들거나 임의로 변경하지 않습니다.
- 석방 대상으로 지정된 폰은 Auto Seller 거래 목록에서 제외해 석방과 판매가 경합하지 않도록 합니다.

## 요구 모드

- RimWorld 1.7
- Harmony (Workshop ID: 2009463077)
- Auto Seller (Package ID: Supes.AutoSeller.Core, Workshop ID: 1440321094)
- Auto Seller Plus By Lilly (Package ID: lilly.autosellerplus)

Auto Seller Plus By Lilly를 통해 Auto Seller가 함께 설치되므로, 세 모드가 활성화되어 있어야 합니다. 로드 순서는 Harmony, Auto Seller, Auto Seller Plus, Auto Prisoner Manager 순서입니다.

## 설정

모드 옵션에서 다음 기능을 각각 켜거나 끌 수 있습니다.

- 우호도 보상 가능 포로 자동 석방
- Auto Seller AI가 꺼져 있을 때 우호도 보상 불가 포로의 직접 거래 보조

판매 여부와 판매 수량은 Auto Seller에 설정된 정착지 규칙을 따릅니다. Auto Seller 규칙에서 포로 필터를 사용하고 실제 판매 수량을 설정해야 합니다. 모드 옵션에서 자동 판매를 끄면 Auto Seller의 자체 AI와 이 모드의 직접 거래 보조 모두에서 포로 판매를 차단합니다. 다른 일반 물품의 Auto Seller 거래에는 영향을 주지 않습니다.

## 동작 주기와 주의사항

- 포로 처우 및 판매 가능 거래자는 정착지 맵에서 250틱 간격으로 확인합니다.
- 거래 시도 기록은 세이브에 저장되며, 같은 거래자에게 반복 거래를 시도하지 않도록 60,000틱 동안 대기합니다.
- Auto Seller 내부 메서드를 찾지 못하거나 해당 모드의 API가 변경되면 판매 연동을 중단하고 로그에 경고합니다. 게임 로딩이나 세이브를 중단시키지 않습니다. 석방 우호도 판정에 필요한 정착지 공격 여부를 확인하지 못하는 경우에는 잘못된 석방을 피하기 위해 해당 후보를 제외합니다.
- Auto Seller의 기존 규칙 전체를 실행하므로, 거래 시점에 해당 정착지 규칙이 지정한 다른 물품도 함께 거래될 수 있습니다. 이 모드가 임의로 물품 규칙을 바꾸지는 않습니다.
- 우호도는 기본 게임과 마찬가지로 포로가 실제로 안전하게 맵을 떠날 때 반영됩니다. 처우 변경 순간에 우호도가 바로 오르지는 않습니다.

## 빌드

저장소 루트에서 Build.bat을 실행합니다. 프로젝트는 .NET 10 / net10.0을 사용합니다.

빌드 출력: Assemblies/AutoPrisonerManager.dll

## 소스

https://github.com/RimWorldLilly/Auto-Prisoner-Manager
