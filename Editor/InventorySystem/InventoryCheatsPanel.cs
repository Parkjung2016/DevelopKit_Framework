using System;
using System.Collections.Generic;
using PJDev.DevelopKit.Framework.InventorySystem.Runtime;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors
{
    internal sealed class InventoryCheatsPanel : VisualElement
    {
        private readonly List<(int Id, string Name)> items = new();
        private readonly List<(int Id, string Name)> matches = new();
        private readonly List<string> containerIds = new();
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
            Add(search);
            list = new ListView
            {
                itemsSource = matches,
                fixedItemHeight = 23f,
                style = { height = 114f },
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                makeItem = () => new Label { style = { overflow = Overflow.Hidden,
                    textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap } },
                bindItem = (row, index) =>
                {
                    var item = matches[index];
                    var label = (Label)row;
                    label.text = label.tooltip = $"{item.Name}  [{item.Id}]";
                }
            };
            list.selectedIndicesChanged += _ =>
            {
                int index = list.selectedIndex;
                if (index >= 0 && index < matches.Count)
                    itemId.value = matches[index].Id;
            };
            Add(list);
            Add(countLabel);
            Add(destination);
            var actions = GameplayCheatsWindow.CreateRow();
            GameplayCheatsWindow.AddField(actions, itemId, 98, 44);
            GameplayCheatsWindow.AddField(actions, amount, 98, 50);
            add = new Button(() => run("Add item", () =>
                inventory.TryAddItemToContainer(destination.value, itemId.value, amount.value)))
                { text = "Add Item", style = { minHeight = 22 } };
            actions.Add(add);
            Add(actions);
            search.RegisterValueChangedCallback(_ => Filter());
            itemId.RegisterValueChangedCallback(_ => UpdateAction());
            amount.RegisterValueChangedCallback(_ => UpdateAction());
        }

        internal void Bind(ObjectInventorySystem target, string equipmentContainerId)
        {
            inventory = target;
            items.Clear();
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
