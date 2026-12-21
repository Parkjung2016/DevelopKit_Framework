using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using PJDev.DevelopKit.Framework.SaveSystem.Runtime;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors.SaveSystem
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public sealed partial class SaveBrowserWindow : EditorWindow
    {
        private const string StyleGuid = "deb6d2fa55c343858a559ccf14d03d08";
        private static StyleSheet cachedStyleSheet;

        private readonly List<SaveBrowserEntry> entries = new();
        private readonly List<SaveBrowserEntry> filteredEntries = new();

        private ObjectField settingsField;
        private TextField directoryField;
        private TextField extensionField;
        private ToolbarSearchField searchField;
        private MultiColumnListView listView;
        private Label statusLabel;
        private Label countLabel;
        private Label detailsTitle;
        private Label detailsLine;
        private Button refreshButton;
        private Button revealButton;
        private Button copyPathButton;
        private Label emptyLabel;

        private SaveBrowserEntry selectedEntry;
        private SaveSettingsSO pendingSettings;
        private CancellationTokenSource scanCancellation;
        private int scanVersion;

        [MenuItem("PJDev/Save System/Slot Browser", priority = -9650)]
        public static void Open()
        {
            var window = GetWindow<SaveBrowserWindow>();
            window.titleContent = new GUIContent("Save Slots");
            window.minSize = new Vector2(350, 320);
            window.Show();
        }

        public static void Open(SaveSettingsSO settings)
        {
            Open();
            var window = GetWindow<SaveBrowserWindow>();
            window.pendingSettings = settings;
            window.ApplySettings(settings);
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            FrameworkEditorTheme.Apply(rootVisualElement);
            rootVisualElement.AddToClassList("save-browser");
            rootVisualElement.EnableInClassList("save-light", !EditorGUIUtility.isProSkin);

            StyleSheet styleSheet = GetStyleSheet();
            if (styleSheet != null && !rootVisualElement.styleSheets.Contains(styleSheet))
                rootVisualElement.styleSheets.Add(styleSheet);

            rootVisualElement.Add(BuildHeader());
            rootVisualElement.Add(BuildConfiguration());
            rootVisualElement.Add(BuildSearch());
            listView = new MultiColumnListView
            {
                itemsSource = filteredEntries,
                fixedItemHeight = 26,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
                selectionType = SelectionType.Single,
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                style = { flexGrow = 1, minHeight = 0 }
            };
            listView.columns.Add(CreateColumn("status", "Status", 62, entry => entry.IsValid ? "Valid" : "Invalid"));
            var slotColumn = CreateColumn("slot", "Slot", 105, entry => entry.SlotId);
            slotColumn.stretchable = true;
            listView.columns.Add(slotColumn);
            listView.columns.Add(CreateColumn("encryption", "Protection", 86,
                entry => !entry.IsValid ? "-" : entry.Metadata.IsEncrypted ? "Encrypted" : "Plain"));
            listView.columns.Add(CreateColumn("size", "Size", 74, entry => FormatBytes(entry.FileSize)));
            listView.columns.Add(CreateColumn("date", "Modified", 138, entry => entry.ModifiedAt.ToString("yyyy-MM-dd HH:mm")));
            UpdateColumns(position.width);
            listView.AddToClassList("pjdev-list");
            listView.selectionChanged += OnSelectionChanged;
            listView.itemsChosen += _ => RevealSelected();
            listView.AddManipulator(new ContextualMenuManipulator(BuildContextMenu));
            rootVisualElement.Add(listView);
            emptyLabel = new Label { tooltip = "Save slots" };
            emptyLabel.AddToClassList("save-empty");
            rootVisualElement.Add(emptyLabel);
            rootVisualElement.Add(BuildDetails());

            rootVisualElement.UnregisterCallback<KeyDownEvent>(OnKeyDown);
            rootVisualElement.RegisterCallback<KeyDownEvent>(OnKeyDown);
            rootVisualElement.UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            rootVisualElement.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);

            pendingSettings ??= SaveBrowserSession.LoadLastSettings();
            pendingSettings ??= EditorAssetAutoFill.Find<SaveSettingsSO>();

            if (pendingSettings != null)
                ApplySettings(pendingSettings, refresh: false);
            else
                ApplyDefaultPath();

            RefreshEntries();
        }

        private void OnGeometryChanged(GeometryChangedEvent evt) => UpdateColumns(evt.newRect.width);

        private void UpdateColumns(float width)
        {
            listView.columns["encryption"].visible = width >= 455f;
            listView.columns["date"].visible = width >= 560f;
            listView.columns["size"].visible = width >= 275f;
        }

        private static StyleSheet GetStyleSheet()
        {
            if (cachedStyleSheet != null)
                return cachedStyleSheet;

            string path = AssetDatabase.GUIDToAssetPath(StyleGuid);
            if (string.IsNullOrEmpty(path))
                return null;

            cachedStyleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(path);
            return cachedStyleSheet;
        }

        private VisualElement BuildHeader()
        {
            var header = new VisualElement();
            header.AddToClassList("save-header");

            var title = new Label("Save Slot Browser");
            title.AddToClassList("save-title");
            header.Add(title);

            statusLabel = new Label("Ready");
            statusLabel.AddToClassList("save-status");
            header.Add(statusLabel);
            return header;
        }

        private VisualElement BuildConfiguration()
        {
            var container = new VisualElement();
            container.AddToClassList("save-config");

            var settingsRow = new VisualElement();
            settingsRow.AddToClassList("save-config-row");

            settingsField = new ObjectField("Settings")
            {
                objectType = typeof(SaveSettingsSO),
                allowSceneObjects = false
            };
            settingsField.AddToClassList("save-settings-field");
            settingsField.RegisterValueChangedCallback(
                evt => ApplySettings(evt.newValue as SaveSettingsSO));
            settingsRow.Add(settingsField);

            settingsRow.Add(CreateButton("New Settings", CreateSettingsAsset));
            container.Add(settingsRow);

            var storage = new Foldout { text = "Storage Location", value = false, viewDataKey = "save-storage" };

            directoryField = new TextField("Directory") { isReadOnly = true };
            directoryField.AddToClassList("save-path-field");
            storage.Add(directoryField);

            extensionField = new TextField("Extension") { isReadOnly = true };
            extensionField.AddToClassList("save-extension-field");
            storage.Add(extensionField);
            container.Add(storage);
            return container;
        }

        private VisualElement BuildSearch()
        {
            var row = new VisualElement();
            row.AddToClassList("save-search-row");

            searchField = new ToolbarSearchField();
            searchField.AddToClassList("save-search");
            searchField.RegisterValueChangedCallback(_ => ApplyFilter());
            row.Add(searchField);

            countLabel = new Label("0 slots");
            countLabel.AddToClassList("save-count");
            row.Add(countLabel);
            row.Add(CreateButton("Open Folder", OpenDirectory));
            refreshButton = FrameworkEditorTheme.StyleAction(CreateButton("Refresh", RefreshEntries), primary: true);
            refreshButton.tooltip = "Refresh (F5)";
            row.Add(refreshButton);
            return row;
        }

        private VisualElement BuildDetails()
        {
            var details = new VisualElement();
            details.AddToClassList("save-details");

            var header = new VisualElement();
            header.AddToClassList("save-config-row");
            detailsTitle = new Label("No slot selected");
            detailsTitle.AddToClassList("save-details-title");
            header.Add(detailsTitle);
            revealButton = CreateButton("Reveal", RevealSelected);
            copyPathButton = CreateButton("Copy Path", CopySelectedPath);
            header.Add(revealButton);
            header.Add(copyPathButton);
            details.Add(header);

            detailsLine = new Label();
            detailsLine.AddToClassList("save-details-line");
            detailsLine.style.whiteSpace = WhiteSpace.Normal;
            details.Add(detailsLine);
            return details;
        }

        private Column CreateColumn(string name, string title, int width, Func<SaveBrowserEntry, string> getText)
        {
            return new Column
            {
                name = name, title = title, width = width, minWidth = width, resizable = false, optional = false,
                makeCell = () =>
                {
                    var label = new Label();
                    label.AddToClassList("save-cell");
                    return label;
                },
                bindCell = (cell, index) =>
                {
                    SaveBrowserEntry entry = filteredEntries[index];
                    ((Label)cell).text = getText(entry);
                    cell.tooltip = entry.Error ?? entry.FilePath;
                    if (name == "status")
                    {
                        cell.EnableInClassList("save-valid", entry.IsValid);
                        cell.EnableInClassList("save-invalid", !entry.IsValid);
                    }
                }
            };
        }

        private async void RefreshEntries()
        {
            int version = ++scanVersion;
            scanCancellation?.Cancel();
            scanCancellation?.Dispose();
            scanCancellation = new CancellationTokenSource();
            CancellationToken cancellationToken = scanCancellation.Token;

            if (!TryGetScanSettings(out string directory, out string extension, out string error))
            {
                entries.Clear();
                ApplyFilter();
                SetStatus(error, false);
                return;
            }

            SetStatus("Scanning...", true);

            try
            {
                SaveBrowserScanResult result = await SaveBrowserScanner.ScanAsync(
                    directory,
                    extension,
                    cancellationToken);

                if (this == null || version != scanVersion || cancellationToken.IsCancellationRequested)
                    return;

                entries.Clear();
                entries.AddRange(result.Entries);
                ApplyFilter();
                SetStatus(
                    string.IsNullOrEmpty(result.Error) ? "Ready" : result.Error,
                    false);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (this != null && version == scanVersion)
                    refreshButton?.SetEnabled(true);
            }
        }

        private void ApplyFilter()
        {
            string selectedPath = selectedEntry?.FilePath;
            filteredEntries.Clear();
            string search = searchField?.value?.Trim();
            bool hasSearch = !string.IsNullOrEmpty(search);

            for (int i = 0; i < entries.Count; i++)
            {
                SaveBrowserEntry entry = entries[i];
                if (!hasSearch
                    || entry.SlotId.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    filteredEntries.Add(entry);
                }
            }

            selectedEntry = null;
            listView?.ClearSelection();
            listView?.RefreshItems();
            int selectedIndex = selectedPath == null ? -1 :
                filteredEntries.FindIndex(entry => string.Equals(entry.FilePath, selectedPath, StringComparison.Ordinal));
            if (selectedIndex >= 0)
                listView?.SetSelection(selectedIndex);
            bool hasRows = filteredEntries.Count > 0;
            emptyLabel.text = hasSearch ? "No matching slots" : "No save slots";
            emptyLabel.style.display = hasRows ? DisplayStyle.None : DisplayStyle.Flex;
            listView.style.display = hasRows ? DisplayStyle.Flex : DisplayStyle.None;
            countLabel.text = $"{filteredEntries.Count} / {entries.Count} slots";
            UpdateDetails();
        }

        private void OnSelectionChanged(IEnumerable<object> selectedItems)
        {
            selectedEntry = null;
            foreach (object item in selectedItems)
            {
                selectedEntry = item as SaveBrowserEntry;
                break;
            }

            UpdateDetails();
        }

        private void UpdateDetails()
        {
            revealButton.SetEnabled(selectedEntry != null);
            copyPathButton.SetEnabled(selectedEntry != null);
            if (selectedEntry == null)
            {
                detailsTitle.text = "No slot selected";
                detailsTitle.tooltip = null;
                detailsLine.text = string.Empty;
                detailsLine.tooltip = null;
                return;
            }

            detailsTitle.text = selectedEntry.SlotId;
            detailsTitle.tooltip = selectedEntry.SlotId;
            detailsLine.tooltip = selectedEntry.Error ?? selectedEntry.FilePath;
            if (!selectedEntry.IsValid)
            {
                detailsLine.text =
                    $"Invalid file | {FormatBytes(selectedEntry.FileSize)} | {selectedEntry.ModifiedAt:yyyy-MM-dd HH:mm}";
                return;
            }

            string protection = selectedEntry.Metadata.IsEncrypted ? "Encrypted" : "Plain";
            detailsLine.text =
                $"Version {selectedEntry.Metadata.Version} | {protection} | " +
                $"Payload {FormatBytes(selectedEntry.Metadata.PayloadSize)} | " +
                $"File {FormatBytes(selectedEntry.FileSize)} | " +
                $"CRC 0x{selectedEntry.Metadata.Checksum:X8} | {selectedEntry.ModifiedAt:yyyy-MM-dd HH:mm}";
        }

        private void CopySelectedPath()
        {
            if (selectedEntry != null)
                EditorGUIUtility.systemCopyBuffer = selectedEntry.FilePath;
        }

        private void BuildContextMenu(ContextualMenuPopulateEvent evt)
        {
            evt.menu.AppendAction(
                "Copy Path",
                _ => CopySelectedPath(),
                _ => selectedEntry != null ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);

            evt.menu.AppendAction(
                "Reveal in Explorer",
                _ => RevealSelected(),
                _ => selectedEntry != null
                    ? DropdownMenuAction.Status.Normal
                    : DropdownMenuAction.Status.Disabled);

            evt.menu.AppendAction(
                "Delete",
                _ => DeleteSelected(),
                _ => selectedEntry != null
                    ? DropdownMenuAction.Status.Normal
                    : DropdownMenuAction.Status.Disabled);
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.F5)
            {
                RefreshEntries();
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.Delete && !IsEditingText(evt.target as VisualElement))
            {
                DeleteSelected();
                evt.StopPropagation();
            }
            else if (evt.actionKey && evt.keyCode == KeyCode.F)
            {
                searchField?.Focus();
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.Escape && !string.IsNullOrEmpty(searchField?.value))
            {
                searchField.value = string.Empty;
                evt.StopPropagation();
            }
        }

        private static bool IsEditingText(VisualElement target)
        {
            for (VisualElement element = target; element != null; element = element.parent)
            {
                if (element is TextField || element is ToolbarSearchField)
                    return true;
            }

            return false;
        }

        private void ApplySettings(SaveSettingsSO settings, bool refresh = true)
        {
            pendingSettings = settings;
            SaveBrowserSession.SaveLastSettings(settings);
            if (settingsField != null)
                settingsField.SetValueWithoutNotify(settings);

            if (directoryField == null || extensionField == null)
                return;

            if (settings == null)
            {
                ApplyDefaultPath();
                if (refresh)
                    RefreshEntries();
                return;
            }

            try
            {
                LocalFileSaveStorage storage = settings.CreateStorage();

                directoryField.SetValueWithoutNotify(storage.SaveDirectory);
                extensionField.SetValueWithoutNotify(storage.FileExtension);
                if (refresh)
                    RefreshEntries();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, false);
            }
        }

        private void ApplyDefaultPath()
        {
            if (directoryField == null || extensionField == null)
                return;

            var storage = new LocalFileSaveStorage();
            directoryField.SetValueWithoutNotify(storage.SaveDirectory);
            extensionField.SetValueWithoutNotify(storage.FileExtension);
        }

        private bool TryGetScanSettings(
            out string directory,
            out string extension,
            out string error)
        {
            directory = null;
            extension = null;
            error = null;

            try
            {
                var storage = new LocalFileSaveStorage(
                    directoryField?.value,
                    extensionField?.value);

                directory = storage.SaveDirectory;
                extension = storage.FileExtension;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private void OpenDirectory()
        {
            if (!TryGetScanSettings(out string directory, out _, out string error))
            {
                SetStatus(error, false);
                return;
            }

            Directory.CreateDirectory(directory);
            EditorUtility.RevealInFinder(directory);
        }

        private void RevealSelected()
        {
            if (selectedEntry != null && File.Exists(selectedEntry.FilePath))
                EditorUtility.RevealInFinder(selectedEntry.FilePath);
        }

        private void DeleteSelected()
        {
            if (selectedEntry == null)
                return;

            bool confirmed = EditorUtility.DisplayDialog(
                "Delete Save Slot",
                $"Delete '{selectedEntry.SlotId}'?\n\n{selectedEntry.FilePath}",
                "Delete",
                "Cancel");

            if (!confirmed)
                return;

            try
            {
                File.Delete(selectedEntry.FilePath);
                selectedEntry = null;
                RefreshEntries();
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog("Delete Failed", exception.Message, "Close");
            }
        }

        private void CreateSettingsAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Save Settings",
                "SaveSettings",
                "asset",
                "Choose where to create the SaveSettingsSO asset.");

            if (string.IsNullOrEmpty(path))
                return;

            var settings = CreateInstance<SaveSettingsSO>();
            AssetDatabase.CreateAsset(settings, path);
            AssetDatabase.SaveAssets();
            settingsField.value = settings;
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        private void SetStatus(string text, bool busy)
        {
            statusLabel.text = text;
            statusLabel.tooltip = text;
            refreshButton?.SetEnabled(!busy);
        }

        private void OnDisable()
        {
            scanVersion++;
            scanCancellation?.Cancel();
            scanCancellation?.Dispose();
            scanCancellation = null;
        }

        private static Button CreateButton(string text, Action action)
        {
            var button = new Button(action) { text = text };
            button.AddToClassList("save-button");
            return button;
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024)
                return $"{bytes} B";

            if (bytes < 1024 * 1024)
                return $"{bytes / 1024f:0.#} KB";

            return $"{bytes / (1024f * 1024f):0.#} MB";
        }
    }
}
