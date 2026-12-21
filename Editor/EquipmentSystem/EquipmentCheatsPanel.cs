using System;
using System.Collections.Generic;
using PJDev.DevelopKit.Framework.EquipmentSystem.Runtime;
using PJDev.DevelopKit.Framework.InventorySystem.Runtime;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors
{
    internal sealed class EquipmentCheatsPanel : VisualElement
    {
        private readonly List<int> sourceSlots = new();
        private readonly List<string> sourceNames = new();
        private readonly List<string> slotNames = new();
        private readonly PopupField<string> source = new("Inventory Slot");
        private readonly PopupField<string> slot = new("Equipment Slot");
        private readonly Label state = new() { style = { opacity = 0.75f, whiteSpace = WhiteSpace.Normal } };
        private readonly VisualElement fields = new();
        private readonly Button equip;
        private readonly Button unequip;
        private ObjectEquipmentSystem equipment;

        internal EquipmentCheatsPanel(Action<string, Func<InventoryChangeResult>> run)
        {
            Add(state);
            fields.Add(slot);
            fields.Add(source);

            var actions = GameplayCheatsWindow.CreateRow();
            equip = new Button(() => run("Equip", () =>
                equipment.TryEquipFromInventory(sourceSlots[source.index], slot.index))) { text = "Equip" };
            unequip = new Button(() => run("Unequip", () =>
                equipment.TryUnequipToFirstInventorySlot(slot.index))) { text = "Unequip" };
            actions.Add(GameplayCheatsWindow.StyleAction(equip, primary: true));
            actions.Add(GameplayCheatsWindow.StyleAction(unequip));
            fields.Add(actions);
            Add(fields);
            source.RegisterValueChangedCallback(_ => UpdateActions());
            slot.RegisterValueChangedCallback(_ => UpdateActions());
        }

        internal void Bind(ObjectEquipmentSystem target)
        {
            equipment = target;
            RefreshSlots();
        }

        internal void RefreshSlots()
        {
            int selectedSource = source.index >= 0 && source.index < sourceSlots.Count ? sourceSlots[source.index] : -1;
            int selectedSlot = slot.index;
            sourceSlots.Clear();
            sourceNames.Clear();
            slotNames.Clear();
            ObjectInventorySystem inventory = equipment != null ? equipment.Inventory : null;
            if (equipment != null && equipment.IsInitialized && inventory != null && inventory.IsInitialized)
            {
                IItemCatalog catalog = inventory.Group.ItemDatabase as IItemCatalog;
                for (int i = 0; i < inventory.SlotCount; i++)
                {
                    if (!inventory.TryGetSlot(i, out InventorySlot entry) || entry.IsEmpty)
                        continue;

                    sourceSlots.Add(i);
                    sourceNames.Add($"{i + 1}. {DescribeItem(entry, catalog)}");
                }

                IReadOnlyEquipment equipped = equipment.ReadOnlyEquipment;
                for (int i = 0; i < equipped.SlotCount; i++)
                {
                    string category = equipment.Setup.TryGetSlotCategory(i, out string name) ? name : "Slot";
                    string item = equipped.TryGetEquippedSlot(i, out InventorySlot entry) && !entry.IsEmpty
                        ? DescribeItem(entry, catalog) : "Empty";
                    slotNames.Add($"{i + 1}. {category}: {item}");
                }
            }

            int sourceIndex = sourceSlots.IndexOf(selectedSource);
            SetChoices(source, sourceNames, sourceIndex, "No items in Inventory");
            SetChoices(slot, slotNames, selectedSlot, "No equipment slots");
            bool ready = equipment != null && equipment.IsInitialized && inventory != null && inventory.IsInitialized;
            state.text = ready ? string.Empty : equipment != null
                ? equipment.InitializationError ?? (equipment.IsInitialized
                    ? "Inventory is no longer initialized."
                    : "Equipment has not been initialized. Check its Equipment Setup.")
                : "No Equipment system found.";
            state.style.display = ready ? DisplayStyle.None : DisplayStyle.Flex;
            fields.style.display = ready ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateActions();
        }

        private static void SetChoices(PopupField<string> field, List<string> options, int index, string empty)
        {
            bool hasOptions = options.Count > 0;
            if (!hasOptions)
                options.Add(empty);
            field.choices = options;
            field.SetValueWithoutNotify(options[index >= 0 && index < options.Count ? index : 0]);
            field.SetEnabled(hasOptions);
        }

        private static string DescribeItem(InventorySlot entry, IItemCatalog catalog)
        {
            ItemStack item = entry.Stack;
            return $"{InventoryCheatsPanel.GetItemName(catalog, item.ItemId)} x{item.Count}";
        }

        private void UpdateActions()
        {
            bool ready = equipment != null && equipment.IsInitialized && equipment.Inventory != null &&
                         equipment.Inventory.IsInitialized && slot.enabledSelf && slot.index >= 0;
            equip.SetEnabled(ready && source.index >= 0 && source.index < sourceSlots.Count);
            unequip.SetEnabled(ready && equipment.ReadOnlyEquipment.IsEquipped(slot.index));
        }
    }
}
