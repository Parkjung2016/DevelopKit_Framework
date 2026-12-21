using System;
using System.Collections.Generic;
using PJDev.DevelopKit.Framework.AbilitySystem.Runtime;
using PJDev.DevelopKit.Framework.EquipmentSystem.Runtime;
using PJDev.DevelopKit.Framework.GameplayTagSystem.Runtime;
using PJDev.DevelopKit.Framework.InventorySystem.Runtime;
using PJDev.DevelopKit.Framework.StatSystem.Runtime;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors
{
    internal sealed class GameplayCheatsWindow : EditorWindow
    {
        private const float SideBySideWidth = 580;
        private const string StyleGuid = "fa62c402d65e41bb8302b475192e3986";
        private const float TargetRowHeight = 25;

        [SerializeField] private GameObject target;
        [SerializeField] private int activeTab;

        private readonly HashSet<GameObject> targetObjects = new();
        private readonly List<GameObject> targets = new();
        private readonly List<TargetNode> targetRows = new();
        private readonly List<TargetNode> sceneNodes = new();
        private readonly Dictionary<(GameObject Object, Scene Scene), TargetNode> targetNodes = new();
        private readonly HashSet<(GameObject Object, Scene Scene)> collapsedGroups = new();
        private readonly Dictionary<GameObject, string> targetPaths = new();
        private bool searchingTargets;
        private int visibleTargetCount;
        private ListView targetList;
        private ToolbarSearchField targetSearch;
        private Label targetHeading;
        private Label targetName;
        private Label targetPath;
        private Label noMatches;
        private VisualElement layout;
        private VisualElement targetPicker;
        private IVisualElementScheduledItem pendingTargetRefresh;
        private ObjectInventorySystem inventory;
        private ObjectEquipmentSystem equipment;
        private ObjectInventorySystem equipmentInventory;
        private ObjectStatSystem stats;
        private ObjectAbilitySystem abilities;
        private ObjectGameplayTagContainer tags;
        private VisualElement controls;
        private VisualElement tabBar;
        private ScrollView workspace;
        private Label empty;
        private HelpBox status;
        private InventoryCheatsPanel inventoryPanel;
        private EquipmentCheatsPanel equipmentPanel;
        private StatCheatsPanel statPanel;
        private AbilityCheatsPanel abilityPanel;
        private GameplayTagCheatsPanel tagPanel;
        private (Button Button, VisualElement Panel, Func<bool> IsAvailable)[] tabs;
        private bool inventoryReady;
        private bool equipmentReady;
        private bool refreshQueued;

        private sealed class TargetNode
        {
            public (GameObject Object, Scene Scene) Key;
            public string Name;
            public string Path;
            public TargetNode Parent;
            public readonly List<TargetNode> Children = new();
            public int Depth;
            public bool IsTarget;
            public bool MatchesSearch;
        }

        [MenuItem("PJDev/Debug/Gameplay Cheats")]
        private static void Open()
        {
            var window = GetWindow<GameplayCheatsWindow>("Gameplay Cheats");
            window.minSize = new Vector2(330f, 300f);
        }

        public void CreateGUI()
        {
            pendingTargetRefresh?.Pause();
            pendingTargetRefresh = null;
            UnbindTargets();
            VisualElement root = rootVisualElement;
            root.Clear();
            FrameworkEditorTheme.Apply(root);
            root.AddToClassList("pjdev-surface");
            string stylePath = AssetDatabase.GUIDToAssetPath(StyleGuid);
            if (!string.IsNullOrEmpty(stylePath) && AssetDatabase.LoadAssetAtPath<StyleSheet>(stylePath) is { } sheet &&
                !root.styleSheets.Contains(sheet))
                root.styleSheets.Add(sheet);
            refreshQueued = false;
            layout = new VisualElement { style = { flexGrow = 1, minHeight = 0, overflow = Overflow.Hidden } };
            layout.AddToClassList(EditorGUIUtility.isProSkin ? "cheats-dark" : "cheats-light");
            root.Add(layout);
            layout.RegisterCallback<GeometryChangedEvent>(evt => UpdateLayout(evt.newRect.width, evt.newRect.height));
            Color divider = EditorGUIUtility.isProSkin ? new Color(1, 1, 1, 0.12f) : new Color(0, 0, 0, 0.18f);
            targetPicker = new VisualElement { style = { flexShrink = 0, minHeight = 0, overflow = Overflow.Hidden,
                paddingTop = 8, paddingLeft = 8, paddingRight = 8, paddingBottom = 6,
                borderRightColor = divider, borderBottomColor = divider } };
            targetHeading = CreateClippedLabel(bold: true);
            targetHeading.AddToClassList("cheats-heading");
            targetPicker.AddToClassList("cheats-sidebar");
            targetPicker.Add(targetHeading);
            targetSearch = new ToolbarSearchField { tooltip = "Search by name or Hierarchy path" };
            targetSearch.style.marginTop = 4;
            targetSearch.style.marginBottom = 6;
            targetSearch.RegisterValueChangedCallback(_ => FilterTargets());
            targetPicker.Add(targetSearch);
            targetList = new ListView
            {
                itemsSource = targetRows,
                fixedItemHeight = TargetRowHeight,
                selectionType = SelectionType.None,
                focusable = true,
                style = { flexGrow = 1, minHeight = 0 },
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                makeItem = CreateTargetRow,
                bindItem = BindTargetRow
            };
            targetList.AddToClassList("cheats-targets");
            targetList.RegisterCallback<KeyDownEvent>(OnTargetListKeyDown, TrickleDown.TrickleDown);
            targetPicker.Add(targetList);
            noMatches = new Label("No matching targets") { style = { opacity = 0.75f } };
            targetPicker.Add(noMatches);
            layout.Add(targetPicker);

            inventoryPanel = new InventoryCheatsPanel(Report);
            equipmentPanel = new EquipmentCheatsPanel(Report);
            statPanel = new StatCheatsPanel(ReportStat);
            abilityPanel = new AbilityCheatsPanel(ReportAbility);
            tagPanel = new GameplayTagCheatsPanel(ReportTag);

            controls = new VisualElement { style = { flexGrow = 1, minHeight = 0, minWidth = 0, overflow = Overflow.Hidden,
                paddingTop = 10, paddingLeft = 12, paddingRight = 12, paddingBottom = 8 } };
            targetName = CreateClippedLabel(bold: true);
            targetName.style.fontSize = 15;
            targetPath = CreateClippedLabel();
            targetPath.style.opacity = 0.7f;
            targetPath.style.marginBottom = 6;
            controls.Add(targetName);
            controls.Add(targetPath);
            tabBar = CreateRow();
            tabBar.AddToClassList("cheats-navigation");
            workspace = new ScrollView { style = { flexGrow = 1, minHeight = 0, paddingTop = 6 } };
            empty = new Label { style = { whiteSpace = WhiteSpace.Normal, paddingTop = 8, opacity = 0.75f } };
            workspace.Add(empty);
            tabs = new (Button, VisualElement, Func<bool>)[5];
            AddTab(0, "Inventory", inventoryPanel, () => inventory != null);
            AddTab(1, "Equipment", equipmentPanel, () => equipment != null);
            AddTab(2, "Stats", statPanel, () => stats != null);
            AddTab(3, "Abilities", abilityPanel, () => abilities != null);
            AddTab(4, "Tags", tagPanel, () => tags != null);
            activeTab = Mathf.Clamp(activeTab, 0, tabs.Length - 1);
            controls.Add(tabBar);
            controls.Add(workspace);
            layout.Add(controls);
            controls.schedule.Execute(RefreshActivePanel).Every(250);

            status = new HelpBox { style = { marginTop = 4 } };
            controls.Add(status);
            RefreshTargets();
            BindTargets();
            UpdateLayout(position.width, position.height);
        }

        private void OnTargetListKeyDown(KeyDownEvent evt)
        {
            int index = FindTargetNavigationAnchor();
            switch (evt.keyCode)
            {
                case KeyCode.UpArrow:
                    MoveToTarget(index < 0 ? targetRows.Count - 1 : index - 1, -1);
                    break;
                case KeyCode.DownArrow:
                    MoveToTarget(index + 1, 1);
                    break;
                case KeyCode.RightArrow:
                    NavigateTargetBranch(index, expand: true);
                    break;
                case KeyCode.LeftArrow:
                    NavigateTargetBranch(index, expand: false);
                    break;
                default:
                    return;
            }

            evt.StopImmediatePropagation();
        }

        private int FindTargetNavigationAnchor()
        {
            if (target == null || !targetNodes.TryGetValue((target, target.scene), out TargetNode node))
                return -1;

            for (; node != null; node = node.Parent)
            {
                int index = targetRows.IndexOf(node);
                if (index >= 0)
                    return index;
            }

            return -1;
        }

        private void MoveToTarget(int index, int step)
        {
            for (; index >= 0 && index < targetRows.Count; index += step)
            {
                if (!TrySelectTarget(targetRows[index]))
                    continue;

                targetList.ScrollToItem(index);
                break;
            }
        }

        private bool TrySelectTarget(TargetNode node)
        {
            GameObject next = node.Key.Object;
            if (!node.IsTarget || next == null)
                return false;

            if (next != target)
            {
                GameObject previous = target;
                SetTarget(next);
                RefreshTargetRow(previous);
                RefreshTargetRow(next);
            }

            return true;
        }

        private void NavigateTargetBranch(int index, bool expand)
        {
            if (index < 0 || index >= targetRows.Count)
                return;

            TargetNode node = targetRows[index];
            if (!searchingTargets && node.Children.Count > 0 &&
                (expand ? collapsedGroups.Remove(node.Key) : collapsedGroups.Add(node.Key)))
                FilterTargets();
        }

        private void UpdateLayout(float width, float height)
        {
            bool sideBySide = width >= SideBySideWidth;
            layout.style.flexDirection = sideBySide ? FlexDirection.Row : FlexDirection.Column;
            targetPicker.style.width = sideBySide ? new StyleLength(Mathf.Clamp(width * 0.31f, 180f, 270f)) : StyleKeyword.Auto;
            targetPicker.style.borderRightWidth = sideBySide ? 1 : 0;
            targetPicker.style.borderBottomWidth = sideBySide ? 0 : 1;
            targetPicker.style.maxHeight = sideBySide ? StyleKeyword.None : new StyleLength(Mathf.Clamp(height * 0.36f, 56f, 156f));
            targetList.style.height = sideBySide ? StyleKeyword.Auto
                : new StyleLength(Mathf.Min(5, targetRows.Count) * TargetRowHeight);
            targetList.style.flexShrink = sideBySide ? 0 : 1;
        }

        private static Label CreateClippedLabel(bool bold = false) => new()
        {
            style = { whiteSpace = WhiteSpace.NoWrap, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis,
                unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal }
        };

        private VisualElement CreateTargetRow()
        {
            var row = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row,
                alignItems = Align.Center, paddingRight = 4 } };
            row.AddToClassList("cheats-target-row");
            var fold = new Button();
            fold.AddToClassList("cheats-fold");
            var arrow = new VisualElement { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList("cheats-chevron");
            fold.Add(arrow);
            fold.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());
            fold.RegisterCallback<PointerUpEvent>(evt => evt.StopPropagation());
            fold.clicked += () =>
            {
                if (fold.userData is TargetNode node)
                    ToggleBranch(node);
                targetList.Focus();
            };
            row.Add(fold);
            var title = CreateClippedLabel();
            title.style.flexGrow = 1;
            title.style.minWidth = 0;
            row.Add(title);
            row.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 || row.userData is not TargetNode node)
                    return;

                TrySelectTarget(node);
                targetList.Focus();
            });
            return row;
        }

        private void BindTargetRow(VisualElement row, int index)
        {
            TargetNode node = targetRows[index];
            row.userData = node;
            bool isScene = node.Parent == null;
            bool expanded = searchingTargets || !collapsedGroups.Contains(node.Key);
            row.EnableInClassList("cheats-group", isScene);
            row.EnableInClassList("cheats-ancestor", !isScene && !node.IsTarget);
            row.EnableInClassList("cheats-current-target", node.IsTarget && node.Key.Object == target);
            row.style.paddingLeft = 3 + Mathf.Min(10, node.Depth) * 12;
            row.tooltip = node.Path;
            var fold = (Button)row[0];
            fold.userData = node;
            fold.style.visibility = node.Children.Count > 0 ? Visibility.Visible : Visibility.Hidden;
            fold.focusable = false;
            fold.SetEnabled(!searchingTargets);
            fold.EnableInClassList("cheats-expanded", expanded);
            fold.tooltip = searchingTargets ? "Search results are expanded"
                : expanded ? "Collapse " + node.Name : "Expand " + node.Name;
            var title = (Label)row[1];
            title.style.unityFontStyleAndWeight = isScene ? FontStyle.Bold : FontStyle.Normal;
            title.text = node.Name;
        }

        private void ToggleBranch(TargetNode node)
        {
            if (searchingTargets || node.Children.Count == 0)
                return;

            if (!collapsedGroups.Add(node.Key))
                collapsedGroups.Remove(node.Key);
            FilterTargets();
        }

        private void AddTab(int index, string name, VisualElement panel, Func<bool> isAvailable)
        {
            var button = CreateChoice(name, () =>
            {
                activeTab = index;
                workspace.scrollOffset = Vector2.zero;
                SetStatus(null, HelpBoxMessageType.Info);
                UpdateWorkspace();
                RefreshActivePanel();
            });
            tabs[index] = (button, panel, isAvailable);
            tabBar.Add(button);
            panel.AddToClassList("cheats-panel");
            workspace.Add(panel);
        }

                    internal static Button CreateChoice(string label, Action clicked) =>
            FrameworkEditorTheme.CreateChoice(label, clicked);

        internal static void SetChoiceSelected(Button button, bool selected) =>
            FrameworkEditorTheme.SetSelected(button, selected);

        internal static Button StyleAction(Button button, bool primary = false, bool destructive = false) =>
            FrameworkEditorTheme.StyleAction(button, primary, destructive);

        internal static VisualElement CreateRow() => new()
        {
            style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center }
        };

        internal static void AddField<T>(VisualElement row, BaseField<T> field, float minWidth, float labelWidth)
        {
            field.style.flexGrow = 1;
            field.style.minWidth = minWidth;
            field.labelElement.style.width = labelWidth;
            field.labelElement.style.minWidth = labelWidth;
            row.Add(field);
        }

        private void SetTarget(GameObject selected)
        {
            target = EditorApplication.isPlaying && IsSceneObject(selected) ? selected : null;
            UpdateTargetHeading();
            workspace.scrollOffset = Vector2.zero;
            BindTargets();
        }

        private void RefreshTargets()
        {
            targetObjects.Clear();
            targets.Clear();
            targetPaths.Clear();
            targetNodes.Clear();
            sceneNodes.Clear();
            if (EditorApplication.isPlaying)
            {
                CollectTargets<ObjectInventorySystem>();
                CollectTargets<ObjectEquipmentSystem>();
                CollectTargets<ObjectStatSystem>();
                CollectTargets<ObjectAbilitySystem>();
                CollectTargets<ObjectGameplayTagContainer>();
                targets.AddRange(targetObjects);
                foreach (GameObject candidate in targets)
                {
                    TargetNode node = GetTargetNode(candidate, candidate.scene);
                    node.IsTarget = true;
                    targetPaths.Add(candidate, node.Path);
                }
                sceneNodes.Sort(CompareTargetNodes);
                foreach (TargetNode node in targetNodes.Values)
                    node.Children.Sort(CompareTargetNodes);
                collapsedGroups.RemoveWhere(key => !targetNodes.ContainsKey(key));
            }

            if (!ReferenceEquals(target, null) && !targetObjects.Contains(target))
                SetTarget(null);
            FilterTargets();
        }

        private void FilterTargets()
        {
            string query = targetSearch.value?.Trim() ?? string.Empty;
            searchingTargets = query.Length > 0;
            targetRows.Clear();
            visibleTargetCount = 0;
            foreach (TargetNode node in targetNodes.Values)
                node.MatchesSearch = !searchingTargets;

            foreach (GameObject candidate in targets)
            {
                if (candidate == null || !targetNodes.TryGetValue((candidate, candidate.scene), out TargetNode match) ||
                    (searchingTargets && match.Path.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0))
                    continue;

                visibleTargetCount++;
                for (TargetNode node = match; node != null && !node.MatchesSearch; node = node.Parent)
                    node.MatchesSearch = true;
            }

            foreach (TargetNode scene in sceneNodes)
                AddVisibleTargetRows(scene);

            bool found = visibleTargetCount > 0;
            targetList.style.display = found ? DisplayStyle.Flex : DisplayStyle.None;
            noMatches.style.display = found ? DisplayStyle.None : DisplayStyle.Flex;
            targetList.RefreshItems();
            UpdateTargetHeading();
            Rect bounds = layout.contentRect;
            UpdateLayout(bounds.width, bounds.height);
        }

        private void AddVisibleTargetRows(TargetNode node)
        {
            if (!node.MatchesSearch)
                return;

            targetRows.Add(node);
            if (searchingTargets || !collapsedGroups.Contains(node.Key))
                foreach (TargetNode child in node.Children)
                    AddVisibleTargetRows(child);
        }

        private void RefreshTargetRow(GameObject value)
        {
            if (value == null || !targetNodes.TryGetValue((value, value.scene), out TargetNode node))
                return;

            int index = targetRows.IndexOf(node);
            if (index >= 0)
                targetList.RefreshItem(index);
        }

        private void UpdateTargetHeading()
        {
            string count = visibleTargetCount == targets.Count
                ? targets.Count.ToString() : $"{visibleTargetCount}/{targets.Count}";
            targetHeading.text = $"Targets ({count})";
            targetName.text = target != null ? target.name : string.Empty;
            targetPath.text = target != null && targetPaths.TryGetValue(target, out string path) ? path : string.Empty;
            targetPath.tooltip = targetPath.text;
        }

        private void CollectTargets<T>() where T : Component
        {
            foreach (T system in FindObjectsByType<T>(FindObjectsInactive.Include))
            {
                if (IsSceneObject(system.gameObject))
                    targetObjects.Add(system.gameObject);
            }
        }

        private TargetNode GetTargetNode(GameObject value, Scene scene)
        {
            var key = (value, scene);
            if (targetNodes.TryGetValue(key, out TargetNode existing))
                return existing;

            Transform parentTransform = value != null ? value.transform.parent : null;
            TargetNode parent = value != null ? GetTargetNode(parentTransform != null ? parentTransform.gameObject : null, scene) : null;
            string name = value != null ? value.name : scene.name;
            var node = new TargetNode
            {
                Key = key, Name = name, Parent = parent,
                Path = parent != null ? parent.Path + "/" + name : name,
                Depth = parent != null ? parent.Depth + 1 : 0
            };
            targetNodes.Add(key, node);
            (parent != null ? parent.Children : sceneNodes).Add(node);
            return node;
        }

        private static int CompareTargetNodes(TargetNode left, TargetNode right)
        {
            if (left.Key.Object != null && right.Key.Object != null)
                return left.Key.Object.transform.GetSiblingIndex().CompareTo(right.Key.Object.transform.GetSiblingIndex());
            int order = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
            return order != 0 ? order : left.Key.Scene.GetHashCode().CompareTo(right.Key.Scene.GetHashCode());
        }

        private static bool IsSceneObject(GameObject value) =>
            value != null && value.scene.IsValid() && value.scene.isLoaded && !EditorUtility.IsPersistent(value);

        private static T FindSystem<T>(GameObject selected) where T : Component
        {
            return selected.GetComponentInChildren<T>(true);
        }

        private void OnHierarchyChanged()
        {
            if (!EditorApplication.isPlaying || controls == null || !controls.enabledSelf)
                return;

            pendingTargetRefresh ??= targetPicker.schedule.Execute(() =>
            {
                pendingTargetRefresh = null;
                RefreshTargets();
                if (target != null && HasBindingChanged())
                    BindTargets();
                else
                    UpdateWorkspace();
            });
        }

        private bool HasBindingChanged()
        {
            var nextEquipment = FindSystem<ObjectEquipmentSystem>(target);
            var nextInventory = nextEquipment != null ? nextEquipment.Inventory : null;
            return !ReferenceEquals(equipment, nextEquipment) ||
                   !ReferenceEquals(inventory, nextInventory != null ? nextInventory : FindSystem<ObjectInventorySystem>(target)) ||
                   !ReferenceEquals(stats, FindSystem<ObjectStatSystem>(target)) ||
                   !ReferenceEquals(abilities, FindSystem<ObjectAbilitySystem>(target)) ||
                   !ReferenceEquals(tags, FindSystem<ObjectGameplayTagContainer>(target));
        }

        private void OnEnable()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            pendingTargetRefresh?.Pause();
            pendingTargetRefresh = null;
            UnbindTargets();
            tagPanel?.Bind(null);
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (controls == null)
                return;

            if (state == PlayModeStateChange.ExitingPlayMode)
            {
                collapsedGroups.Clear();
                pendingTargetRefresh?.Pause();
                pendingTargetRefresh = null;
                BindTargets(allowCommands: false);
            }
            else if (state == PlayModeStateChange.EnteredPlayMode || state == PlayModeStateChange.EnteredEditMode)
            {
                RefreshTargets();
                BindTargets();
            }
        }

        private void BindTargets(bool allowCommands = true)
        {
            UnbindTargets();
            controls.SetEnabled(allowCommands && EditorApplication.isPlaying);
            if (controls.enabledSelf && IsSceneObject(target))
            {
                equipment = FindSystem<ObjectEquipmentSystem>(target);
                equipmentInventory = equipment != null ? equipment.Inventory : null;
                inventory = equipmentInventory != null ? equipmentInventory : FindSystem<ObjectInventorySystem>(target);
                stats = FindSystem<ObjectStatSystem>(target);
                abilities = FindSystem<ObjectAbilitySystem>(target);
                tags = FindSystem<ObjectGameplayTagContainer>(target);
            }

            if (equipmentInventory != null)
                equipmentInventory.OnInventoryChanged += OnInventoryChanged;
            if (inventory != null && !ReferenceEquals(inventory, equipmentInventory))
                inventory.OnInventoryChanged += OnInventoryChanged;
            if (equipment != null)
                equipment.OnEquipmentChanged += OnEquipmentChanged;

            RefreshInventoryPanels();
            statPanel.Bind(stats);
            abilityPanel.Bind(abilities);
            tagPanel.Bind(tags);
            if (!tabs[activeTab].IsAvailable())
            {
                int firstAvailable = Array.FindIndex(tabs, tab => tab.IsAvailable());
                if (firstAvailable >= 0)
                    activeTab = firstAvailable;
            }
            SetStatus(null, HelpBoxMessageType.Info);
            UpdateWorkspace();
        }

        private void RefreshInventoryPanels()
        {
            inventoryReady = inventory != null && inventory.IsInitialized;
            equipmentReady = equipment != null && equipment.IsInitialized;
            inventoryPanel.Bind(inventory, equipmentInventory == inventory ? equipment?.ReadOnlyEquipment?.EquipmentContainerId : null);
            equipmentPanel.Bind(equipment);
        }

        private void RefreshActivePanel()
        {
            if (!controls.enabledSelf || !EditorApplication.isPlaying)
                return;

            if ((target == null && !ReferenceEquals(target, null)) ||
                (equipment != null && !ReferenceEquals(equipment.Inventory, equipmentInventory)) ||
                IsDestroyed(inventory) || IsDestroyed(equipment) || IsDestroyed(stats) ||
                IsDestroyed(abilities) || IsDestroyed(tags))
            {
                RefreshTargets();
                if (target != null)
                    BindTargets();
                return;
            }

            if (inventoryReady != (inventory != null && inventory.IsInitialized) ||
                equipmentReady != (equipment != null && equipment.IsInitialized))
                RefreshInventoryPanels();

            if (tabs[activeTab].Panel == statPanel)
                statPanel.RefreshValues();
            else if (tabs[activeTab].Panel == abilityPanel)
                abilityPanel.RefreshAbilities();
        }

        private static bool IsDestroyed(UnityEngine.Object value) => value == null && !ReferenceEquals(value, null);

        private void UpdateWorkspace()
        {
            bool playing = controls.enabledSelf;
            bool hasTarget = target != null;
            bool available = false;
            for (int i = 0; i < tabs.Length; i++)
            {
                var (button, panel, isAvailable) = tabs[i];
                bool selected = activeTab == i;
                bool hasSystem = isAvailable();
                button.SetEnabled(hasSystem);
                SetChoiceSelected(button, selected && hasSystem);
                button.tooltip = hasSystem ? null : "Not found on the target";
                panel.style.display = playing && hasTarget && selected && hasSystem ? DisplayStyle.Flex : DisplayStyle.None;
                if (selected)
                    available = hasSystem;
            }

            tabBar.style.display = playing && hasTarget ? DisplayStyle.Flex : DisplayStyle.None;
            targetName.style.display = targetPath.style.display = playing && hasTarget ? DisplayStyle.Flex : DisplayStyle.None;
            targetPicker.style.display = playing && targets.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            empty.text = !playing ? "Play Mode required." : targets.Count == 0 ? "No gameplay targets found."
                : !hasTarget ? "No target selected."
                : "No gameplay systems found on this target.";
            empty.style.display = playing && hasTarget && available ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void UnbindTargets()
        {
            if (!ReferenceEquals(equipmentInventory, null))
                equipmentInventory.OnInventoryChanged -= OnInventoryChanged;
            if (!ReferenceEquals(inventory, null) && !ReferenceEquals(inventory, equipmentInventory))
                inventory.OnInventoryChanged -= OnInventoryChanged;
            if (!ReferenceEquals(equipment, null))
                equipment.OnEquipmentChanged -= OnEquipmentChanged;
            inventory = null;
            equipment = null;
            equipmentInventory = null;
            stats = null;
            abilities = null;
            tags = null;
        }

        private void OnInventoryChanged(InventoryChangeResult _) => QueueRefresh();

        private void OnEquipmentChanged(EquipmentChangeEventArgs _) => QueueRefresh();

        private void QueueRefresh()
        {
            if (refreshQueued)
                return;

            refreshQueued = true;
            controls.schedule.Execute(() =>
            {
                refreshQueued = false;
                if (!EditorApplication.isPlaying || !controls.enabledSelf)
                    return;

                if (equipment != null)
                    equipmentPanel.RefreshSlots();
                if (inventory != null)
                    inventoryPanel.RefreshOwnedItems();
            });
        }

        private void Report(string action, Func<InventoryChangeResult> command)
        {
            RunCommand(action, () =>
            {
                InventoryChangeResult result = command();
                string message = !result.Success ? $"{action}: {result.Reason}"
                    : result.IsPartialSuccess ? $"{action}: {result.ProcessedCount} applied, {result.Remainder} remaining."
                    : $"{action}: {result.ProcessedCount} applied.";
                SetStatus(message, result.Success && !result.IsPartialSuccess ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning);
            });
        }

        private void ReportStat(string action, Action command)
        {
            RunCommand(action, () =>
            {
                command();
                statPanel.RefreshValues();
                SetStatus($"{action} applied.", HelpBoxMessageType.Info);
            });
        }

        private void ReportAbility(string action, Func<bool> command)
        {
            RunCommand(action, () =>
            {
                bool success = command();
                abilityPanel.RefreshAbilities();
                SetStatus(success ? $"{action}: done." : $"{action}: rejected by the Ability System.",
                    success ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning);
            });
        }

        private void ReportTag(string action, Func<bool> command)
        {
            RunCommand(action, () =>
            {
                bool success = command();
                SetStatus(success ? $"{action}: done." : $"{action}: no applicable tag.",
                    success ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning);
            });
        }

        private void RunCommand(string action, Action command)
        {
            if (!EditorApplication.isPlaying || !controls.enabledInHierarchy)
                return;

            try
            {
                command();
            }
            catch (Exception exception)
            {
                SetStatus($"{action}: {exception.Message}", HelpBoxMessageType.Error);
                Debug.LogException(exception);
            }
        }

        private void SetStatus(string message, HelpBoxMessageType type)
        {
            status.text = message ?? string.Empty;
            status.messageType = type;
            status.style.display = message == null ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
