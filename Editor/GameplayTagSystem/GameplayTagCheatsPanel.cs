using System;
using System.Collections.Generic;
using PJDev.DevelopKit.Framework.GameplayTagSystem.Runtime;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors
{
    internal sealed class GameplayTagCheatsPanel : VisualElement
    {
        private readonly List<GameplayTag> tags = new();
        private readonly ToolbarSearchField search = new() { tooltip = "Filter by tag name" };
        private readonly Label summary = new() { style = { whiteSpace = WhiteSpace.Normal } };
        private readonly Button owned;
        private readonly Button catalog;
        private bool showCatalog;
        private readonly ListView list;
        private readonly Button add;
        private readonly Button remove;
        private ObjectGameplayTagContainer target;
        private GameplayTagCountContainer container;
        private IVisualElementScheduledItem pendingRefresh;

        internal GameplayTagCheatsPanel(Action<string, Func<bool>> run)
        {
            var filters = GameplayCheatsWindow.CreateRow();
            var modes = GameplayCheatsWindow.CreateRow();
            modes.style.flexWrap = Wrap.NoWrap;
            modes.AddToClassList("cheats-modes");
            owned = GameplayCheatsWindow.CreateChoice("Owned", () => SetCatalogMode(false));
            owned.AddToClassList("cheats-mode-first");
            owned.tooltip = "Show the target's tags";
            catalog = GameplayCheatsWindow.CreateChoice("Catalog", () => SetCatalogMode(true));
            catalog.AddToClassList("cheats-mode-last");
            catalog.tooltip = "Browse all registered tags";
            GameplayCheatsWindow.SetChoiceSelected(owned, true);
            modes.Add(owned);
            modes.Add(catalog);
            search.style.flexGrow = 1;
            search.style.minWidth = 110f;
            search.RegisterValueChangedCallback(_ => RefreshTags());
            filters.Add(modes);
            filters.Add(search);
            Add(filters);

            Add(summary);
            var header = MakeRow();
            header.AddToClassList("cheats-heading");
            header.Q<Label>("tag").text = "Tag";
            header.Q<Label>("direct").text = "Direct";
            header.Q<Label>("direct").tooltip = "Count added directly to this tag";
            header.Q<Label>("total").text = "Total";
            header.Q<Label>("total").tooltip = "Direct count plus counts inherited from child tags";
            Add(header);
            list = new ListView
            {
                itemsSource = tags,
                fixedItemHeight = 24f,
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                style = { height = 172f },
                makeItem = MakeRow,
                bindItem = BindRow
            };
            list.AddToClassList("cheats-list");
            list.selectedIndicesChanged += _ => UpdateActions();
            Add(list);

            var actions = GameplayCheatsWindow.CreateRow();
            add = new Button(() => run("Add tag", () => ChangeTag(true))) { text = "Add 1" };
            remove = new Button(() => run("Remove tag", () => ChangeTag(false)))
                { text = "Remove 1", tooltip = "Remove one direct count without removing child tags" };
            GameplayCheatsWindow.StyleAction(add, primary: true);
            GameplayCheatsWindow.StyleAction(remove, destructive: true);
            actions.Add(add);
            actions.Add(remove);
            Add(actions);
            RegisterCallback<DetachFromPanelEvent>(_ => Bind(null));
        }

        private void SetCatalogMode(bool value)
        {
            if (showCatalog == value)
                return;

            showCatalog = value;
            GameplayCheatsWindow.SetChoiceSelected(owned, !value);
            GameplayCheatsWindow.SetChoiceSelected(catalog, value);
            RefreshTags();
        }

        internal void Bind(ObjectGameplayTagContainer component)
        {
            if (container != null)
                container.OnAnyTagCountChange -= OnTagChanged;
            pendingRefresh?.Pause();
            pendingRefresh = null;
            if (target != component)
                list.ClearSelection();

            target = component;
            container = component != null ? component.Container : null;
            if (container != null)
                container.OnAnyTagCountChange += OnTagChanged;

            RefreshTags();
        }

        private void OnTagChanged(GameplayTag _, int __)
        {
            pendingRefresh ??= schedule.Execute(() =>
            {
                pendingRefresh = null;
                RefreshTags();
            });
        }

        private void RefreshTags()
        {
            GameplayTag selected = SelectedTag();
            list.ClearSelection();
            tags.Clear();
            string query = search.value?.Trim() ?? string.Empty;
            if (target != null)
            {
                if (showCatalog)
                {
                    foreach (GameplayTag tag in GameplayTagManager.GetAllTags())
                        AddMatch(tag, query);
                }
                else
                {
                    foreach (GameplayTag tag in container.GetTags())
                        AddMatch(tag, query);
                }
            }

            list.RefreshItems();
            int index = selected.IsValid ? tags.IndexOf(selected) : -1;
            if (index >= 0)
                list.SetSelectionWithoutNotify(new[] { index });
            summary.text = target == null ? "No Tag Container selected"
                : tags.Count == 0 ? (query.Length == 0 && !showCatalog ? "No owned tags" : "No matching tags")
                : $"{tags.Count} tags";
            list.style.display = tags.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateActions();
        }

        private void AddMatch(GameplayTag tag, string query)
        {
            if (tag.IsValid && (query.Length == 0 || tag.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                tags.Add(tag);
        }

        private GameplayTag SelectedTag() => list.selectedItem is GameplayTag tag ? tag : default;

        private bool ChangeTag(bool increment)
        {
            GameplayTag tag = SelectedTag();
            if (target == null || !tag.IsValid)
                return false;

            if (increment)
                container.AddTag(tag);
            else if (container.GetExplicitTagCount(tag) > 0)
                container.RemoveTag(tag);
            else
                return false;

            return true;
        }

        private void UpdateActions()
        {
            GameplayTag tag = SelectedTag();
            bool selected = target != null && tag.IsValid;
            add.SetEnabled(selected);
            remove.SetEnabled(selected && container.GetExplicitTagCount(tag) > 0);
        }

        private static VisualElement MakeRow()
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center,
                minHeight = 24f, paddingLeft = 4f, paddingRight = 14f } };
            row.Add(new Label { name = "tag", style = { flexGrow = 1, minWidth = 0,
                overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap } });
            row.Add(new Label { name = "direct", style = { width = 44f, flexShrink = 0 } });
            row.Add(new Label { name = "total", style = { width = 44f, flexShrink = 0 } });
            return row;
        }

        private void BindRow(VisualElement row, int index)
        {
            GameplayTag tag = tags[index];
            row.Q<Label>("tag").text = row.tooltip = tag.Name;
            row.Q<Label>("direct").text = tag.IsValid ? container.GetExplicitTagCount(tag).ToString() : "-";
            row.Q<Label>("total").text = tag.IsValid ? container.GetTagCount(tag).ToString() : "-";
        }
    }
}
