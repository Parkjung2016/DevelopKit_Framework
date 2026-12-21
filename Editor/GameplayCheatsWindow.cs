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
        private const float TargetRowHeight = 34;

        [SerializeField] private GameObject target;
        [SerializeField] private int activeTab;

        private readonly HashSet<GameObject> targetObjects = new();
        private readonly List<GameObject> targets = new();
        private readonly List<(GameObject Target, (Transform Parent, Scene Scene, string Path)? Group)> targetRows = new();
        private readonly HashSet<(Transform Parent, Scene Scene)> collapsedGroups = new();
        private readonly Dictionary<GameObject, string> targetPaths = new();
        private readonly Dictionary<GameObject, (Transform Parent, Scene Scene, string Path)> targetGroups = new();
        private int visibleTargetCount;
        private int selectedTargetRow;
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
            refreshQueued = false;
            layout = new VisualElement { style = { flexGrow = 1, minHeight = 0, overflow = Overflow.Hidden } };
            root.Add(layout);
            layout.RegisterCallback<GeometryChangedEvent>(evt => UpdateLayout(evt.newRect.width, evt.newRect.height));
            Color divider = EditorGUIUtility.isProSkin ? new Color(1, 1, 1, 0.12f) : new Color(0, 0, 0, 0.18f);
            targetPicker = new VisualElement { style = { flexShrink = 0, minHeight = 0, overflow = Overflow.Hidden,
                paddingTop = 8, paddingLeft = 8, paddingRight = 8, paddingBottom = 6,
                borderRightColor = divider, borderBottomColor = divider } };
            targetHeading = CreateClippedLabel(bold: true);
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
                style = { flexGrow = 1, minHeight = 0 },
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                makeItem = CreateTargetRow,
                bindItem = BindTargetRow
            };
            targetList.selectedIndicesChanged += _ =>
            {
                int index = targetList.selectedIndex;
                if (index >= 0 && index < targetRows.Count && targetRows[index].Group is { } group)
                {
                    var key = (group.Parent, group.Scene);
                    if (!collapsedGroups.Add(key))
                        collapsedGroups.Remove(key);
                    FilterTargets();
                    return;
                }

                if (index < 0 || index >= targetRows.Count || targetRows[index].Target == null)
                {
                    RestoreTargetSelection();
                    return;
                }

                selectedTargetRow = index;
                SetTarget(targetRows[index].Target);
            };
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
                paddingTop = 8, paddingLeft = 8, paddingRight = 8, paddingBottom = 6 } };
            targetName = CreateClippedLabel(bold: true);
            targetName.style.fontSize = 15;
            targetPath = CreateClippedLabel();
            targetPath.style.opacity = 0.7f;
            targetPath.style.marginBottom = 6;
            controls.Add(targetName);
            controls.Add(targetPath);
            tabBar = CreateRow();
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

        private void UpdateLayout(float width, float height)
        {
            bool sideBySide = width >= SideBySideWidth;
            layout.style.flexDirection = sideBySide ? FlexDirection.Row : FlexDirection.Column;
            targetPicker.style.width = sideBySide ? new StyleLength(Mathf.Clamp(width * 0.31f, 180f, 270f)) : StyleKeyword.Auto;
            targetPicker.style.borderRightWidth = sideBySide ? 1 : 0;
            targetPicker.style.borderBottomWidth = sideBySide ? 0 : 1;
            targetPicker.style.maxHeight = sideBySide ? StyleKeyword.None : new StyleLength(Mathf.Clamp(height * 0.36f, 56f, 156f));
            targetList.style.height = sideBySide ? StyleKeyword.Auto
                : new StyleLength(Mathf.Min(3, targetRows.Count) * TargetRowHeight);
            targetList.style.flexShrink = sideBySide ? 0 : 1;
        }

        private static Label CreateClippedLabel(bool bold = false) => new()
        {
            style = { whiteSpace = WhiteSpace.NoWrap, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis,
                unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal }
        };

        private static VisualElement CreateTargetRow()
        {
            var row = new VisualElement { style = { flexGrow = 1, justifyContent = Justify.Center,
                paddingLeft = 5, paddingRight = 4 } };
            row.Add(CreateClippedLabel(bold: true));
            Label path = CreateClippedLabel();
            path.style.fontSize = 10;
            path.style.opacity = 0.73f;
            row.Add(path);
            return row;
        }

        private void BindTargetRow(VisualElement row, int index)
        {
            var (candidate, group) = targetRows[index];
            bool isGroup = group != null;
            string path = isGroup ? group.Value.Path : candidate != null && targetPaths.TryGetValue(candidate, out string fullPath)
                ? fullPath : string.Empty;
            row.style.paddingLeft = isGroup ? 5 : 15;
            ((Label)row[0]).style.unityFontStyleAndWeight = isGroup ? FontStyle.Bold : FontStyle.Normal;
            ((Label)row[1]).style.display = isGroup ? DisplayStyle.Flex : DisplayStyle.None;
            if (isGroup)
            {
                int groupSeparator = path.LastIndexOf('/');
                var key = (group.Value.Parent, group.Value.Scene);
                string marker = collapsedGroups.Contains(key) ? "\u25B8" : "\u25BE";
                string name = groupSeparator >= 0 ? path.Substring(groupSeparator + 1) : path;
                ((Label)row[0]).text = $"{marker}  {name}";
                ((Label)row[1]).text = groupSeparator >= 0 ? path.Substring(0, groupSeparator) : string.Empty;
                row.tooltip = path;
                return;
            }

            ((Label)row[0]).text = candidate != null ? candidate.name : string.Empty;
            ((Label)row[1]).text = string.Empty;
            row.tooltip = path;
        }

        private void AddTab(int index, string name, VisualElement panel, Func<bool> isAvailable)
        {
            var button = new ToolbarButton(() =>
            {
                activeTab = index;
                workspace.scrollOffset = Vector2.zero;
                SetStatus(null, HelpBoxMessageType.Info);
                UpdateWorkspace();
                RefreshActivePanel();
            })
            {
                text = name,
                style = { flexGrow = 1, minHeight = 24, marginBottom = 0, borderBottomWidth = 2 }
            };
            tabs[index] = (button, panel, isAvailable);
            tabBar.Add(button);
            workspace.Add(panel);
        }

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
            targetGroups.Clear();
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
                    string path = GetHierarchyPath(candidate);
                    targetPaths.Add(candidate, path);
                    targetGroups.Add(candidate, (candidate.transform.parent, candidate.scene, path.Substring(0, path.LastIndexOf('/'))));
                }
                targets.Sort(CompareTargets);
            }

            if (!ReferenceEquals(target, null) && !targetObjects.Contains(target))
                SetTarget(null);
            FilterTargets();
        }

        private void FilterTargets()
        {
            string query = targetSearch.value?.Trim() ?? string.Empty;
            targetRows.Clear();
            visibleTargetCount = 0;
            selectedTargetRow = -1;
            (Transform Parent, Scene Scene, string Path)? previousGroup = null;
            foreach (GameObject candidate in targets)
            {
                if (candidate == null || (query.Length != 0 &&
                    targetPaths[candidate].IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0))
                    continue;

                var group = targetGroups[candidate];
                if (!previousGroup.HasValue || !previousGroup.Value.Equals(group))
                    targetRows.Add((null, group));

                visibleTargetCount++;
                previousGroup = group;
                if (collapsedGroups.Contains((group.Parent, group.Scene)))
                    continue;
                if (candidate == target)
                    selectedTargetRow = targetRows.Count;
                targetRows.Add((candidate, null));
            }

            bool found = visibleTargetCount > 0;
            targetList.style.display = found ? DisplayStyle.Flex : DisplayStyle.None;
            noMatches.style.display = found ? DisplayStyle.None : DisplayStyle.Flex;
            RestoreTargetSelection();
            targetList.RefreshItems();
            UpdateTargetHeading();
            Rect bounds = layout.contentRect;
            UpdateLayout(bounds.width, bounds.height);
        }

        private void RestoreTargetSelection() =>
            targetList.SetSelectionWithoutNotify(selectedTargetRow >= 0 ? new[] { selectedTargetRow } : Array.Empty<int>());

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

        private int CompareTargets(GameObject left, GameObject right)
        {
            var leftGroup = targetGroups[left];
            var rightGroup = targetGroups[right];
            int groupOrder = string.CompareOrdinal(leftGroup.Path, rightGroup.Path);
            if (groupOrder == 0)
                groupOrder = leftGroup.Scene.GetHashCode().CompareTo(rightGroup.Scene.GetHashCode());
            if (groupOrder == 0 && leftGroup.Parent != rightGroup.Parent)
                groupOrder = (leftGroup.Parent?.GetHashCode() ?? 0).CompareTo(rightGroup.Parent?.GetHashCode() ?? 0);
            if (groupOrder != 0)
                return groupOrder;
            int order = string.Compare(left.name, right.name, StringComparison.OrdinalIgnoreCase);
            return order != 0 ? order : string.CompareOrdinal(targetPaths[left], targetPaths[right]);
        }

        private static string GetHierarchyPath(GameObject value)
        {
            string path = value.name;
            for (Transform parent = value.transform.parent; parent != null; parent = parent.parent)
                path = $"{parent.name}/{path}";
            return $"{value.scene.name}/{path}";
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
                button.style.borderBottomColor = selected ? new StyleColor(new Color(0.27f, 0.56f, 0.85f)) : Color.clear;
                button.style.unityFontStyleAndWeight = selected ? FontStyle.Bold : FontStyle.Normal;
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
