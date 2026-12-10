# Unity UI Stack

UE5 CommonUI 방식의 레이어 UI 스택입니다. 화면을 이름 있는 레이어(Game · GameMenu · Menu · Modal)에 Push하면, 어떤 화면이 보이고 입력을 받는지, 뒤로가기가 어디로 가는지, 게임 입력을 막고 게임을 멈춰야 하는지를 스택이 정합니다.

## 한눈에 보기
화면은 레이어에 쌓입니다. **맨 위 화면 하나만** 입력과 뒤로가기를 받습니다.

```
 Modal     │
 Menu      │ 일시정지 메뉴   ◀ 입력·뒤로가기를 받음, 게임 멈춤
 GameMenu  │ 인벤토리          보이기만 함
 Game      │ HUD               보이기만 함
```

```mermaid
flowchart LR
    Code["게임 코드"] -- "Push(레이어, 프리팹)" --> Router["UIRouter<br/>프리팹 생성·풀링"]
    Back["UIBackInput<br/>Esc · B 버튼"] -- "뒤로가기" --> Router
    Router --> Layout["UILayout<br/>쌓기 규칙 (순수 C#)"]
    Layout -- "켜기·끄기·포커스" --> Views["화면들"]
    Layout -- "커서·일시정지" --> Bridge["UIGameBridge<br/>커서, timeScale"]
    Layout -- "입력 모드" --> Maps["UIInputModeActionMaps<br/>플레이어 입력 켜고 끄기"]
```

- **UIRouter**: 화면을 만들고, 닫히면 풀에 넣어 다시 씁니다.
- **UILayout**: 무엇을 보여 주고 누가 입력을 받을지 정합니다. 엔진 없이 테스트합니다.
- **화면**: 열려 있는 동안 원하는 것(커서 보이기, 게임 멈추기)만 적습니다.
- **UIGameBridge · UIInputModeActionMaps**: 스택이 정한 값을 게임에 반영합니다.

## 왜 필요한가
화면마다 Esc를 따로 들으면 이런 코드가 생깁니다.

```csharp
// 일시정지 메뉴: 옷 꾸미기 창이 이번 프레임에 Esc를 먹었는지 확인해야 한다
if (dressScreen.IsOpen || dressOpenLastFrame) return;
// 캐릭터 이동: 열려 있는 UI를 하나하나 확인한다
bool blocked = dressScreen.IsOpen || GamePause.IsPaused || shop.IsOpen || ...;
```

화면이 하나 늘 때마다 다른 화면의 코드를 고쳐야 합니다. 이 패키지에서는 각 화면이 원하는 입력 설정만 선언하고, 나머지는 스택이 계산합니다.

## CommonUI와의 대응
| CommonUI / Lyra | 이 패키지 |
|---|---|
| `UCommonActivatableWidget` | `ActivatableView`(uGUI) · `ToolkitActivatableView`(UI Toolkit). 공통은 `ActivatableViewBase`, 코어는 `IActivatableView` |
| `UCommonActivatableWidgetStack` | `UILayer` |
| `UPrimaryGameLayout` + `UI.Layer.*` 태그 | `UIRouter` + `UILayerDefinition` 에셋 |
| `PushWidgetToLayerStack(Tag, Class)` | `router.Push(layer, prefab)` (풀링) |
| `GetDesiredInputConfig()` (Game / Menu / All, 마우스) | `UIInputConfig` (입력 모드, 커서) |
| `bIsBackHandler`, `NativeOnHandleBackAction` | `IsBackHandler`, `HandleBack()` |
| `GetDesiredFocusTarget()`, 포커스 복원 | `firstSelected` / `firstFocused`, `restoreSelection` |
| `CommonInputSubsystem`(입력 장치 아이콘) | 없음 |

CommonUI에 없는 것 세 가지를 더했습니다.
- **일시정지**: 화면이 "열려 있는 동안 게임을 멈춤"을 선언합니다. 입력 모드는 맨 위 화면 하나가 정하지만, 일시정지는 열린 화면 중 하나라도 원하면 멈춥니다. 그래야 일시정지 메뉴 위에 설정 화면을 열어도 게임이 다시 움직이지 않습니다.
- **레이어 옵션 두 개**: 아래 [레이어](#레이어) 참고.
- **uGUI와 UI Toolkit을 함께 지원**: 레이어 규칙은 UI 기술과 무관한 코어에 있습니다. 화면 컴포넌트만 기술별로 둡니다. 아래 [UI 기술](#ui-기술-ugui와-ui-toolkit) 참고.

## 레이어
기본 레이어는 Lyra와 같은 네 개입니다(`Runtime/Layers`). 아래에서 위 순서입니다.

| 레이어 | 용도 | 예 |
|---|---|---|
| **Game** | HUD | 체력바, 재화 바, 미니맵 |
| **GameMenu** | 게임을 보면서 쓰는 메뉴 | 인벤토리, 옷 꾸미기 |
| **Menu** | 게임을 덮는 메뉴 | 일시정지 메뉴, 설정 |
| **Modal** | 확인 창, 알림 | "나갈까요?", 네트워크 오류 |

`Create > UI Stack > Layer`로 레이어를 더 만들고 `UIRouter`의 목록에 순서대로 넣습니다. 목록을 비워 두면 기본 네 개를 씁니다. 레이어 옵션은 두 가지이고 둘 다 기본으로 꺼져 있습니다(CommonUI와 같음).

| 옵션 | 켜면 | 쓰는 곳 |
|---|---|---|
| `keepLowerVisible` | 레이어 안에서 맨 위가 아닌 화면도 보입니다(입력은 맨 위만 받음) | 인벤토리 위에 아이템 상세를 띄울 때 |
| `hidesLowerLayers` | 이 레이어에 화면이 있으면 아래 레이어를 전부 숨깁니다 | 메뉴가 열리면 HUD를 숨길 때 |

## 규칙
1. **레이어마다 독립된 스택입니다.** 레이어 안에서는 맨 위 화면만 **활성**이고 보입니다.
2. **입력 포커스는 하나입니다.** 비어 있지 않은 가장 위 레이어의 맨 위 화면이 갖습니다. 포커스가 없는 화면은 보이기만 하고 누를 수 없습니다.
3. **뒤로가기 한 번은 포커스를 가진 화면 하나에만 갑니다.** 화면이 처리하지 않으면(`IsBackHandler` 꺼짐, 예: HUD) 아래로 넘기지 않고 `UIRouter.UnhandledBack`이 옵니다. 보통 여기서 일시정지 메뉴를 엽니다.
4. **입력 설정은 포커스를 가진 화면의 것**입니다. 열린 화면이 없으면 라우터의 기본값을 씁니다.
5. **일시정지는 열린 화면 전부의 OR**입니다. 가려진 화면도 포함합니다.
6. **이벤트는 값이 실제로 바뀔 때만 옵니다**(`InputConfigChanged`, `PauseChanged`).
7. **콜백 순서**:
   - 닫힘: 포커스 해제 → 비활성 → 숨김 → `OnClosed`
   - 끄기(위에서부터): 포커스 해제 → 비활성 → 숨김
   - 켜기(아래에서부터): 열림 → 표시 → 활성 → 포커스
   - 마지막으로 입력 설정, 일시정지
8. **재진입이 안전합니다.** 콜백 안에서 다른 화면을 열고 닫아도 됩니다. 다음 콜백은 바뀐 상태를 기준으로 계산합니다.
9. **콜백에서 예외가 나도 스택은 망가지지 않습니다.** 다음 호출 때 이어서 맞춥니다. 콜백이 끝없이 서로를 열고 닫으면 멈추지 않고 예외를 냅니다.
   - `InputConfigChanged`·`PauseChanged` 구독자 하나가 예외를 내도 나머지 구독자는 모두 받습니다. 예외는 다 부른 뒤에 던집니다(여럿이면 `AggregateException`).
   - 닫힘 훅이 예외를 내도 `Push`로 만든 화면은 풀로 돌아갑니다. 닫힘 훅 안에서 같은 화면을 다시 열면 풀에 넣지 않습니다.
   - 열린 채로 파괴된 화면(씬 언로드 등)은 스택에서만 빠집니다. 훅은 불리지 않고 풀에도 들어가지 않습니다.

규칙은 `Tests/EditMode/UILayoutTests.cs`(엔진 없이 27개)로 확인합니다. Unity 쪽 동작은 PlayMode 20개로 확인합니다.
- `UIRouterTests.cs`(uGUI 15개): 풀링과 풀 통계, 재진입·예외·파괴 시 풀 처리, 레이어 순서, 일시정지 반영(다른 시스템과 timeScale 공유), 포커스 복원
- `ToolkitViewTests.cs`(UI Toolkit 5개): 표시와 비활성, `sortingOrder`, 풀링 후 트리 재생성, 포커스 복원

## 사용법

### 1. 씬 구성
```
Canvas
└─ UI (오브젝트 하나에 아래 컴포넌트를 함께 붙인다)
   ├ UIRouter               ← 시작할 때 레이어마다 자식(Layer Game, Layer GameMenu …)을 만든다
   ├ UIBackInput            ← 뒤로가기 액션 하나(기본: Esc, 게임패드 B. 액션 에셋 참조도 가능) (Input System)
   ├ UIGameBridge           ← 게임 쪽 연결 옵션
   └ UIInputModeActionMaps  ← Menu 모드일 때 Player 액션 맵 끄기 (Input System)
```
- `UIBackInput`은 **반드시 `UIRouter`와 같은 오브젝트**에 붙입니다(`RequireComponent`).
- `UIBackInput`에 액션 에셋을 참조시킨다면 그 액션을 **`Player` 같은 게임플레이 맵에 넣지 않습니다.** Menu 모드에서 `UIInputModeActionMaps`가 그 맵을 끄면 뒤로가기도 함께 꺼져 메뉴를 닫을 수 없습니다. `UI` 맵에 둡니다.
- `UIGameBridge`와 `UIInputModeActionMaps`는 다른 오브젝트에 둬도 됩니다. 라우터를 비워 두면 부모, 그다음 씬에서 찾습니다.

`UIRouter` 인스펙터 옵션:

| 항목 | 기본값 | 뜻 |
|---|---|---|
| Layers | 비어 있음 → Game·GameMenu·Menu·Modal | 아래부터 위 순서의 레이어 에셋 |
| Default Input Config | Game / Visible | 열린 화면이 없을 때의 입력 설정 |
| Pool Closed Views | 켬 | `Push`로 연 화면을 닫을 때 파괴하지 않고 다음 `Push`에 재사용 |
| Sorting Order Base | 0 | UI Toolkit 화면의 `sortingOrder` 시작값 |

### 2. 화면 만들기
프리팹이나 씬 오브젝트에 화면 컴포넌트를 붙이고(아래 [UI 기술](#ui-기술-ugui와-ui-toolkit) 참고) 인스펙터에서 설정합니다.

| 항목 | 뜻 |
|---|---|
| Default Layer | `Open()`으로 열 때 쓸 레이어 |
| Input Config | 이 화면이 포커스를 가졌을 때의 입력 모드(Game · Menu · All)와 커서(Visible · Hidden · Locked) |
| Pauses Game | 열려 있는 동안 게임을 멈춤 |
| Is Back Handler | 뒤로가기에 닫힘. HUD는 끔 |
| First Selected(uGUI) / First Focused(UI Toolkit, 요소 이름) | 게임패드 첫 포커스 대상 |
| Restore Selection | 다시 포커스를 얻을 때 직전에 선택했던 요소로 복원 |

코드로 만드는 화면은 상속해서 정할 수도 있습니다.
```csharp
public sealed class PauseMenu : ToolkitActivatableView
{
    protected override string DefaultLayerName => "Menu";          // 인스펙터 레이어가 비었을 때
    protected override string FirstFocusedName => "resume-button"; // UI Toolkit 첫 포커스
    protected override string RootElementName => "screen";         // 문서 일부만 화면일 때(닫혀도 보일 버튼이 같은 문서에 있으면)
    void Awake() { SetInputConfig(UIInputConfig.Menu); SetPausesGame(true); }
}
```

### 3. 열고 닫기
```csharp
var shop = router.Push(router.FindLayer("Menu"), shopPrefab);  // 프리팹 → 인스턴스(닫으면 풀로)
pauseMenu.Open();                                               // 씬에 둔 화면 → 기본 레이어
shop.Close();
router.Back();                                                  // UI 버튼으로 뒤로가기
router.UnhandledBack += () => pauseMenu.Open();                 // 처리 안 된 뒤로가기
```

### 4. 게임 쪽 연결 옵션 (`UIGameBridge`)
| 옵션 | 기본 | 동작 |
|---|---|---|
| Pause Time Scale | 켬 | 멈출 때 `Time.timeScale = 0`, 풀 때 원래 값으로 |
| Pause Audio Listener | 끔 | 멈출 때 `AudioListener.pause` (Unity 오디오만) |
| Apply Cursor | 켬 | 입력 설정의 커서 모드를 `Cursor.visible`, `lockState`에 적용 |
| Pause Changed / Input Mode Changed | | 위 옵션으로 부족할 때 연결할 UnityEvent |

`timeScale`과 `AudioListener.pause`는 다른 시스템도 쓰는 전역 값이라 **브리지는 자기가 바꾼 것만 되돌립니다.** 멈출 때 이미 멈춰 있었으면 손대지 않고, 멈춘 동안 다른 시스템이 값을 바꿨으면 풀 때 덮어쓰지 않습니다. 브리지가 꺼지거나 라우터가 먼저 사라져도 자기가 건 정지는 풉니다.

게임이 시간이나 소리를 직접 관리한다면(히트스톱으로 `timeScale`을 쓰는 경우, Wwise 등) 해당 옵션을 끄고 이벤트에 연결합니다.

`UIInputModeActionMaps`는 입력 모드가 Menu일 때 지정한 액션 맵(기본 `Player`)을 끄고, Game이나 All이면 다시 켭니다. `PlayerInput`을 지정하면 그 인스턴스의 액션을, 없으면 지정한 `InputActionAsset`을 씁니다. 컴포넌트를 끄면 액션 맵을 다시 켜 둡니다. 그래서 캐릭터 이동이나 카메라 스크립트는 UI 상태를 확인하지 않아도 됩니다. 액션 맵을 쓰지 않는 게임은 `router.GameplayInputAllowed`를 확인합니다.

### 5. 뒤로가기를 직접 처리하는 화면
```csharp
public class DressScreen : ToolkitActivatableView   // uGUI면 ActivatableView
{
    protected override bool HandleBack()
    {
        if (confirmOverlay.activeSelf)
        {
            confirmOverlay.SetActive(false);   // 안쪽 창만 닫고
            return true;                       // 처리함(화면은 남김)
        }
        return base.HandleBack();              // 닫기
    }
}
```

### 6. UI 기술: uGUI와 UI Toolkit
같은 라우터와 같은 레이어에 섞어 쓸 수 있습니다. 공통 동작(입력 설정, 일시정지, 뒤로가기, 열기와 닫기, 이벤트)은 `ActivatableViewBase`에 있고, 아래 항목만 기술별로 다릅니다.

| | `ActivatableView` (uGUI) | `ToolkitActivatableView` (UI Toolkit) |
|---|---|---|
| 필요한 컴포넌트 | `CanvasGroup` | `UIDocument` |
| 보임 / 숨김 | `alpha`, `blocksRaycasts` | 루트 요소 `style.display` |
| 포커스 없음(누를 수 없음) | `interactable = false` | 루트 요소 `SetEnabled(false)` (USS `:disabled` 적용) |
| 그리기 순서 | 레이어 루트 안의 형제 순서 | `UIDocument.sortingOrder` = 기준 + 레이어 순서 × 100 + 레이어 안 위치 |
| 게임패드 포커스 | `EventSystem.SetSelectedGameObject` | `Focusable.Focus()` |
| 루트 위치 | 라우터를 Canvas 아래에 둔다 | Canvas가 없어도 된다(레이어 루트가 일반 Transform) |

UI Toolkit을 쓸 때 주의할 점:
- **레이어에 넣는 UIDocument들은 같은 `PanelSettings`를 써야 합니다.** `PanelSettings`가 다르면 문서끼리가 아니라 패널끼리의 순서를 따릅니다. 테마가 달라 패널을 나눠야 하면 패널 `sortingOrder`를 레이어 순서에 맞춥니다. 위 레이어 화면이 아래 레이어 화면보다 뒤에 그려지게 되면 라우터가 한 번 경고합니다.
- **라우터 오브젝트와 그 부모에는 `UIDocument`를 두지 않습니다.** 화면이 레이어 루트 아래로 옮겨질 때 그 문서의 자식 문서가 되어 버립니다.
- UIDocument는 켜질 때마다 요소 트리를 새로 만듭니다. 풀에서 꺼내 다시 켜도 상태를 다시 반영합니다. 요소를 찾아 두는 코드는 `OnEnable`에서 다시 찾아야 합니다.

다른 UI 프레임워크는 `IActivatableView`를 직접 구현해서 `router.Open(view, layer)`로 엽니다.

### 7. 디버그 정보 읽기
라우터와 레이어 상태는 모두 읽기 전용으로 열려 있습니다. 디버그 화면에서 스택을 그릴 때 씁니다.
- `router.Layout.Layers[i].Views`(아래부터 위), `Layout.Focused`, `InputConfig`, `PausesGame`
- 화면별 `IsOpen`, `IsVisible`, `IsActive`, `HasInputFocus`
- 풀과 뒤로가기 통계: `TotalInstantiateCount`, `TotalPoolReuseCount`, `PooledCount`, `UnhandledBackCount`

### 8. 엔진 없이 쓰기
`UILayout`, `UILayer`, `IActivatableView`, `UIInputConfig`는 엔진 참조가 없는 어셈블리(`UIStack`)에 있습니다. UI Toolkit이나 다른 UI 프레임워크에서도 `IActivatableView`를 구현해서 그대로 씁니다.

## 패키지 구성
| 어셈블리 | 내용 | 의존 |
|---|---|---|
| `UIStack` | `UILayout`, `UILayer`, `IActivatableView`, `UIInputConfig`. 엔진 참조 없음 | 없음 |
| `UIStack.Unity` | `UIRouter`, `ActivatableViewBase`, `ActivatableView`(uGUI), `ToolkitActivatableView`(UI Toolkit), `UILayerDefinition`, `UIGameBridge` | `UIStack`, `UnityEngine.UI` |
| `UIStack.InputSystem` | `UIBackInput`, `UIInputModeActionMaps` | `UIStack`, `UIStack.Unity`, `Unity.InputSystem`. `com.unity.inputsystem`이 있을 때만 컴파일 |

## 하지 않는 것
- **입력 장치별 버튼 아이콘**(CommonUI의 `CommonInputSubsystem`): 별도 문제라 넣지 않았습니다.
- **화면 전환 애니메이션**: `VisibilityChanged`나 `OnVisibilityChanged`에서 직접 합니다.
- **비동기 로드**: `Push`는 로드된 프리팹을 받습니다. Addressables로 먼저 로드한 뒤 넘깁니다.

## 요구 사항
- Unity 6 (6000.0) 이상
- uGUI (`com.unity.ugui`)
- `UIStack.InputSystem`만: Input System (`com.unity.inputsystem` 1.0.0 이상)

## 설치
`Packages/manifest.json`의 `dependencies`에 추가합니다.
```json
"com.kmj5515.uistack": "https://github.com/kmj5515/unity-ui-stack.git?path=com.kmj5515.uistack#v1.0.0"
```

변경 이력은 [CHANGELOG](CHANGELOG.md)에 있습니다.
