# Changelog

## [1.0.0] - 2026-12-09
### Added
- `UILayout` / `UILayer`: CommonUI 방식의 레이어 스택. 엔진 참조 없는 순수 C#.
  - 레이어마다 독립된 스택. 레이어 안에서는 맨 위만 활성이고 보인다.
  - 입력 포커스는 비어 있지 않은 가장 위 레이어의 맨 위 화면 하나. 뒤로가기도 그 화면에만 간다.
  - 레이어 옵션: `keepLowerVisible`(아래 화면도 보임), `hidesLowerLayers`(아래 레이어 숨김). 기본은 둘 다 꺼짐.
  - 입력 설정(`UIInputConfig`: 입력 모드 Game/Menu/All, 커서)은 포커스를 가진 화면의 것. 일시정지는 열린 화면 전부의 OR.
  - 콜백 안에서 스택을 바꿔도 안전하다(차이를 콜백 하나씩 메우고 매번 다시 계산). 예외가 나도 다음 호출에서 이어서 맞춘다.
- `UIRouter`: 레이어 루트 생성, 프리팹 Push와 풀링, 씬 배치 화면 Open, 처리 안 된 뒤로가기 이벤트. 기본 레이어 에셋 네 개(Game, GameMenu, Menu, Modal).
- `ActivatableViewBase`: 화면 공통(입력 설정, 일시정지, 뒤로가기, 열기와 닫기, 이벤트, 포커스 복원 흐름).
  - `ActivatableView`(uGUI): `CanvasGroup`으로 표시와 입력, `EventSystem`으로 게임패드 포커스.
  - `ToolkitActivatableView`(UI Toolkit): `display`와 `SetEnabled`, `UIDocument.sortingOrder`로 레이어 순서, `Focusable.Focus()`. 풀에서 다시 켜져 트리가 새로 만들어져도 상태를 다시 반영한다.
- `UIRouter` 진단용 카운터: `TotalInstantiateCount`, `TotalPoolReuseCount`, `PooledCount`, `UnhandledBackCount`.
- `UIGameBridge`: 게임 쪽 연결 옵션(`timeScale`, `AudioListener.pause`, 커서)과 UnityEvent.
- `UIBackInput`(기본 액션 Esc·게임패드 B, 또는 액션 에셋 참조), `UIInputModeActionMaps`: Input System 연결. Input System이 있을 때만 컴파일된다.
- 코드로 정하는 확장점: `DefaultLayerName`, `RootElementName`, `FirstFocusedName`.
- 견고성:
  - `InputConfigChanged`·`PauseChanged` 구독자를 하나씩 부른다. 한 구독자의 예외가 나머지의 통지를 막지 않는다. 라우터의 같은 이벤트는 레이아웃에 구독을 그대로 넘긴다.
  - 닫힘 훅이 예외를 내도 풀 반납을 한다. 닫힘 훅 안에서 다시 연 화면은 풀에 넣지 않는다.
  - 열린 채로 파괴되는 화면은 훅 없이 스택에서만 뺀다(`OnDestroy` 중에는 Unity가 자신을 null로 보지 않음).
  - `UIGameBridge`는 자기가 바꾼 `timeScale`·`AudioListener.pause`만 되돌린다. 꺼지거나 라우터가 먼저 사라져도 자기 정지는 푼다.
  - UI Toolkit 화면끼리 PanelSettings가 달라 레이어 순서와 겹침 순서가 뒤집히면 경고한다.
- 테스트: EditMode 27개(레이어 규칙), PlayMode 20개(uGUI 15개, UI Toolkit 5개).
