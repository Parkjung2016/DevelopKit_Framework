# DevelopKit-Framework

## 에디터 도구

- Gameplay Cheats의 Tags 탭에서 `Owned`는 캐릭터가 보유한 태그, `Catalog`는 등록된 모든 태그를 표시합니다. `Direct`는 직접 추가한 수량, `Total`은 자식 태그에서 합산된 수량까지 포함합니다. `Add 1`과 `Remove 1`은 선택한 태그의 직접 카운트만 조절합니다.

- Gameplay Cheats의 Ability 탭에서 런타임 등록 목록과 활성 상태를 확인할 수 있습니다. Ability 에셋을 선택해 등록하거나, 목록의 Ability를 선택해 실행·종료·제거합니다. 실행 조건과 비용은 기존 AbilitySystem 규칙을 따릅니다.

- Play Mode에서 `PJDev > Debug > Gameplay Cheats`를 엽니다. `Targets` 목록에서 오브젝트를 클릭하면 해당 오브젝트와 자식에 있는 시스템을 자동으로 찾습니다. Inventory 탭에서 아이템을 추가하고 Equipment 탭에서 장착·해제할 수 있습니다. Stats 탭에서는 현재값을 확인하고 Base Value와 치트 전용 Modifier(고정값·퍼센트)를 따로 수정합니다. `Clear Modifier`는 장비나 Ability가 적용한 Modifier에 영향을 주지 않습니다.

- Unity 6.3 이상에서는 Play 버튼 옆 메인 툴바의 빈 곳을 우클릭하고 `PJDev > Tools`를 켜면 `PJDev Tools` 드롭다운에서 도구를 바로 열 수 있습니다.
- `PJDev Tools > Customize Toolbar...` 또는 `Ctrl+Shift+K`로 도구 목록을 열고, 각 행의 `Pinned` 체크박스로 바로가기를 고정하거나 해제할 수 있습니다.
- 고정한 도구는 목록 맨 위에 표시됩니다. 행 왼쪽의 핸들을 드래그하면 메인 툴바의 바로가기 순서가 바뀝니다. `Pinned Only`로 고정된 도구만 볼 수도 있습니다.

- `PJDev > Tools` 또는 `Ctrl+Shift+K` (macOS는 `Cmd+Shift+K`)로 공통 도구 창을 엽니다.
- 이름이나 분류로 검색하고, 방향키로 항목을 골라 `Enter`를 누르면 열립니다. 항목을 더블클릭해도 됩니다.
- Project 창에서 Inventory 데이터나 UI 설정 에셋을 더블클릭하면 해당 편집기가 열립니다.
- State Machine 에셋, Animation Library 또는 State Machine Player가 붙은 오브젝트를 선택한 상태에서 `State Machine`을 열면 선택한 그래프로 이동합니다.
- Animation Editor의 `Panels` 메뉴에서 Asset Browser, Inspector, Log Viewer를 열고 닫을 수 있습니다. 창이 좁으면 Browser와 Inspector 중 하나만 표시됩니다. `Frame` 버튼으로 프리뷰 모델을 화면에 맞출 수 있습니다.
- State Machine에서 Transition을 하나 선택하고 상단의 `Rule`을 누르면 조건 그래프가 열립니다.
- Montage Runtime Monitor는 오브젝트와 Montage 이름으로 검색할 수 있습니다. `Open Montage`로 Animation Editor를 열거나 행을 더블클릭해 Hierarchy에서 플레이어를 선택합니다.
- Save Browser의 `Open Folder`는 저장 폴더를 열고, 슬롯의 `Reveal`과 `Copy Path`는 선택한 파일에 적용됩니다. 두 창 모두 `F5`로 새로고침하고 `Ctrl+F` (macOS는 `Cmd+F`)로 검색할 수 있습니다.
- Gameplay Tag Manager는 `Ctrl+F`로 검색하고 `F5`로 새로고침합니다. 폴더 열기와 스크립트 생성은 `Actions`에 있습니다.
- CDebug Tags는 `Ctrl+S`로 태그를 저장합니다. Time Scale Layers는 `F5`로 새로고침하며, 레이어가 바뀔 때만 목록을 다시 그립니다.
