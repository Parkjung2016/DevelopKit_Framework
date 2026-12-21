using System;
using System.Collections.Generic;
using PJDev.DevelopKit.Framework.StatSystem.Runtime;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors
{
    internal sealed class StatCheatsPanel : VisualElement
    {
#if UNITY_6000_5_OR_NEWER
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        private static class CheatModifier
        {
            internal static readonly StatModifierKey Key = StatModifierKey.CreateRuntime();
        }

        private readonly List<Stat> stats = new();
        private readonly List<string> labels = new();
        private readonly PopupField<string> picker = new("Stat");
        private readonly Label current = new();
        private readonly Label totals = new();
        private readonly FloatField baseValue = new("Base");
        private readonly FloatField flat = new("Flat");
        private readonly FloatField percent = new("Percent (%)");
        private readonly Button remove;
        private readonly VisualElement fields = new();
        private ObjectStatSystem target;
        private Stat shown;
        private (float Current, float Base, float Flat, float Percent, int Count, float CheatFlat, float CheatPercent) snapshot;
        private bool baseDirty;
        private bool modifierDirty;
        private bool wasInitialized;

        internal StatCheatsPanel(Action<string, Action> run)
        {
            Add(picker);
            Add(current);
            fields.Add(totals);
            fields.Add(Heading("Base Value"));
            var baseRow = GameplayCheatsWindow.CreateRow();
            GameplayCheatsWindow.AddField(baseRow, baseValue, 110, 42);
            baseRow.Add(GameplayCheatsWindow.StyleAction(new Button(() => run("Base value", () =>
            {
                Stat stat = RequireStat();
                target.SetBaseValue(stat.Id, ReadFinite(baseValue));
                baseDirty = false;
                baseValue.SetValueWithoutNotify(stat.BaseValue);
            }))
                { text = "Set Base" }, primary: true));
            fields.Add(baseRow);
            fields.Add(Heading("Cheat Modifier"));
            var values = GameplayCheatsWindow.CreateRow();
            GameplayCheatsWindow.AddField(values, flat, 100, 42);
            GameplayCheatsWindow.AddField(values, percent, 125, 76);
            fields.Add(values);
            var actions = GameplayCheatsWindow.CreateRow();
            actions.Add(GameplayCheatsWindow.StyleAction(new Button(() => run("Cheat modifier", () =>
            {
                Stat stat = RequireStat();
                target.SetModifier(stat.Id, CheatModifier.Key, new StatModifier(ReadFinite(flat), ReadFinite(percent)));
                SyncModifierFields(stat);
            }))
                { text = "Set Modifier" }, primary: true));
            remove = new Button(() => run("Cheat modifier removal", () =>
            {
                Stat stat = RequireStat();
                target.RemoveModifiers(stat.Id, CheatModifier.Key);
                SyncModifierFields(stat);
            })) { text = "Clear Modifier", tooltip = "Remove only the modifier applied by this tool" };
            actions.Add(GameplayCheatsWindow.StyleAction(remove, destructive: true));
            actions.Add(GameplayCheatsWindow.StyleAction(
                new Button(ReloadValues) { text = "Reset Inputs", tooltip = "Discard edits and show the live values" }));
            fields.Add(actions);
            Add(fields);

            current.style.whiteSpace = WhiteSpace.Normal;
            current.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Bold;
            totals.style.whiteSpace = WhiteSpace.Normal;
            totals.style.opacity = 0.75f;
            picker.RegisterValueChangedCallback(_ => ReloadValues());
            baseValue.RegisterValueChangedCallback(_ => baseDirty = true);
            flat.RegisterValueChangedCallback(_ => modifierDirty = true);
            percent.RegisterValueChangedCallback(_ => modifierDirty = true);
        }

        internal void Bind(ObjectStatSystem system)
        {
            StatId previous = ReferenceEquals(target, system) && shown != null ? shown.Id : default;
            target = system;
            wasInitialized = system != null && system.IsInitialized;
            stats.Clear();
            labels.Clear();
            int selected = 0;
            if (wasInitialized)
            {
                foreach (Stat stat in system.Stats)
                    stats.Add(stat);
                stats.Sort((left, right) => string.CompareOrdinal(left.Id.Value, right.Id.Value));
                for (int i = 0; i < stats.Count; i++)
                {
                    Stat stat = stats[i];
                    labels.Add($"{stat.DisplayName} [{stat.Id}]");
                    if (stat.Id.Equals(previous))
                        selected = i;
                }
            }

            if (labels.Count == 0)
                labels.Add("No Stats");
            picker.choices = labels;
            picker.SetValueWithoutNotify(labels[selected]);
            picker.SetEnabled(stats.Count > 0);
            ReloadValues();
        }

        internal void RefreshValues()
        {
            bool initialized = target != null && target.IsInitialized;
            if (initialized != wasInitialized || (initialized && target.Stats.Count != stats.Count))
            {
                Bind(target);
                return;
            }

            if (shown == null)
                return;
            if (!target.TryGetStat(shown.Id, out Stat live) || !ReferenceEquals(live, shown))
            {
                Bind(target);
                return;
            }

            UpdateValues(force: false);
        }

        private void ReloadValues()
        {
            baseDirty = modifierDirty = false;
            shown = picker.index >= 0 && picker.index < stats.Count ? stats[picker.index] : null;
            fields.style.display = shown == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (shown == null)
            {
                current.text = target == null ? "No Stat System selected"
                    : target.IsInitialized ? "No Stats" : "Stat System not initialized";
                return;
            }

            UpdateValues(force: true);
        }

        private void UpdateValues(bool force)
        {
            bool hasCheat = shown.TryGetModifier(CheatModifier.Key, out StatModifier cheat);
            var next = (shown.Value, shown.BaseValue, shown.FlatModifierTotal, shown.PercentModifierTotal,
                shown.ModifierCount, cheat.Flat, cheat.Percent);
            if (!force && snapshot.Equals(next))
                return;

            snapshot = next;
            current.text = $"Current: {shown.Value:0.###}   Base: {shown.BaseValue:0.###}";
            totals.text = $"Modifiers ({shown.ModifierCount}): {shown.FlatModifierTotal:+0.###;-0.###;0} flat / {shown.PercentModifierTotal:+0.###;-0.###;0}%";
            if (!baseDirty && !HasFocus(baseValue))
                baseValue.SetValueWithoutNotify(shown.BaseValue);
            if (!modifierDirty && !HasFocus(flat) && !HasFocus(percent))
            {
                flat.SetValueWithoutNotify(cheat.Flat);
                percent.SetValueWithoutNotify(cheat.Percent);
            }

            remove.SetEnabled(hasCheat);
        }

        private Stat RequireStat()
        {
            if (target == null || shown == null || !target.TryGetStat(shown.Id, out Stat live) ||
                !ReferenceEquals(live, shown))
                throw new InvalidOperationException("The selected stat changed. Refresh the target and try again.");

            return live;
        }

        private void SyncModifierFields(Stat stat)
        {
            modifierDirty = false;
            stat.TryGetModifier(CheatModifier.Key, out StatModifier modifier);
            flat.SetValueWithoutNotify(modifier.Flat);
            percent.SetValueWithoutNotify(modifier.Percent);
        }

        private static float ReadFinite(FloatField field)
        {
            if (float.IsNaN(field.value) || float.IsInfinity(field.value))
                throw new ArgumentException($"{field.label} must be a finite number.");
            return field.value;
        }

        private static bool HasFocus(VisualElement field) =>
            field.focusController?.focusedElement is VisualElement focused &&
            (focused == field || field.Contains(focused));

        private static Label Heading(string text) => new(text)
        {
            style = { marginTop = 8, unityFontStyleAndWeight = UnityEngine.FontStyle.Bold }
        };
    }
}
