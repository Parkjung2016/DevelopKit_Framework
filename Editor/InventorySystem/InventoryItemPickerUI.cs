using System;
using System.Collections.Generic;
using PJDev.DevelopKit.Framework.InventorySystem.Runtime;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors.InventorySystem
{
    internal sealed class InventoryItemPickerSession
    {
        public const string CostsKey = "Costs";
        public const string RewardsKey = "Rewards";
        public const string EntriesKey = "Entries";

        public string ActiveArray { get; private set; } = CostsKey;
        public int ActiveRowIndex { get; private set; } = -1;
        public bool ToggleMode
        {
            get => ToggleSelection.Count > 0;
            set
            {
                if (!value)
                    ClearToggleSelection();
            }
        }

        public string Search { get; set; } = string.Empty;
        public HashSet<int> ToggleSelection { get; } = new();

        public void SetActiveSlot(string arrayKey, int rowIndex)
        {
            ActiveArray = arrayKey;
            ActiveRowIndex = rowIndex;
        }

        public void ClearActiveSlot()
        {
            ActiveRowIndex = -1;
        }

        public void ToggleItem(int itemId)
        {
            if (!ToggleSelection.Add(itemId))
                ToggleSelection.Remove(itemId);
        }

        public void ClearToggleSelection() => ToggleSelection.Clear();

        public void ResetForNewTarget()
        {
            ClearActiveSlot();
            ClearToggleSelection();
        }
    }

    internal sealed class InventoryDetailRefreshBinding
    {
        public ScrollView DetailScroll;
        public Action RefreshPickerVisuals;
        public Action RefreshPickerGrid;
        public Action RefreshCosts;
        public Action RefreshRewards;
        public Action RefreshEntries;
        public Action RefreshDetailChrome;

        public void RefreshStructure()
        {
            InventoryEditorUIFactory.RunPreserveScroll(DetailScroll, () =>
            {
                RefreshDetailChrome?.Invoke();
                RefreshPickerVisuals?.Invoke();
                RefreshCosts?.Invoke();
                RefreshRewards?.Invoke();
                RefreshEntries?.Invoke();
            });
        }

        public void RefreshActiveRecipeArray(string arrayKey)
        {
            InventoryEditorUIFactory.RunPreserveScroll(DetailScroll, () =>
            {
                if (arrayKey == InventoryItemPickerSession.RewardsKey)
                    RefreshRewards?.Invoke();
                else
                    RefreshCosts?.Invoke();
            });
        }

        public void RefreshLootEntries()
        {
            InventoryEditorUIFactory.RunPreserveScroll(DetailScroll, () =>
            {
                RefreshEntries?.Invoke();
            });
        }

        public void RefreshPickerOnly()
        {
            InventoryEditorUIFactory.RunPreserveScroll(DetailScroll, RefreshPickerGrid);
        }
    }

    internal static class InventoryItemPickerUI
    {
        public const string DragItemKey = "InventoryEditor.DragItem";
        public const string DragItemsKey = "InventoryEditor.DragItems";

        public sealed class Options
        {
            public ItemDatabaseSO ItemDatabase;
            public InventoryItemPickerSession Session;
            public Action<ItemDefinitionSO> OnItemClicked;
            public Action OnRefreshPicker;
            public Action OnToggleSelectionChanged;
            public string[] AssignTargets = { InventoryItemPickerSession.CostsKey, InventoryItemPickerSession.RewardsKey };
        }

        public sealed class PickerUIHandle
        {
            public VisualElement Root;
            public Options Options;
            public VisualElement ToolbarHost;
            public VisualElement GridHost;

            public void RebuildGrid()
            {
                if (GridHost != null)
                    InventoryItemPickerUI.RebuildGrid(GridHost, Options);
            }

            public void RebuildToolbar() =>
                InventoryItemPickerUI.BuildToolbar(ToolbarHost, Options, RebuildPickerVisuals);

            public void RebuildPickerVisuals()
            {
                RebuildToolbar();
                RebuildGrid();
            }
        }

        public static PickerUIHandle BuildPicker(Options options)
        {
            var handle = new PickerUIHandle { Options = options };
            var section = InventoryEditorUIFactory.CreateSection("Item Palette");
            handle.Root = section;

            if (options.ItemDatabase == null)
            {
                section.Add(new HelpBox(
                    "Item Database가 연결되면 아이템을 클릭/드래그로 Costs·Rewards에 넣을 수 있습니다.",
                    HelpBoxMessageType.Info));
                return handle;
            }

            options.ItemDatabase.RebuildCache();

            section.Add(new Label("슬롯 클릭 → 아이템 클릭 | 아이템 드래그 → 슬롯 | Multi-select로 여러 개 한 번에 추가")
            {
                style = { opacity = 0.75f, marginBottom = 6, whiteSpace = WhiteSpace.Normal }
            });

            string assignHint = options.AssignTargets != null && options.AssignTargets.Length > 0
                ? string.Join(" / ", options.AssignTargets)
                : "Entries";
            section.Add(new Label($"대상: {assignHint}")
            {
                style = { opacity = 0.6f, marginBottom = 4, fontSize = 10 }
            });

            handle.ToolbarHost = new VisualElement();
            handle.ToolbarHost.style.flexDirection = FlexDirection.Row;
            handle.ToolbarHost.style.flexWrap = Wrap.Wrap;
            handle.ToolbarHost.style.alignItems = Align.Center;
            handle.ToolbarHost.style.marginBottom = 6;
            section.Add(handle.ToolbarHost);

            handle.GridHost = new VisualElement { name = "item-picker-grid" };
            handle.GridHost.AddToClassList(InventoryEditorStyles.PaletteGridClass);
            handle.GridHost.style.flexDirection = FlexDirection.Row;
            handle.GridHost.style.flexWrap = Wrap.Wrap;
            section.Add(handle.GridHost);

            handle.RebuildPickerVisuals();
            return handle;
        }

        public static VisualElement Build(Options options) => BuildPicker(options).Root;

        private static void BuildToolbar(VisualElement toolbar, Options options, Action rebuildPickerVisuals)
        {
            toolbar.Clear();

            toolbar.Add(InventoryEditorUIFactory.CreateSearchField("Search items", value =>
            {
                options.Session.Search = value;
                options.OnRefreshPicker?.Invoke();
            }));

            toolbar.Add(new Label("Shift+클릭: 다중 선택")
            {
                style =
                {
                    fontSize = 11,
                    opacity = 0.72f,
                    marginLeft = 6,
                    alignSelf = Align.Center
                }
            });

            if (options.Session.ToggleSelection.Count > 0)
            {
                for (int i = 0; i < options.AssignTargets.Length; i++)
                {
                    string target = options.AssignTargets[i];
                    toolbar.Add(InventoryEditorUIFactory.CreateToolbarButton(
                        $"→ {target} ({options.Session.ToggleSelection.Count})",
                        () =>
                        {
                            BulkAssignFromToggle(options, target);
                            rebuildPickerVisuals?.Invoke();
                        }));
                }

                toolbar.Add(InventoryEditorUIFactory.CreateToolbarButton("Clear", () =>
                {
                    options.Session.ClearToggleSelection();
                    rebuildPickerVisuals?.Invoke();
                }));
            }
        }

        public static void RebuildGrid(VisualElement grid, Options options)
        {
            grid.Clear();
            ItemDefinitionSO[] items = options.ItemDatabase.Items ?? Array.Empty<ItemDefinitionSO>();
            string query = options.Session.Search?.Trim() ?? string.Empty;

            for (int i = 0; i < items.Length; i++)
            {
                ItemDefinitionSO item = items[i];
                if (item == null || item.ItemId <= 0)
                    continue;

                if (!MatchesItemSearch(item, query))
                    continue;

                grid.Add(CreateItemChip(item, options));
            }

            if (grid.childCount == 0)
            {
                grid.Add(new Label("표시할 아이템이 없습니다. Items 탭에서 Item Database를 채워 주세요.")
                {
                    style = { opacity = 0.7f, whiteSpace = WhiteSpace.Normal }
                });
            }
        }

        private static VisualElement CreateItemChip(ItemDefinitionSO item, Options options)
        {
            var chip = InventoryEditorVisuals.CreatePaletteBlock(item, item.ItemId);
            chip.AddToClassList(InventoryEditorStyles.ItemChipClass);
            chip.tooltip = $"{item.DisplayName}\nID {item.ItemId}\n{item.ItemType}\nShift+클릭: 다중 선택 토글";

            bool toggled = options.Session.ToggleSelection.Contains(item.ItemId);
            chip.EnableInClassList(InventoryEditorStyles.ItemChipSelectedClass, toggled);
            chip.EnableInClassList(InventoryEditorStyles.ItemChipHoverClass, false);

            chip.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.shiftKey)
                {
                    options.Session.ToggleItem(item.ItemId);
                    RefreshChipVisualState(chip, options, item.ItemId, hovered: true);
                    options.OnToggleSelectionChanged?.Invoke();
                    evt.StopPropagation();
                    return;
                }

                if (options.Session.ToggleSelection.Count > 0)
                {
                    options.Session.ClearToggleSelection();
                    options.OnToggleSelectionChanged?.Invoke();
                }

                options.OnItemClicked?.Invoke(item);
                evt.StopPropagation();
            });

            SetupDragSource(chip, item, options);
            SetupChipPointerFeedback(chip, options, item.ItemId);
            return chip;
        }

        private static void SetupChipPointerFeedback(VisualElement chip, Options options, int itemId)
        {
            chip.RegisterCallback<PointerEnterEvent>(_ => RefreshChipVisualState(chip, options, itemId, hovered: true));
            chip.RegisterCallback<PointerLeaveEvent>(_ => RefreshChipVisualState(chip, options, itemId, hovered: false));
        }

        private static void RefreshChipVisualState(VisualElement chip, Options options, int itemId, bool hovered)
        {
            bool selected = options.Session.ToggleSelection.Contains(itemId);
            chip.EnableInClassList(InventoryEditorStyles.ItemChipSelectedClass, selected);
            chip.EnableInClassList(InventoryEditorStyles.ItemChipHoverClass, hovered && !selected);
        }

        public static void SetupDragSource(VisualElement source, ItemDefinitionSO item, Options options)
        {
            var dragState = new DragState();

            source.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0)
                    return;

                dragState.Start = (Vector2)evt.position;
                dragState.Dragging = false;
                source.CapturePointer(evt.pointerId);
            });

            source.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!source.HasPointerCapture(evt.pointerId))
                    return;

                Vector2 delta = (Vector2)evt.position - dragState.Start;
                if (dragState.Dragging || delta.magnitude < 6f)
                    return;

                dragState.Dragging = true;
                List<ItemDefinitionSO> itemsToDrag = ResolveDragItems(item, options);
                if (itemsToDrag.Count == 0)
                    return;

                DragAndDrop.PrepareStartDrag();
                DragAndDrop.SetGenericData(DragItemsKey, itemsToDrag);
                DragAndDrop.SetGenericData(DragItemKey, itemsToDrag[0]);
                DragAndDrop.objectReferences = itemsToDrag.ToArray();

                string label = itemsToDrag.Count == 1
                    ? itemsToDrag[0].DisplayName ?? itemsToDrag[0].name
                    : $"{itemsToDrag[0].DisplayName ?? itemsToDrag[0].name} +{itemsToDrag.Count - 1}";

                DragAndDrop.StartDrag(label);
                source.ReleasePointer(evt.pointerId);
            });

            source.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (source.HasPointerCapture(evt.pointerId))
                    source.ReleasePointer(evt.pointerId);
            });
        }

        private static List<ItemDefinitionSO> ResolveDragItems(ItemDefinitionSO item, Options options)
        {
            var items = new List<ItemDefinitionSO>();
            if (item == null)
                return items;

            InventoryItemPickerSession session = options?.Session;
            if (session != null &&
                session.ToggleSelection.Count > 0 &&
                session.ToggleSelection.Contains(item.ItemId))
            {
                foreach (int itemId in session.ToggleSelection)
                {
                    ItemDefinitionSO resolved = ResolveItem(options.ItemDatabase, itemId);
                    if (resolved != null)
                        items.Add(resolved);
                }
            }

            if (items.Count == 0)
                items.Add(item);

            return items;
        }

        private sealed class DragState
        {
            public Vector2 Start;
            public bool Dragging;
        }

        public static void RegisterDropTarget(VisualElement target, Action<ItemDefinitionSO> onDrop)
        {
            target.RegisterCallback<DragEnterEvent>(_ => HighlightDrop(target, true));
            target.RegisterCallback<DragLeaveEvent>(_ => HighlightDrop(target, false));

            target.RegisterCallback<DragUpdatedEvent>(evt =>
            {
                if (!TryGetDraggedItems(out _))
                    return;

                DragAndDrop.visualMode = DragAndDropVisualMode.Link;
                evt.StopPropagation();
            });

            target.RegisterCallback<DragPerformEvent>(evt =>
            {
                if (!TryGetDraggedItems(out IReadOnlyList<ItemDefinitionSO> items))
                    return;

                DragAndDrop.AcceptDrag();
                for (int i = 0; i < items.Count; i++)
                    onDrop?.Invoke(items[i]);

                HighlightDrop(target, false);
                evt.StopPropagation();
            });
        }

        public static bool TryGetDraggedItems(out IReadOnlyList<ItemDefinitionSO> items)
        {
            if (DragAndDrop.GetGenericData(DragItemsKey) is List<ItemDefinitionSO> list && list.Count > 0)
            {
                items = list;
                return true;
            }

            if (TryGetDraggedItem(out ItemDefinitionSO single))
            {
                items = new[] { single };
                return true;
            }

            items = Array.Empty<ItemDefinitionSO>();
            return false;
        }

        public static bool TryGetDraggedItem(out ItemDefinitionSO item)
        {
            item = DragAndDrop.GetGenericData(DragItemKey) as ItemDefinitionSO;
            if (item != null)
                return true;

            UnityEngine.Object[] refs = DragAndDrop.objectReferences;
            if (refs == null || refs.Length == 0)
                return false;

            item = refs[0] as ItemDefinitionSO;
            return item != null;
        }

        private static void HighlightDrop(VisualElement target, bool active) =>
            target.EnableInClassList(InventoryEditorStyles.DropTargetActiveClass, active);

        private static void BulkAssignFromToggle(Options options, string arrayKey)
        {
            if (options.Session.ToggleSelection.Count == 0)
                return;

            options.Session.SetActiveSlot(arrayKey, -1);
            foreach (int itemId in options.Session.ToggleSelection)
            {
                ItemDefinitionSO item = ResolveItem(options.ItemDatabase, itemId);
                if (item != null)
                    options.OnItemClicked?.Invoke(item);
            }

            options.Session.ClearToggleSelection();
            options.OnToggleSelectionChanged?.Invoke();
        }

        private static ItemDefinitionSO ResolveItem(ItemDatabaseSO database, int itemId)
        {
            if (database != null && database.TryGetItem(itemId, out ItemDefinitionSO item))
                return item;

            ItemDefinitionSO[] items = database?.Items ?? Array.Empty<ItemDefinitionSO>();
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] != null && items[i].ItemId == itemId)
                    return items[i];
            }

            return null;
        }

        private static bool MatchesItemSearch(ItemDefinitionSO item, string query)
        {
            if (string.IsNullOrEmpty(query))
                return true;

            if (item.ItemId.ToString().Contains(query))
                return true;

            if (!string.IsNullOrEmpty(item.DisplayName) &&
                item.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            return false;
        }
    }

}
