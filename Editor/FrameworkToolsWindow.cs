using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.ShortcutManagement;
#if UNITY_6000_3_OR_NEWER
using UnityEditor.Toolbars;
#endif
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal sealed class FrameworkToolsWindow : EditorWindow
    {
        private static readonly (string Name, string Category, string Menu)[] Tools =
        {
            ("Animation Editor", "Animation", "PJDev/Animation/Animation Editor"),
            ("State Machine", "Animation", "PJDev/Animation/State Machine"),
            ("T-Pose Editor", "Animation", "PJDev/Animation/T-Pose Editor"),
            ("Inventory Data", "Data", "PJDev/Inventory/Data Editor"),
            ("Stat Database", "Data", "PJDev/Stat System/Database"),
            ("Tag Manager", "Data", "PJDev/Gameplay Tags/Tag Manager"),
            ("UI Settings", "Data", "PJDev/UI/Settings"),
            ("Save Browser", "Data", "PJDev/Save System/Slot Browser"),
            ("Montage Monitor", "Runtime", "PJDev/Animation/Montage Runtime Monitor"),
            ("Notification Dot Monitor", "Runtime", "PJDev/Notification Dots/Runtime Monitor"),
            ("Pool Monitor", "Runtime", "PJDev/Pool System/Monitor"),
            ("Time Scale Layers", "Runtime", "PJDev/Time Scale/Layer Viewer"),
            ("Gameplay Cheats", "Runtime", "PJDev/Debug/Gameplay Cheats"),
            ("CDebug Tag Filter", "Utilities", "PJDev/CDebug Tag Filter"),
            ("Generate Inventory Enums", "Utilities", "PJDev/Inventory/Generate Enums"),
            ("Generate Tag Scripts", "Utilities", "PJDev/Gameplay Tags/Generate Tag Scripts"),
        };

        private readonly List<int> matches = new();
        private ToolbarSearchField search;
        private ListView results;
        private Label empty;
        private Button openButton;
#if UNITY_6000_3_OR_NEWER
        private Button pinAllButton;
        private Button unpinAllButton;
        private Button resetOrderButton;
        private Toggle pinnedOnly;
        private int visiblePinnedCount;
#endif

#if UNITY_6000_3_OR_NEWER
        private const string ToolbarPath = "PJDev/Tools";
        // EditorPrefs는 전역이므로 프로젝트 경로로 저장 키를 나눕니다.
        private static readonly string ToolbarPrefsPrefix =
            $"PJDev.Tools.Toolbar.Project.{Hash128.Compute(Application.dataPath)}.";
        private static readonly string PinnedToolKeyPrefix = ToolbarPrefsPrefix + "Pin.";
        private static readonly string PinnedOrderKey = ToolbarPrefsPrefix + "Order";

        [MainToolbarElement(ToolbarPath, defaultDockPosition = MainToolbarDockPosition.Middle,
            defaultDockIndex = 110)]
        public static IEnumerable<MainToolbarElement> CreateToolbarElements()
        {
            yield return new MainToolbarDropdown(new MainToolbarContent("PJDev Tools", "Open a PJDev editor tool"),
                ShowToolbarMenu);

            foreach (int index in GetPinnedOrder())
            {
                var tool = Tools[index];
                yield return new MainToolbarButton(new MainToolbarContent(tool.Name, $"Open {tool.Name}"),
                    () => ExecuteTool(tool.Name, tool.Menu));
            }
        }

        private static void ShowToolbarMenu(Rect rect)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Customize Toolbar..."), false, Open);
            menu.AddSeparator(string.Empty);
            foreach (var tool in Tools)
            {
                menu.AddItem(new GUIContent($"{tool.Category}/{tool.Name}"), false,
                    () => ExecuteTool(tool.Name, tool.Menu));
            }

            menu.DropDown(rect);
        }

        private static bool IsPinned(string menuPath) => EditorPrefs.GetBool(PinnedToolKeyPrefix + menuPath);

        private static List<int> GetPinnedOrder()
        {
            var order = new List<int>(Tools.Length);
            foreach (string path in EditorPrefs.GetString(PinnedOrderKey).Split('\n'))
            {
                int index = Array.FindIndex(Tools, tool => tool.Menu == path);
                if (index >= 0 && IsPinned(path) && !order.Contains(index))
                    order.Add(index);
            }

            for (int i = 0; i < Tools.Length; i++)
            {
                if (IsPinned(Tools[i].Menu) && !order.Contains(i))
                    order.Add(i);
            }

            return order;
        }

        private static void SavePinnedOrder(List<int> order)
        {
            EditorPrefs.SetString(PinnedOrderKey, string.Join("\n", order.ConvertAll(index => Tools[index].Menu)));
        }

        private void OnPinnedItemMoved(int fromIndex, int toIndex)
        {
            if (fromIndex < 0 || toIndex < 0 || toIndex >= matches.Count || fromIndex >= visiblePinnedCount)
                return;

            // 고정하지 않은 구역에 놓으면 고정 구역의 맨 끝으로 이동합니다.
            int lastPinned = visiblePinnedCount - 1;
            if (toIndex > lastPinned)
            {
                int moved = matches[toIndex];
                matches.RemoveAt(toIndex);
                matches.Insert(lastPinned, moved);
                results.schedule.Execute(() => results.RefreshItems());
            }

            // 검색 중에는 화면에 보이는 항목끼리만 순서를 바꿉니다.
            List<int> order = GetPinnedOrder();
            int next = 0;
            for (int i = 0; i < order.Count; i++)
            {
                int index = matches.IndexOf(order[i]);
                if (index >= 0 && index < visiblePinnedCount)
                    order[i] = matches[next++];
            }

            SavePinnedOrder(order);
            MainToolbar.Refresh(ToolbarPath);
            UpdatePinButtons();
        }

        private void SetPinned(string menuPath, bool pinned)
        {
            EditorPrefs.SetBool(PinnedToolKeyPrefix + menuPath, pinned);
            SavePinnedOrder(GetPinnedOrder());
            MainToolbar.Refresh(ToolbarPath);
            Filter(search.value);
            UpdatePinButtons();
        }

        private void SetAllPinned(bool pinned)
        {
            foreach (var tool in Tools)
            {
                if (IsPinned(tool.Menu) != pinned)
                    EditorPrefs.SetBool(PinnedToolKeyPrefix + tool.Menu, pinned);
            }

            SavePinnedOrder(GetPinnedOrder());
            MainToolbar.Refresh(ToolbarPath);
            Filter(search.value);
            UpdatePinButtons();
        }

        private void UpdatePinButtons()
        {
            bool hasPinned = false;
            bool hasUnpinned = false;
            foreach (var tool in Tools)
            {
                if (IsPinned(tool.Menu))
                    hasPinned = true;
                else
                    hasUnpinned = true;

                if (hasPinned && hasUnpinned)
                    break;
            }

            pinAllButton.SetEnabled(hasUnpinned);
            unpinAllButton.SetEnabled(hasPinned);
            List<int> order = GetPinnedOrder();
            bool orderChanged = false;
            for (int i = 1; i < order.Count; i++)
            {
                if (order[i - 1] <= order[i])
                    continue;

                orderChanged = true;
                break;
            }

            resetOrderButton.SetEnabled(orderChanged);
        }

        private void ResetOrder()
        {
            EditorPrefs.DeleteKey(PinnedOrderKey);
            MainToolbar.Refresh(ToolbarPath);
            Filter(search.value);
            UpdatePinButtons();
        }
#endif

        [MenuItem("PJDev/Tools", priority = -10000)]
        [Shortcut("PJDev/Tools", KeyCode.K, ShortcutModifiers.Action | ShortcutModifiers.Shift)]
        private static void Open()
        {
            var window = GetWindow<FrameworkToolsWindow>("PJDev Tools");
            window.minSize = new Vector2(300f, 240f);
            window.Focus();
            window.search?.schedule.Execute(() => window.search.Focus());
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.Clear();
            FrameworkEditorTheme.Apply(root);
            root.AddToClassList("pjdev-surface");
            root.UnregisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            root.style.paddingTop = root.style.paddingBottom = 6;
            root.style.paddingLeft = root.style.paddingRight = 8;
            root.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);

            search = new ToolbarSearchField { tooltip = "Search tools by name or category" };
            search.style.marginBottom = 6;
            search.RegisterValueChangedCallback(evt => Filter(evt.newValue));
            root.Add(search);

#if UNITY_6000_3_OR_NEWER
            var pinActions = new VisualElement { style = { flexDirection = FlexDirection.Row,
                flexWrap = Wrap.Wrap, alignItems = Align.Center, marginBottom = 4 } };
            pinnedOnly = new Toggle { text = "Pinned only", tooltip = "Show pinned tools in toolbar order. Drag to reorder." };
            pinnedOnly.style.marginRight = 8;
            pinnedOnly.RegisterValueChangedCallback(_ => Filter(search.value));
            pinActions.Add(pinnedOnly);
            pinActions.Add(new VisualElement { style = { flexGrow = 1 } });
            pinAllButton = new Button(() => SetAllPinned(true)) { text = "Pin All",
                tooltip = "Pin every tool, including tools hidden by the search filter" };
            unpinAllButton = new Button(() => SetAllPinned(false)) { text = "Unpin All",
                tooltip = "Unpin every tool, including tools hidden by the search filter" };
            resetOrderButton = new Button(ResetOrder) { text = "Reset Order",
                tooltip = "Restore the default order without unpinning tools" };
            pinActions.Add(pinAllButton);
            pinActions.Add(unpinAllButton);
            pinActions.Add(resetOrderButton);
            root.Add(pinActions);
            UpdatePinButtons();

            var header = new VisualElement { style = { flexDirection = FlexDirection.Row, paddingLeft = 8,
                paddingRight = 8, minHeight = 20, alignItems = Align.Center } };
            header.Add(new Label("Tool") { style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold } });
            header.Add(new Label("Pinned") { style = { width = 56, unityTextAlign = TextAnchor.MiddleCenter } });
            root.Add(header);
#endif

            results = new ListView
            {
                itemsSource = matches,
                fixedItemHeight = 36f,
                makeItem = MakeRow,
                bindItem = BindRow,
                selectionType = SelectionType.Single,
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                style = { flexGrow = 1, minHeight = 0 }
            };
            results.AddToClassList("pjdev-list");
            results.itemsChosen += _ => OpenSelected();
#if UNITY_6000_3_OR_NEWER
            results.reorderMode = ListViewReorderMode.Animated;
            results.itemIndexChanged += OnPinnedItemMoved;
            results.canStartDrag += args => args.id >= 0 && args.id < visiblePinnedCount;
#endif
            results.selectionChanged += _ => openButton?.SetEnabled(results.selectedIndex >= 0);
            root.Add(results);

            empty = new Label("No matching tools");
            empty.style.flexGrow = 1;
            empty.style.unityTextAlign = TextAnchor.MiddleCenter;
            root.Add(empty);
            openButton = FrameworkEditorTheme.StyleAction(new Button(OpenSelected) { text = "Open" }, primary: true);
            openButton.style.alignSelf = Align.FlexEnd;
            openButton.style.minWidth = 80;
            root.Add(openButton);

            Filter(string.Empty);
            search.schedule.Execute(() => search.Focus());
        }

        private VisualElement MakeRow()
        {
            var row = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row,
                alignItems = Align.Center, paddingLeft = 8, paddingRight = 8 } };
            var details = new VisualElement { style = { flexGrow = 1, minWidth = 0, overflow = Overflow.Hidden } };
            details.Add(new Label { name = "tool-name", style = {
                overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap } });
            details.Add(new Label { name = "tool-category", style = { fontSize = 10, opacity = 0.7f } });
            row.Add(details);
#if UNITY_6000_3_OR_NEWER
            var pin = new Toggle { name = "tool-pin", style = { width = 56, flexShrink = 0,
                alignItems = Align.Center, justifyContent = Justify.Center, marginLeft = 0, marginRight = 0 } };
            pin.RegisterValueChangedCallback(evt =>
            {
                if (pin.userData is string menuPath)
                    SetPinned(menuPath, evt.newValue);
            });
            row.Add(pin);
#endif
            return row;
        }

        private void BindRow(VisualElement row, int index)
        {
            var tool = Tools[matches[index]];
            row.Q<Label>("tool-name").text = tool.Name;
            row.Q<Label>("tool-category").text = tool.Category;
            row.tooltip = tool.Menu;
#if UNITY_6000_3_OR_NEWER
            Toggle pin = row.Q<Toggle>("tool-pin");
            pin.userData = tool.Menu;
            pin.tooltip = $"Pin {tool.Name} to the main toolbar";
            pin.SetValueWithoutNotify(IsPinned(tool.Menu));
            for (VisualElement parent = row.parent; parent != null && parent != results; parent = parent.parent)
            {
                if (!parent.ClassListContains(BaseListView.reorderableItemUssClassName))
                    continue;

                var handle = parent.Q(className: BaseListView.reorderableItemHandleUssClassName);
                if (handle != null)
                    handle.style.visibility = index < visiblePinnedCount ? Visibility.Visible : Visibility.Hidden;
                break;
            }
#endif
        }

        private void Filter(string query)
        {
            string[] words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            matches.Clear();
#if UNITY_6000_3_OR_NEWER
            List<int> order = GetPinnedOrder();
            visiblePinnedCount = 0;
            int pinnedCount = order.Count;
            if (!pinnedOnly.value)
            {
                for (int i = 0; i < Tools.Length; i++)
                {
                    if (!order.Contains(i))
                        order.Add(i);
                }
            }
#else
            List<int> order = null;
#endif
            int count = order?.Count ?? Tools.Length;
            for (int row = 0; row < count; row++)
            {
                int i = order == null ? row : order[row];
                var tool = Tools[i];
                bool matched = true;
                foreach (string word in words)
                {
                    if (tool.Menu.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tool.Name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tool.Category.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    matched = false;
                    break;
                }

                if (matched)
                {
                    matches.Add(i);
#if UNITY_6000_3_OR_NEWER
                    if (row < pinnedCount)
                        visiblePinnedCount++;
#endif
                }
            }

#if UNITY_6000_3_OR_NEWER
            results.reorderable = visiblePinnedCount > 0;
#endif
            results.ClearSelection();
            results.RefreshItems();
            bool hasResults = matches.Count > 0;
            results.style.display = hasResults ? DisplayStyle.Flex : DisplayStyle.None;
            empty.style.display = hasResults ? DisplayStyle.None : DisplayStyle.Flex;
            openButton.SetEnabled(hasResults);
            if (hasResults)
            {
                results.SetSelection(0);
                results.ScrollToItem(0);
            }
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
#if UNITY_6000_3_OR_NEWER
            for (var element = evt.target as VisualElement; element != null && element != results; element = element.parent)
            {
                if (element is Toggle && evt.keyCode != KeyCode.Escape)
                    return;
            }
#endif
            if (evt.keyCode == KeyCode.Escape)
                Close();
            else if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                OpenSelected();
            else if (matches.Count > 0 && (evt.keyCode == KeyCode.UpArrow || evt.keyCode == KeyCode.DownArrow))
            {
                int index = Mathf.Clamp(results.selectedIndex + (evt.keyCode == KeyCode.UpArrow ? -1 : 1), 0, matches.Count - 1);
                results.SetSelection(index);
                results.ScrollToItem(index);
            }
            else
                return;

            evt.StopImmediatePropagation();
        }

        private void OpenSelected()
        {
            int index = results.selectedIndex;
            if (index < 0 || index >= matches.Count)
                return;

            var tool = Tools[matches[index]];
            ExecuteTool(tool.Name, tool.Menu);
        }

        private static void ExecuteTool(string name, string menuPath)
        {
            if (!EditorApplication.ExecuteMenuItem(menuPath))
                focusedWindow?.ShowNotification(new GUIContent($"{name} is unavailable."));
        }
    }
}
