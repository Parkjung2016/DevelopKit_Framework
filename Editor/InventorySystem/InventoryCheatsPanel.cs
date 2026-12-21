using System;
using System.Collections.Generic;
using PJDev.DevelopKit.Framework.InventorySystem.Runtime;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors
{
    internal sealed class InventoryCheatsPanel : VisualElement
    {
        private readonly List<(int Id, string Name)> items = new();
        private readonly List<(int Id, string Name)> matches = new();
        private readonly List<string> containerIds = new();
        private readonly Dictionary<int, long> ownedCounts = new();
        private readonly List<(int Id, string Name, long Count)> ownedItems = new();
        private readonly Label ownedSummary = new() { style = { opacity = 0.75f, whiteSpace = WhiteSpace.Normal } };
        private readonly ListView ownedList;
        private readonly IntegerField removeAmount = new("Amount") { value = 1 };
        private readonly Button remove;
        private readonly Button removeAll;
        private readonly Dictionary<int, Sprite> icons = new();
        private readonly ToolbarSearchField search = new() { tooltip = "Search items by name or ID" };
        private readonly IntegerField itemId = new("Item ID") { value = 1 };
        private readonly IntegerField amount = new("Amount") { value = 1 };
        private readonly PopupField<string> destination = new("Container");
        private readonly ListView list;
        private readonly Button add;
        private readonly Label countLabel = new() { style = { opacity = 0.75f, whiteSpace = WhiteSpace.Normal } };
        private ObjectInventorySystem inventory;

        internal InventoryCheatsPanel(Action<string, Func<InventoryChangeResult>> run)
        {
            Add(destination);
            Add(new Label("Owned Items") { style = { unityFontStyleAndWeight = UnityEngine.FontStyle.Bold } });
            ownedList = new ListView
            {
                itemsSource = ownedItems,
                selectionType = SelectionType.Single,
                fixedItemHeight = 22f,
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                makeItem = MakeItemRow,
                bindItem = (row, index) =>
                {
                    var item = ownedItems[index];
                    BindItemRow(row, item.Id, item.Name, $"x{item.Count}");
                }
            };
            ownedList.AddToClassList("cheats-list");
            Add(ownedList);
            Add(ownedSummary);
            var removal = GameplayCheatsWindow.CreateRow();
            GameplayCheatsWindow.AddField(removal, removeAmount, 98, 50);
            remove = new Button(() => run("Remove item", () => RemoveSelected(all: false))) { text = "Remove" };
            removeAll = new Button(() => run("Remove all", () => RemoveSelected(all: true)))
                { text = "Remove All", tooltip = "Remove this item from the selected container only" };
            GameplayCheatsWindow.StyleAction(remove);
            GameplayCheatsWindow.StyleAction(removeAll, destructive: true);
            removal.Add(remove);
            removal.Add(removeAll);
            Add(removal);
            ownedList.selectedIndicesChanged += _ => UpdateRemoval();
            removeAmount.RegisterValueChangedCallback(_ => UpdateRemoval());
            Add(new Label("Add Items") { style = { marginTop = 8, unityFontStyleAndWeight = UnityEngine.FontStyle.Bold } });
            Add(search);
            list = new ListView
            {
                itemsSource = matches,
                fixedItemHeight = 23f,
                style = { height = 114f },
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                makeItem = MakeItemRow,
                bindItem = (row, index) =>
                {
                    var item = matches[index];
                    BindItemRow(row, item.Id, item.Name, $"#{item.Id}");
                }
            };
            list.selectedIndicesChanged += _ =>
            {
                int index = list.selectedIndex;
                if (index >= 0 && index < matches.Count)
                    itemId.value = matches[index].Id;
            };
            list.AddToClassList("cheats-list");
            Add(list);
            Add(countLabel);
            var actions = GameplayCheatsWindow.CreateRow();
            GameplayCheatsWindow.AddField(actions, itemId, 98, 44);
            GameplayCheatsWindow.AddField(actions, amount, 98, 50);
            add = new Button(() => run("Add item", () =>
                inventory.TryAddItemToContainer(destination.value, itemId.value, amount.value)))
                { text = "Add Item", style = { minHeight = 22 } };
            actions.Add(GameplayCheatsWindow.StyleAction(add, primary: true));
            Add(actions);
            search.RegisterValueChangedCallback(_ => Filter());
            itemId.RegisterValueChangedCallback(_ => UpdateAction());
            amount.RegisterValueChangedCallback(_ => UpdateAction());
            destination.RegisterValueChangedCallback(_ =>
            {
                ownedList.ClearSelection();
                RefreshOwnedItems();
            });
        }

        internal void Bind(ObjectInventorySystem target, string equipmentContainerId)
        {
            ownedList.ClearSelection();
            inventory = target;
            items.Clear();
            icons.Clear();
            containerIds.Clear();
            int defaultContainer = 0;
            if (target != null && target.IsInitialized)
            {
                if (target.Group.ItemDatabase is IItemCatalog catalog)
                {
                    foreach (int id in catalog.ItemIds)
                        items.Add((id, GetItemName(catalog, id)));
                    items.Sort((left, right) =>
                    {
                        int order = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
                        return order != 0 ? order : left.Id.CompareTo(right.Id);
                    });
                }

                var containers = target.Group.Containers;
                for (int i = 0; i < containers.Count; i++)
                {
                    string id = containers[i].ContainerId;
                    if (id == equipmentContainerId || containers[i].Kind == ContainerKind.Equipment)
                        continue;

                    if (containers[i] == target.Container)
                        defaultContainer = containerIds.Count;
                    containerIds.Add(id);
                }
            }

            bool hasContainer = containerIds.Count > 0;
            if (!hasContainer)
                containerIds.Add("No inventory containers");
            destination.choices = containerIds;
            destination.SetValueWithoutNotify(containerIds[defaultContainer]);
            destination.SetEnabled(hasContainer);
            destination.style.display = containerIds.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            Filter();
            UpdateAction();
            RefreshOwnedItems();
        }

        internal void RefreshOwnedItems()
        {
            int selectedId = TryGetSelected(out var selected) ? selected.Id : 0;
            ownedCounts.Clear();
            ownedItems.Clear();
            InventoryContainer container = null;
            bool available = inventory != null && inventory.IsInitialized && destination.enabledSelf &&
                inventory.Group.TryGetContainer(destination.value, out container);
            if (available)
            {
                for (int i = 0; i < container.SlotCount; i++)
                {
                    if (!container.TryGetSlot(i, out InventorySlot slot) || slot.IsEmpty)
                        continue;

                    ItemStack stack = slot.Stack;
                    ownedCounts.TryGetValue(stack.ItemId, out long count);
                    ownedCounts[stack.ItemId] = count + stack.Count;
                }

                IItemCatalog catalog = inventory.Group.ItemDatabase as IItemCatalog;
                foreach (var pair in ownedCounts)
                    ownedItems.Add((pair.Key, GetItemName(catalog, pair.Key), pair.Value));
                ownedItems.Sort((left, right) =>
                {
                    int order = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
                    return order != 0 ? order : left.Id.CompareTo(right.Id);
                });
            }

            int selectedIndex = selectedId > 0 ? ownedItems.FindIndex(item => item.Id == selectedId) : -1;
            ownedList.SetSelectionWithoutNotify(selectedIndex >= 0 ? new[] { selectedIndex } : Array.Empty<int>());
            bool hasIcons = false;
            foreach (var item in ownedItems)
                if (GetIcon(item.Id) != null) { hasIcons = true; break; }
            SizeList(ownedList, ownedItems.Count, hasIcons, 6);
            ownedList.style.display = ownedItems.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            ownedSummary.text = !available ? "No inventory available" : ownedItems.Count == 0 ? "Empty" : $"{ownedItems.Count} item types";
            ownedList.RefreshItems();
            UpdateRemoval();
        }

        private bool TryGetSelected(out (int Id, string Name, long Count) item)
        {
            int index = ownedList.selectedIndex;
            item = index >= 0 && index < ownedItems.Count ? ownedItems[index] : default;
            return item.Count > 0;
        }

        private void UpdateRemoval()
        {
            bool selected = TryGetSelected(out var item);
            removeAmount.SetEnabled(selected);
            remove.SetEnabled(selected && removeAmount.value > 0 && removeAmount.value <= item.Count);
            removeAll.SetEnabled(selected && item.Count <= int.MaxValue);
        }

        private InventoryChangeResult RemoveSelected(bool all)
        {
            if (!TryGetSelected(out var item) || inventory == null || !destination.enabledSelf)
                throw new InvalidOperationException("Select an owned item first.");
            return inventory.TryRemoveItemFromContainer(destination.value, item.Id, all ? checked((int)item.Count) : removeAmount.value);
        }

        private Sprite GetIcon(int id)
        {
            if (icons.TryGetValue(id, out Sprite icon))
                return icon;
            if (inventory != null && inventory.IsInitialized && inventory.Group.ItemDatabase is ItemDatabaseSO database &&
                database.TryGetItem(id, out ItemDefinitionSO item) && item != null)
                icon = item.Icon;
            icons[id] = icon;
            return icon;
        }

        private static VisualElement MakeItemRow()
        {
            var row = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row,
                alignItems = Align.Center, paddingLeft = 5, paddingRight = 5 } };
            var content = new VisualElement { style = { flexGrow = 1, minWidth = 0, justifyContent = Justify.Center } };
            content.Add(new Image { scaleMode = ScaleMode.ScaleToFit, style = { width = 24, height = 24 } });
            content.Add(new Label { style = { overflow = Overflow.Hidden,
                textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap } });
            row.Add(content);
            row.Add(new Label { style = { flexShrink = 0, opacity = 0.78f, marginLeft = 6 } });
            return row;
        }

        private void BindItemRow(VisualElement row, int id, string name, string detail)
        {
            var icon = (Image)row[0][0];
            icon.sprite = GetIcon(id);
            icon.style.display = icon.sprite != null ? DisplayStyle.Flex : DisplayStyle.None;
            ((Label)row[0][1]).text = name;
            ((Label)row[1]).text = detail;
            row.tooltip = $"{name} [{id}]";
        }

        private static void SizeList(ListView view, int count, bool hasIcons, int visibleRows)
        {
            int rowHeight = hasIcons ? 46 : 22;
            view.fixedItemHeight = rowHeight;
            view.style.height = Math.Min(count, hasIcons ? 4 : visibleRows) * rowHeight;
        }

        private void Filter()
        {
            string query = search.value?.Trim() ?? string.Empty;
            bool isId = int.TryParse(query, out int id);
            list.ClearSelection();
            matches.Clear();
            foreach (var item in items)
            {
                if (query.Length == 0 || (isId && item.Id == id) ||
                    item.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    matches.Add(item);
            }

            countLabel.text = inventory == null ? "No Inventory selected"
                : !inventory.IsInitialized ? "Inventory not initialized"
                : !destination.enabledSelf ? "No inventory containers available."
                : items.Count == 0 ? "No catalog entries. Enter an item ID."
                : matches.Count == 0 ? "No matching items"
                : $"{matches.Count} / {items.Count} items";
            list.style.display = matches.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            bool hasIcons = false;
            foreach (var item in matches)
                if (GetIcon(item.Id) != null) { hasIcons = true; break; }
            SizeList(list, matches.Count, hasIcons, 5);
            list.RefreshItems();
        }

        private void UpdateAction() =>
            add.SetEnabled(inventory != null && inventory.IsInitialized && destination.enabledSelf &&
                           itemId.value > 0 && amount.value > 0);

        internal static string GetItemName(IItemCatalog catalog, int id) =>
            catalog != null && catalog.TryGetEntry(id, out ItemCatalogEntry entry) && !string.IsNullOrEmpty(entry.DisplayName)
                ? entry.DisplayName : $"Item {id}";
    }
}
