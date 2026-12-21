using System.Collections.Generic;
using PJDev.DevelopKit.Framework.AnimMontageSystem.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors.AnimMontageSystem
{
    public sealed class MontageRuntimeMonitorWindow : EditorWindow
    {
        private const double RefreshInterval = 0.1d;
        private readonly List<ObjectAnimMontagePlayer> players = new();
        private readonly List<ObjectAnimMontagePlayer> visiblePlayers = new();
        private readonly Dictionary<ObjectAnimMontagePlayer, string> playerPaths = new();
        private readonly Dictionary<string, bool> trackFoldoutStates = new();
        private Label modeLabel;
        private Label playerCountLabel;
        private Label playingCountLabel;
        private Label selectedLabel;
        private Toggle autoRefreshToggle;
        private ListView playerList;
        private ToolbarSearchField search;
        private Button selectButton;
        private Button openMontageButton;
        private Button pingMontageButton;
        private VisualElement listHeader;
        private bool compact;
        private double nextPlayerScan;
        private VisualElement trackContent;
        private Label emptyLabel;
        private Label emptyTrackLabel;
        private double nextRefreshTime;
        private ObjectAnimMontagePlayer selectedPlayer;
        private AnimMontageSO shownMontage;
        private float shownTime = float.NaN;

        [MenuItem("PJDev/Animation/Montage Runtime Monitor", priority = 101)]
        public static void Open()
        {
            var window = GetWindow<MontageRuntimeMonitorWindow>("Montage Runtime");
            window.minSize = new Vector2(330f, 320f);
        }

        private void OnEnable() => EditorApplication.update += OnEditorUpdate;
        private void OnDisable() => EditorApplication.update -= OnEditorUpdate;

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.style.flexGrow = 1;
            rootVisualElement.style.backgroundColor = EditorGUIUtility.isProSkin
                ? new StyleColor(new Color32(32, 34, 37, 255))
                : new StyleColor(new Color32(228, 231, 235, 255));

            var rootScroll = new ScrollView(ScrollViewMode.Vertical) { style = { flexGrow = 1 } };
            var root = new VisualElement
            {
                style =
                {
                    flexGrow = 1,
                    paddingTop = 10,
                    paddingBottom = 10,
                    paddingLeft = 10,
                    paddingRight = 10
                }
            };
            rootScroll.Add(root);
            rootVisualElement.Add(rootScroll);

            BuildHeader(root);
            BuildSummary(root);
            BuildPlayerList(root);
            BuildTrackDetails(root);
            rootVisualElement.UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            rootVisualElement.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            rootVisualElement.UnregisterCallback<KeyDownEvent>(OnKeyDown);
            rootVisualElement.RegisterCallback<KeyDownEvent>(OnKeyDown);
            RefreshNow();
        }

        private void BuildHeader(VisualElement parent)
        {
            var header = new VisualElement { style = { marginBottom = 10 } };
            header.Add(new Label("Montage Runtime Monitor")
            {
                style =
                {
                    fontSize = 18,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginBottom = 3
                }
            });
            var actions = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.Wrap,
                    alignItems = Align.Center,
                    marginTop = 10
                }
            };
            autoRefreshToggle = new Toggle { text = "Auto refresh", value = true };
            autoRefreshToggle.style.height = 24;
            autoRefreshToggle.style.marginRight = 8;
            autoRefreshToggle.style.marginBottom = 6;
            actions.Add(autoRefreshToggle);

            Button refreshButton = CreateButton("Refresh");
            refreshButton.tooltip = "Refresh now (F5)";
            refreshButton.clicked += RefreshNow;
            autoRefreshToggle.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue)
                    RefreshNow();
            });
            actions.Add(refreshButton);

            selectButton = CreateButton("Select");
            selectButton.tooltip = "선택된 플레이어 GameObject를 Hierarchy에서 선택합니다.";
            selectButton.clicked += SelectCurrentPlayer;
            actions.Add(selectButton);

            openMontageButton = CreateButton("Open Montage");
            openMontageButton.clicked += OpenSelectedMontage;
            actions.Add(openMontageButton);

            pingMontageButton = CreateButton("Ping");
            pingMontageButton.tooltip = "선택된 플레이어의 현재 Montage 에셋을 Project 창에서 찾습니다.";
            pingMontageButton.clicked += PingSelectedMontage;
            actions.Add(pingMontageButton);

            header.Add(actions);
            parent.Add(header);
        }

        private void BuildSummary(VisualElement parent)
        {
            var grid = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.Wrap,
                    marginBottom = 10
                }
            };
            modeLabel = AddMetric(grid, "Mode", "Edit");
            playerCountLabel = AddMetric(grid, "Players", "0");
            playingCountLabel = AddMetric(grid, "Playing", "0");
            selectedLabel = AddMetric(grid, "Selected", "None");
            parent.Add(grid);
        }

        private void BuildPlayerList(VisualElement parent)
        {
            var group = CreateGroup("Players");
            search = new ToolbarSearchField { tooltip = "Filter by object or Montage name" };
            search.RegisterValueChangedCallback(_ => RefreshPlayers());
            group.Add(search);
            listHeader = MakePlayerRow();
            listHeader.style.backgroundColor = HeaderBackground;
            group.Add(listHeader);

            playerList = new ListView
            {
                itemsSource = visiblePlayers,
                fixedItemHeight = 30f,
                selectionType = SelectionType.Single,
                makeItem = MakePlayerRow,
                bindItem = BindPlayerRow,
                style = { height = 155f, backgroundColor = ListBackground }
            };
            playerList.selectionChanged += OnPlayerSelectionChanged;
            playerList.itemsChosen += _ => SelectCurrentPlayer();
            group.Add(playerList);

            emptyLabel = CreateEmptyLabel("No ObjectAnimMontagePlayer found in loaded scenes.");
            group.Add(emptyLabel);
            UpdateListHeader();
            parent.Add(group);
        }

        private void BuildTrackDetails(VisualElement parent)
        {
            var group = CreateGroup("Selected Montage Tracks");
            group.style.marginTop = 10;

            var scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                style =
                {
                    minHeight = 180,
                    backgroundColor = ListBackground,
                    borderTopWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1,
                    borderRightWidth = 1,
                    borderTopColor = BorderColor,
                    borderBottomColor = BorderColor,
                    borderLeftColor = BorderColor,
                    borderRightColor = BorderColor,
                    borderTopLeftRadius = 6,
                    borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6,
                    borderBottomRightRadius = 6
                }
            };
            trackContent = new VisualElement { style = { paddingTop = 6, paddingBottom = 6 } };
            emptyTrackLabel = CreateEmptyLabel("Select a player with a Montage to inspect tracks.");
            trackContent.Add(emptyTrackLabel);
            scroll.Add(trackContent);
            group.Add(scroll);
            parent.Add(group);
        }

        private static VisualElement CreateGroup(string title)
        {
            var group = new VisualElement
            {
                style =
                {
                    flexShrink = 0,
                    paddingTop = 10,
                    paddingBottom = 10,
                    paddingLeft = 10,
                    paddingRight = 10,
                    backgroundColor = GroupBackground,
                    borderTopWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1,
                    borderRightWidth = 1,
                    borderTopColor = BorderColor,
                    borderBottomColor = BorderColor,
                    borderLeftColor = BorderColor,
                    borderRightColor = BorderColor,
                    borderTopLeftRadius = 7,
                    borderTopRightRadius = 7,
                    borderBottomLeftRadius = 7,
                    borderBottomRightRadius = 7
                }
            };
            group.Add(new Label(title)
            {
                style =
                {
                    fontSize = 13,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginBottom = 6
                }
            });
            return group;
        }

        private static Label CreateEmptyLabel(string text) => new(text)
        {
            style =
            {
                unityTextAlign = TextAnchor.MiddleCenter,
                color = MutedTextColor,
                paddingTop = 22,
                paddingBottom = 22,
                whiteSpace = WhiteSpace.Normal
            }
        };

        private static Label AddMetric(VisualElement parent, string title, string value)
        {
            var card = new VisualElement
            {
                style =
                {
                    minWidth = 88,
                    flexGrow = 1,
                    flexShrink = 1,
                    marginRight = 8,
                    marginBottom = 8,
                    paddingTop = 8,
                    paddingBottom = 8,
                    paddingLeft = 10,
                    paddingRight = 10,
                    backgroundColor = CardBackground,
                    borderTopWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1,
                    borderRightWidth = 1,
                    borderTopColor = BorderColor,
                    borderBottomColor = BorderColor,
                    borderLeftColor = BorderColor,
                    borderRightColor = BorderColor,
                    borderTopLeftRadius = 6,
                    borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6,
                    borderBottomRightRadius = 6
                }
            };
            card.Add(new Label(title)
            {
                style =
                {
                    fontSize = 10,
                    color = MutedTextColor,
                    marginBottom = 3
                }
            });
            var valueLabel = new Label(value)
            {
                style =
                {
                    fontSize = 13,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    whiteSpace = WhiteSpace.NoWrap,
                    overflow = Overflow.Hidden,
                    textOverflow = TextOverflow.Ellipsis
                }
            };
            card.Add(valueLabel);
            parent.Add(card);
            return valueLabel;
        }

        private void UpdateListHeader()
        {
            SetCell(listHeader, 0, "Object");
            SetCell(listHeader, 1, "State");
            SetCell(listHeader, 2, "Montage");
            SetCell(listHeader, 3, "Time");
            SetCell(listHeader, 4, "Sample");
            SetCell(listHeader, 5, "Root");
            listHeader.style.paddingRight = 19f;
            SetCompactColumns(listHeader);
        }

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            bool next = evt.newRect.width < 650f;
            if (next == compact)
                return;

            compact = next;
            UpdateListHeader();
            playerList.RefreshItems();
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.F5)
                RefreshNow();
            else if (evt.actionKey && evt.keyCode == KeyCode.F)
                search.Focus();
            else
                return;

            evt.StopPropagation();
        }

        private void OnEditorUpdate()
        {
            if (autoRefreshToggle == null || !autoRefreshToggle.value)
                return;
            if (EditorApplication.timeSinceStartup < nextRefreshTime)
                return;

            nextRefreshTime = EditorApplication.timeSinceStartup + RefreshInterval;
            Refresh();
        }

        private void Refresh()
        {
            if (playerList == null || trackContent == null)
                return;

            if (EditorApplication.timeSinceStartup >= nextPlayerScan)
            {
                CollectPlayers();
                nextPlayerScan = EditorApplication.timeSinceStartup + 0.75d;
            }

            int playingCount = 0;
            foreach (ObjectAnimMontagePlayer player in players)
            {
                if (player != null && player.IsPlaying && !player.IsPaused)
                    playingCount++;
            }

            modeLabel.text = EditorApplication.isPlaying ? "Play" : "Edit";
            playerCountLabel.text = players.Count.ToString();
            playingCountLabel.text = playingCount.ToString();
            selectedLabel.text = selectedPlayer != null ? selectedPlayer.name : "None";
            selectedLabel.tooltip = selectedLabel.text;
            RefreshPlayers();
            UpdateSelectionActions();
            RefreshTrackDetails();
        }

        private void RefreshNow()
        {
            nextPlayerScan = 0;
            shownTime = float.NaN;
            Refresh();
        }

        private void CollectPlayers()
        {
            players.Clear();
            playerPaths.Clear();
            ObjectAnimMontagePlayer[] found = Resources.FindObjectsOfTypeAll<ObjectAnimMontagePlayer>();
            foreach (ObjectAnimMontagePlayer player in found)
            {
                if (player == null || EditorUtility.IsPersistent(player))
                    continue;

                GameObject go = player.gameObject;
                if (go == null || !go.scene.IsValid() || EditorSceneManager.IsPreviewScene(go.scene))
                    continue;

                players.Add(player);
                playerPaths.Add(player, GetHierarchyPath(player.transform));
            }

            players.Sort((a, b) => string.CompareOrdinal(playerPaths[a], playerPaths[b]));
            if (selectedPlayer != null && !players.Contains(selectedPlayer))
                selectedPlayer = null;
        }

        private void RefreshPlayers()
        {
            visiblePlayers.Clear();
            string query = search.value?.Trim() ?? string.Empty;
            foreach (ObjectAnimMontagePlayer player in players)
            {
                if (player == null)
                    continue;
                AnimMontageSO montage = player.CurrentMontage;
                if (query.Length == 0 ||
                    playerPaths[player].IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (montage != null && montage.name.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0))
                    visiblePlayers.Add(player);
            }

            playerList.RefreshItems();
            int selectedIndex = visiblePlayers.IndexOf(selectedPlayer);
            if (selectedIndex != playerList.selectedIndex)
                playerList.SetSelectionWithoutNotify(selectedIndex >= 0 ? new[] { selectedIndex } : System.Array.Empty<int>());
            bool hasPlayers = visiblePlayers.Count > 0;
            playerList.style.display = hasPlayers ? DisplayStyle.Flex : DisplayStyle.None;
            listHeader.style.display = hasPlayers ? DisplayStyle.Flex : DisplayStyle.None;
            emptyLabel.text = query.Length == 0 ? "No Montage players in loaded scenes." : "No matching players.";
            emptyLabel.style.display = hasPlayers ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void OnPlayerSelectionChanged(IEnumerable<object> selection)
        {
            selectedPlayer = null;
            foreach (object item in selection)
            {
                selectedPlayer = item as ObjectAnimMontagePlayer;
                break;
            }

            selectedLabel.text = selectedPlayer != null ? selectedPlayer.name : "None";
            selectedLabel.tooltip = selectedLabel.text;
            UpdateSelectionActions();
            RebuildTrackDetails();
        }

        private void UpdateSelectionActions()
        {
            selectButton.SetEnabled(selectedPlayer != null);
            bool hasMontage = selectedPlayer != null && selectedPlayer.CurrentMontage != null;
            openMontageButton.SetEnabled(hasMontage);
            pingMontageButton.SetEnabled(hasMontage);
        }

        private static VisualElement MakePlayerRow()
        {
            var row = CreateRowBase();
            AddCell(row, string.Empty, 1.4f);
            AddCell(row, string.Empty, 0.75f);
            AddCell(row, string.Empty, 1.25f);
            AddCell(row, string.Empty, 0.95f);
            AddCell(row, string.Empty, 0.85f);
            AddCell(row, string.Empty, 0.65f);
            return row;
        }

        private void BindPlayerRow(VisualElement row, int index)
        {
            ObjectAnimMontagePlayer player = visiblePlayers[index];
            AnimMontageSO montage = player.CurrentMontage;
            float length = player.CurrentLength;
            string time = length > 0f
                ? $"{player.CurrentTime:0.###}/{length:0.###} ({player.NormalizedTime * 100f:0.#}%)"
                : $"{player.CurrentTime:0.###}/-";
            string sample = length > 0f
                ? $"{player.AnimationSampleTime:0.###} ({player.AnimationSampleNormalizedTime * 100f:0.#}%)"
                : $"{player.AnimationSampleTime:0.###}";

            SetCell(row, 0, compact ? player.name : playerPaths[player], playerPaths[player]);
            SetCell(row, 1, GetStateText(player));
            row[1].style.color = GetStateColor(player);
            SetCell(row, 2, montage != null ? montage.name : "None");
            SetCell(row, 3, compact ? $"{player.CurrentTime:0.0}s" : time, time);
            SetCell(row, 4, sample);
            SetCell(row, 5, player.RootMotionMode.ToString());
            row.tooltip = $"Time: {time}\nSample: {sample}\nRoot: {player.RootMotionMode}";
            SetCompactColumns(row);
        }

        private static void SetCell(VisualElement row, int index, string text, string tooltip = null)
        {
            var label = (Label)row[index];
            label.text = text;
            label.tooltip = tooltip ?? text;
        }

        private void SetCompactColumns(VisualElement row)
        {
            row[4].style.display = compact ? DisplayStyle.None : DisplayStyle.Flex;
            row[5].style.display = compact ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void RebuildTrackDetails()
        {
            trackContent.Clear();
            AnimMontageSO montage = selectedPlayer != null ? selectedPlayer.CurrentMontage : null;
            shownMontage = montage;
            shownTime = selectedPlayer != null ? selectedPlayer.CurrentTime : 0f;
            if (montage == null)
            {
                trackContent.Add(emptyTrackLabel);
                return;
            }

            float currentTime = selectedPlayer.CurrentTime;
            AddTrackSection("Animation Tracks", montage.AnimationTracks, trackId => CountSegments(montage, trackId),
                trackId => BuildSegmentSummary(montage, trackId, currentTime), "Animation");
            AddTrackSection("Notify Tracks", montage.NotifyTracks, trackId => CountNotifies(montage, trackId),
                trackId => BuildNotifySummary(montage, trackId, currentTime), "Notify");
            AddTrackSection("Notify State Tracks", montage.NotifyStateTracks, trackId => CountNotifyStates(montage, trackId),
                trackId => BuildNotifyStateSummary(montage, trackId, currentTime), "State");
        }

        private void RefreshTrackDetails()
        {
            AnimMontageSO montage = selectedPlayer != null ? selectedPlayer.CurrentMontage : null;
            float time = selectedPlayer != null ? selectedPlayer.CurrentTime : 0f;
            if (shownMontage != montage || !Mathf.Approximately(shownTime, time))
                RebuildTrackDetails();
        }

        private void AddTrackSection(string title, IReadOnlyList<string> tracks, System.Func<string, int> count,
            System.Func<string, string> detail, string kind)
        {
            VisualElement section = CreateTrackSection(title, tracks.Count, title, out bool expanded);
            if (expanded)
            {
                for (int i = 0; i < tracks.Count; i++)
                {
                    string trackId = string.IsNullOrEmpty(tracks[i]) ? "Default" : tracks[i];
                    AddTrackCard(section, trackId, kind, count(trackId), detail(trackId));
                }
            }
            trackContent.Add(section);
        }

        private VisualElement CreateTrackSection(string title, int count, string key, out bool expanded)
        {
            if (!trackFoldoutStates.TryGetValue(key, out expanded))
            {
                expanded = true;
                trackFoldoutStates[key] = true;
            }

            var section = new VisualElement
            {
                style =
                {
                    marginBottom = 6,
                    backgroundColor = HeaderBackground,
                    borderTopLeftRadius = 5,
                    borderTopRightRadius = 5,
                    borderBottomLeftRadius = 5,
                    borderBottomRightRadius = 5
                }
            };

            var header = new VisualElement
            {
                style =
                {
                    height = 24,
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    backgroundColor = HeaderBackground,
                    marginBottom = expanded ? 4 : 0,
                    paddingLeft = 6,
                    paddingRight = 6
                }
            };
            header.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0)
                    return;

                trackFoldoutStates[key] = !trackFoldoutStates[key];
                evt.StopImmediatePropagation();
                RebuildTrackDetails();
            }, TrickleDown.TrickleDown);

            header.Add(new Label($"{(expanded ? "▼" : "▶")} {title} ({count})")
            {
                style =
                {
                    flexGrow = 1,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    whiteSpace = WhiteSpace.NoWrap,
                    overflow = Overflow.Hidden,
                    textOverflow = TextOverflow.Ellipsis,
                    color = LabelTextColor
                }
            });
            section.Add(header);
            return section;
        }

        private static void AddTrackCard(VisualElement parent, string trackName, string kind, int count, string detail)
        {
            var card = new VisualElement
            {
                style =
                {
                    marginLeft = 12,
                    marginRight = 6,
                    marginTop = 5,
                    marginBottom = 5,
                    paddingTop = 7,
                    paddingBottom = 7,
                    paddingLeft = 9,
                    paddingRight = 9,
                    backgroundColor = count > 0 ? CardBackground : ListBackground,
                    borderTopWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1,
                    borderRightWidth = 1,
                    borderTopColor = BorderColor,
                    borderBottomColor = BorderColor,
                    borderLeftColor = BorderColor,
                    borderRightColor = BorderColor,
                    borderTopLeftRadius = 5,
                    borderTopRightRadius = 5,
                    borderBottomLeftRadius = 5,
                    borderBottomRightRadius = 5
                }
            };

            var top = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.Wrap,
                    alignItems = Align.Center,
                    marginBottom = 3
                }
            };
            top.Add(new Label(trackName)
            {
                tooltip = trackName,
                style =
                {
                    flexGrow = 1,
                    minWidth = 110,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    whiteSpace = WhiteSpace.Normal,
                    fontSize = 12
                }
            });
            top.Add(new Label($"{kind} / {count} item{(count == 1 ? string.Empty : "s")}")
            {
                style =
                {
                    color = MutedTextColor,
                    fontSize = 10,
                    whiteSpace = WhiteSpace.NoWrap,
                    marginLeft = 8
                }
            });

            card.Add(top);
            card.Add(new Label(detail)
            {
                tooltip = detail,
                style =
                {
                    color = string.IsNullOrEmpty(detail) ? MutedTextColor : LabelTextColor,
                    fontSize = 11,
                    whiteSpace = WhiteSpace.Normal
                }
            });
            parent.Add(card);
        }

        private static int CountSegments(AnimMontageSO montage, string trackId)
        {
            int count = 0;
            foreach (MontageSegment segment in montage.Segments)
            {
                if (segment != null && segment.TrackId == trackId)
                    count++;
            }
            return count;
        }

        private static int CountNotifies(AnimMontageSO montage, string trackId)
        {
            int count = 0;
            foreach (AnimNotifyPlacement notify in montage.Notifies)
            {
                if (notify != null && notify.TrackId == trackId)
                    count++;
            }
            return count;
        }

        private static int CountNotifyStates(AnimMontageSO montage, string trackId)
        {
            int count = 0;
            foreach (AnimNotifyStatePlacement state in montage.NotifyStates)
            {
                if (state != null && state.TrackId == trackId)
                    count++;
            }
            return count;
        }

        private static string BuildSegmentSummary(AnimMontageSO montage, string trackId, float currentTime)
        {
            foreach (MontageSegment segment in montage.Segments)
            {
                if (segment == null || segment.TrackId != trackId || !segment.ContainsTime(currentTime))
                    continue;

                string clipName = segment.Clip != null ? segment.Clip.name : "Missing Clip";
                return $"Active: {clipName}  {segment.StartTime:0.###}-{segment.EndTime:0.###}";
            }
            return "No active segment";
        }

        private static string BuildNotifySummary(AnimMontageSO montage, string trackId, float currentTime)
        {
            AnimNotifyPlacement next = null;
            foreach (AnimNotifyPlacement notify in montage.Notifies)
            {
                if (notify == null || notify.TrackId != trackId)
                    continue;
                if (Mathf.Abs(notify.Time - currentTime) <= 0.02f)
                    return $"At Cursor: {GetNotifyName(notify)} @ {notify.Time:0.###}";
                if (notify.Time >= currentTime && (next == null || notify.Time < next.Time))
                    next = notify;
            }
            return next != null ? $"Next: {GetNotifyName(next)} @ {next.Time:0.###}" : "No upcoming notify";
        }

        private static string BuildNotifyStateSummary(AnimMontageSO montage, string trackId, float currentTime)
        {
            foreach (AnimNotifyStatePlacement state in montage.NotifyStates)
            {
                if (state == null || state.TrackId != trackId || !state.ContainsTime(currentTime))
                    continue;
                return $"Active: {GetNotifyStateName(state)}  {state.StartTime:0.###}-{state.EndTime:0.###}";
            }
            return "No active state";
        }

        private static string GetNotifyName(AnimNotifyPlacement placement) =>
            placement.Notify != null ? placement.Notify.DisplayName : "Missing Notify";

        private static string GetNotifyStateName(AnimNotifyStatePlacement placement) =>
            placement.NotifyState != null ? placement.NotifyState.DisplayName : "Missing State";

        private void SelectCurrentPlayer()
        {
            if (selectedPlayer == null)
                return;
            Selection.activeGameObject = selectedPlayer.gameObject;
            EditorGUIUtility.PingObject(selectedPlayer.gameObject);
        }

        private void PingSelectedMontage()
        {
            if (selectedPlayer == null || selectedPlayer.CurrentMontage == null)
                return;
            Selection.activeObject = selectedPlayer.CurrentMontage;
            EditorGUIUtility.PingObject(selectedPlayer.CurrentMontage);
        }

        private void OpenSelectedMontage()
        {
            if (selectedPlayer != null && selectedPlayer.CurrentMontage != null)
                AnimationEditorWindow.Open(selectedPlayer.CurrentMontage);
        }

        private static string GetStateText(ObjectAnimMontagePlayer player)
        {
            if (player.IsPaused)
                return "Paused";
            if (player.IsPlaying)
                return "Playing";
            return player.CurrentMontage != null ? "Stopped" : "Idle";
        }

        private static Color GetStateColor(ObjectAnimMontagePlayer player)
        {
            if (player.IsPaused)
                return new Color(0.95f, 0.7f, 0.25f);
            if (player.IsPlaying)
                return new Color(0.35f, 0.8f, 0.45f);
            return MutedTextColor;
        }

        private static string GetHierarchyPath(Transform transform)
        {
            if (transform == null)
                return "Missing";

            string path = transform.name;
            Transform current = transform.parent;
            while (current != null)
            {
                path = current.name + "/" + path;
                current = current.parent;
            }
            return path;
        }

        private static VisualElement CreateRowBase() => new()
        {
            style =
            {
                flexDirection = FlexDirection.Row,
                alignItems = Align.Center,
                minHeight = 30,
                paddingLeft = 7,
                paddingRight = 7
            }
        };

        private static void AddCell(VisualElement row, string text, float grow, FontStyle style = FontStyle.Normal,
            Color? color = null)
        {
            var label = new Label(text)
            {
                tooltip = text,
                style =
                {
                    flexGrow = grow,
                    flexBasis = 0,
                    minWidth = 48,
                    unityFontStyleAndWeight = style,
                    overflow = Overflow.Hidden,
                    textOverflow = TextOverflow.Ellipsis,
                    whiteSpace = WhiteSpace.NoWrap,
                    fontSize = 11
                }
            };
            if (color.HasValue)
                label.style.color = color.Value;
            row.Add(label);
        }

        private static Button CreateButton(string text)
        {
            var button = new Button { text = text };
            button.style.height = 24;
            button.style.minWidth = 0;
            button.style.marginRight = 6;
            button.style.marginBottom = 6;
            button.style.paddingLeft = 8;
            button.style.paddingRight = 8;
            button.style.flexShrink = 0;
            return button;
        }

        private static Color GroupBackground => EditorGUIUtility.isProSkin
            ? new Color(0.19f, 0.19f, 0.19f)
            : new Color(0.94f, 0.94f, 0.94f);

        private static Color CardBackground => EditorGUIUtility.isProSkin
            ? new Color(0.22f, 0.22f, 0.22f)
            : new Color(0.98f, 0.98f, 0.98f);

        private static Color HeaderBackground => EditorGUIUtility.isProSkin
            ? new Color32(48, 53, 60, 255)
            : new Color32(216, 221, 228, 255);

        private static Color ListBackground => EditorGUIUtility.isProSkin
            ? new Color(0.13f, 0.13f, 0.13f)
            : new Color(0.9f, 0.9f, 0.9f);

        private static Color BorderColor => EditorGUIUtility.isProSkin
            ? new Color(0.08f, 0.08f, 0.08f)
            : new Color(0.62f, 0.62f, 0.62f);

        private static Color LabelTextColor => EditorGUIUtility.isProSkin
            ? new Color(0.86f, 0.86f, 0.86f)
            : new Color(0.12f, 0.12f, 0.12f);

        private static Color MutedTextColor => EditorGUIUtility.isProSkin
            ? new Color(0.66f, 0.66f, 0.66f)
            : new Color(0.35f, 0.35f, 0.35f);
    }
}
