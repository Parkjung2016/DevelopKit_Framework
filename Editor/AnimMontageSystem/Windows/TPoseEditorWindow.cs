using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors.AnimMontageSystem
{
    internal sealed class TPoseEditorWindow : EditorWindow
    {
        private Label selectionLabel;
        private Button applyAllButton;
        private ScrollView selectionList;
        private HelpBox status;
        private readonly List<Animator> selectedAnimators = new();
        private readonly HashSet<Animator> seenAnimators = new();
        private readonly List<Animator> foundAnimators = new();

        [MenuItem("PJDev/Animation/T-Pose Editor", priority = -9749)]
        private static void Open()
        {
            var window = GetWindow<TPoseEditorWindow>();
            window.titleContent = new GUIContent("T-Pose Editor");
            window.minSize = new Vector2(300, 200);
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.Clear();
            root.style.paddingLeft = root.style.paddingRight = 8;
            root.style.paddingTop = root.style.paddingBottom = 8;

            var toolbar = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            selectionLabel = new Label { style = { flexGrow = 1, minWidth = 0 } };
            toolbar.Add(selectionLabel);
            applyAllButton = new Button(ApplyAll) { text = "Apply All" };
            applyAllButton.style.flexShrink = 0;
            toolbar.Add(applyAllButton);
            root.Add(toolbar);

            selectionList = new ScrollView(ScrollViewMode.Vertical);
            selectionList.style.flexGrow = 1;
            selectionList.style.minHeight = 0;
            root.Add(selectionList);
            status = new HelpBox();
            root.Add(status);
            RefreshSelection();
        }

        private void OnEnable() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        private void OnDisable() => EditorApplication.playModeStateChanged -= OnPlayModeChanged;

        private void OnSelectionChange() => RefreshSelection();

        private void OnPlayModeChanged(PlayModeStateChange _) => RefreshSelection();

        private void RefreshSelection()
        {
            if (selectionList == null)
                return;

            selectionList.Clear();
            selectedAnimators.Clear();
            seenAnimators.Clear();
            int count = 0;
            bool canApply = !EditorApplication.isPlayingOrWillChangePlaymode;
            foreach (GameObject target in Selection.gameObjects)
            {
                if (target == null || EditorUtility.IsPersistent(target) || !target.scene.IsValid())
                    continue;

                count++;
                target.GetComponentsInChildren(true, foundAnimators);
                foreach (Animator animator in foundAnimators)
                {
                    if (!seenAnimators.Add(animator) || !TPoseRig.CanApply(animator))
                        continue;

                    selectedAnimators.Add(animator);
                    AddRow(animator, canApply);
                }
            }

            foundAnimators.Clear();
            selectionLabel.text = count > 0 ? $"{count} selected / {selectedAnimators.Count} rigs" : "No scene objects selected";
            if (count > 0 && selectedAnimators.Count == 0)
                selectionList.Add(new Label("No Humanoid rigs found."));
            applyAllButton.SetEnabled(canApply && selectedAnimators.Count > 0);
            status.style.display = DisplayStyle.None;
        }

        private void AddRow(Animator animator, bool canApply)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center,
                minHeight = 28, flexShrink = 0, paddingLeft = 4 } };
            string text = AnimationUtility.CalculateTransformPath(animator.transform, animator.transform.root);
            string rootName = animator.transform.root.name;
            text = string.IsNullOrEmpty(text) ? rootName : $"{rootName}/{text}";
            var label = new Label(text) { tooltip = text, style = { flexGrow = 1, minWidth = 0,
                overflow = Overflow.Hidden, whiteSpace = WhiteSpace.NoWrap, textOverflow = TextOverflow.Ellipsis } };
            row.Add(label);
            var ping = new Button(() =>
            {
                if (animator != null)
                    RevealInHierarchy(animator.gameObject);
            })
            {
                text = "Ping",
                tooltip = "Locate this rig in the Hierarchy without changing selection",
                style = { flexShrink = 0, minWidth = 48 }
            };
            row.Add(ping);
            var apply = new Button(() => ApplySingle(animator)) { text = "Apply", style = { flexShrink = 0, minWidth = 60 } };
            apply.SetEnabled(canApply);
            row.Add(apply);
            selectionList.Add(row);
        }

        private static void RevealInHierarchy(GameObject target)
        {
            const BindingFlags methods = BindingFlags.Public | BindingFlags.NonPublic;
            Type hierarchyType = typeof(EditorWindow).Assembly.GetType("UnityEditor.SceneHierarchyWindow");
            MethodInfo frameObject = hierarchyType?.GetMethod("FrameObject", methods | BindingFlags.Instance,
                null, new[] { typeof(EntityId), typeof(bool) }, null);
            if (frameObject != null)
            {
                try
                {
                    var hierarchy = hierarchyType.GetMethod("GetSceneHierarchyWindowToFocusForNewGameObjects",
                        methods | BindingFlags.Static, null, Type.EmptyTypes, null)?.Invoke(null, null) as EditorWindow;
                    if (hierarchy == null)
                    {
                        foreach (UnityEngine.Object window in Resources.FindObjectsOfTypeAll(hierarchyType))
                        {
                            if (window is EditorWindow existing)
                            {
                                hierarchy = existing;
                                break;
                            }
                        }
                    }

                    if (hierarchy != null)
                    {
                        // Hierarchy의 Frame은 부모를 펼치고 스크롤하지만 선택을 바꾸지 않습니다.
                        hierarchy.Focus();
                        frameObject.Invoke(hierarchy, new object[] { target.GetEntityId(), true });
                        return;
                    }
                }
                catch (TargetInvocationException)
                {
                    // Hierarchy 내부 API가 달라진 버전에서는 기본 Ping을 사용합니다.
                }
            }

            EditorGUIUtility.PingObject(target);
        }

        private bool CanApply()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !AnimationMode.InAnimationMode())
                return true;

            SetStatus("Exit Play Mode or animation preview before applying the pose.", HelpBoxMessageType.Warning);
            return false;
        }

        private void ApplySingle(Animator animator)
        {
            if (!CanApply())
                return;

            if (!TPoseRig.CanApply(animator))
            {
                SetStatus("No valid Humanoid Avatar with exposed bones found.", HelpBoxMessageType.Warning);
                return;
            }

            try
            {
                TPoseRig.Apply(animator);
                SetStatus($"T-Pose applied to {animator.gameObject.name}.", HelpBoxMessageType.Info);
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, HelpBoxMessageType.Error);
            }
        }

        private void ApplyAll()
        {
            if (!CanApply())
                return;

            if (selectedAnimators.Count == 0)
            {
                RefreshSelection();
                return;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            const string action = "Apply T-Pose to Selection";
            Undo.SetCurrentGroupName(action);
            int applied = 0;
            var failures = new List<string>();
            foreach (Animator animator in selectedAnimators)
            {
                if (!TPoseRig.CanApply(animator))
                {
                    failures.Add("A listed rig was removed or no longer has a valid Humanoid Avatar.");
                    continue;
                }

                try
                {
                    TPoseRig.Apply(animator);
                    applied++;
                }
                catch (Exception exception)
                {
                    failures.Add($"{animator.name}: {exception.Message}");
                }
            }

            if (applied > 0)
            {
                Undo.CollapseUndoOperations(group);
                Undo.IncrementCurrentGroup();
            }

            string message = $"T-Pose applied to {applied} rig(s).";
            if (failures.Count == 0)
                SetStatus(message, HelpBoxMessageType.Info);
            else
            {
                SetStatus($"{message} {failures.Count} failed.\n{failures[0]}", HelpBoxMessageType.Warning);
                status.tooltip = string.Join("\n", failures);
            }
        }

        private void SetStatus(string message, HelpBoxMessageType type)
        {
            status.text = message;
            status.tooltip = null;
            status.messageType = type;
            status.style.display = DisplayStyle.Flex;
        }
    }
}
