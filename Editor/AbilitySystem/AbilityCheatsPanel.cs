using System;
using System.Collections.Generic;
using PJDev.DevelopKit.Framework.AbilitySystem.Runtime;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors
{
    internal sealed class AbilityCheatsPanel : VisualElement
    {
        private readonly List<AbilitySO> abilities = new();
        private readonly List<AbilitySO> buffer = new();
        private readonly List<bool> active = new();
        private readonly ObjectField asset = new()
        {
            objectType = typeof(AbilitySO),
            allowSceneObjects = false
        };
        private readonly Label summary = new() { style = { whiteSpace = WhiteSpace.Normal } };
        private readonly ListView list;
        private readonly Button register;
        private readonly Button remove;
        private readonly Button activate;
        private readonly Button end;
        private ObjectAbilitySystem target;
        private bool wasReady;
        private bool hadTarget;
        private bool needsRefresh = true;

        internal AbilityCheatsPanel(Action<string, Func<bool>> run)
        {
            var addRow = GameplayCheatsWindow.CreateRow();
            asset.style.flexGrow = 1;
            asset.style.minWidth = 120;
            asset.tooltip = "Ability asset to register";
            addRow.Add(asset);
            register = new Button(() => run("Register Ability", () => IsReady &&
                asset.value is AbilitySO definition && target.TryGiveAbility(definition))) { text = "Register" };
            addRow.Add(GameplayCheatsWindow.StyleAction(register, primary: true));
            Add(addRow);
            Add(summary);

            list = new ListView
            {
                itemsSource = abilities,
                fixedItemHeight = 34f,
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                style = { height = 172f },
                makeItem = MakeRow,
                bindItem = BindRow
            };
            list.selectedIndicesChanged += _ => UpdateActions();
            list.AddToClassList("cheats-list");
            Add(list);

            var actions = GameplayCheatsWindow.CreateRow();
            activate = new Button(() => run("Activate Ability", () =>
                TryGetSelected(out AbilitySO ability) && target.TryActivateAbility(ability))) { text = "Activate" };
            end = new Button(() => run("End Ability", () =>
                TryGetSelected(out AbilitySO ability) && target.EndAbility(ability))) { text = "End" };
            remove = new Button(() => run("Remove Ability", () =>
                TryGetSelected(out AbilitySO ability) && target.TryRemoveAbility(ability))) { text = "Remove" };
            actions.Add(GameplayCheatsWindow.StyleAction(activate, primary: true));
            actions.Add(GameplayCheatsWindow.StyleAction(end));
            actions.Add(GameplayCheatsWindow.StyleAction(remove, destructive: true));
            Add(actions);
            asset.RegisterValueChangedCallback(_ => UpdateActions());
        }

        internal void Bind(ObjectAbilitySystem system)
        {
            if (!ReferenceEquals(target, system))
                list.ClearSelection();

            target = system;
            needsRefresh = true;
            RefreshAbilities();
        }

        internal void RefreshAbilities()
        {
            bool ready = IsReady;
            if (ready)
                target.CopyAbilitiesTo(buffer);
            else
                buffer.Clear();

            bool changed = buffer.Count != abilities.Count;
            int activeCount = 0;
            for (int i = 0; i < buffer.Count; i++)
            {
                bool isActive = buffer[i].IsActive;
                if (isActive)
                    activeCount++;
                if (!changed && (!ReferenceEquals(buffer[i], abilities[i]) || active[i] != isActive))
                    changed = true;
            }

            if (changed)
            {
                AbilitySO selected = list.selectedItem as AbilitySO;
                list.ClearSelection();
                abilities.Clear();
                abilities.AddRange(buffer);
                active.Clear();
                foreach (AbilitySO ability in abilities)
                    active.Add(ability.IsActive);

                list.RefreshItems();
                int index = selected != null ? abilities.IndexOf(selected) : -1;
                if (index >= 0)
                    list.SetSelectionWithoutNotify(new[] { index });
            }

            bool hasTarget = target != null;
            if (!changed && !needsRefresh && ready == wasReady && hasTarget == hadTarget)
                return;

            needsRefresh = false;
            wasReady = ready;
            hadTarget = hasTarget;
            summary.text = !hasTarget ? "No Ability System selected"
                : !ready ? "Ability System not initialized"
                : $"{abilities.Count} registered / {activeCount} active";
            list.style.display = abilities.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateActions();
        }

        private bool IsReady => target != null && target.IsInitialized;

        private bool TryGetSelected(out AbilitySO ability)
        {
            ability = list.selectedItem as AbilitySO;
            return IsReady && ability != null &&
                target.TryGetAbility(ability.AbilityTag, out AbilitySO registered) && ReferenceEquals(registered, ability);
        }

        private void UpdateActions()
        {
            AbilitySO definition = asset.value as AbilitySO;
            register.SetEnabled(IsReady && definition != null && definition.AbilityTag.IsValid && !target.HasAbility(definition));
            bool selected = TryGetSelected(out AbilitySO ability);
            activate.SetEnabled(selected && !ability.IsActive);
            end.SetEnabled(selected && ability.IsActive);
            remove.SetEnabled(selected);
        }

        private static VisualElement MakeRow()
        {
            var row = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row,
                alignItems = Align.Center, paddingLeft = 6, paddingRight = 6 } };
            var details = new VisualElement { style = { flexGrow = 1, minWidth = 0 } };
            details.Add(new Label { name = "ability-name", style = { overflow = Overflow.Hidden,
                textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap } });
            details.Add(new Label { name = "ability-tag", style = { opacity = 0.7f, fontSize = 10,
                overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap } });
            row.Add(details);
            row.Add(new Label { name = "ability-state", style = { flexShrink = 0, marginLeft = 5 } });
            return row;
        }

        private void BindRow(VisualElement row, int index)
        {
            AbilitySO ability = abilities[index];
            row.Q<Label>("ability-name").text = ability.name;
            row.Q<Label>("ability-tag").text = ability.AbilityTag.Name;
            row.tooltip = ability.AbilityTag.Name;
            Label state = row.Q<Label>("ability-state");
            state.text = active[index] ? "Active" : "Idle";
            state.style.color = active[index] ? new StyleColor(new Color(0.28f, 0.66f, 0.42f)) : StyleKeyword.Null;
        }
    }
}
