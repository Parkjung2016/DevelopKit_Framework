using System;
using System.Collections.Generic;
using System.Reflection;
using PJDev.DevelopKit.Framework.AnimMontageSystem.Runtime;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace PJDev.DevelopKit.Framework.Editors.AnimMontageSystem
{
    internal sealed partial class AnimationStateMachineEditorWindow
    {
        private void DrawTransitionRuleWorkspace(Rect rect)
        {
            AnimStateTransition transition = FindTransition(editingTransitionId);
            if (transition == null)
            {
                EditorGUI.DrawRect(rect, new Color(0.085f, 0.09f, 0.105f));
                EditorGUI.HelpBox(new Rect(16f, rect.y + 16f, Mathf.Max(120f, rect.width - 32f), 42f),
                    "Transition을 찾을 수 없습니다.", MessageType.Warning);
                return;
            }

            bool hasSelection = selectedRuleIds.Count > 0;
            GetPanelWidths(hasSelection, out float leftWidth, out float rightWidth);
            Rect parametersRect = new(rect.x, rect.y, leftWidth, rect.height);
            Rect graphRect = new(rect.x + leftWidth, rect.y,
                Mathf.Max(1f, rect.width - leftWidth - rightWidth), rect.height);
            Rect detailsRect = new(graphRect.xMax, rect.y, rightWidth, rect.height);

            HandlePanelResize(graphRect, leftWidth > 0f, rightWidth > 0f);
            if (leftWidth > 0f)
                DrawParameters(parametersRect);
            DrawRuleGraph(graphRect, transition);
            if (rightWidth > 0f)
                DrawRuleDetails(detailsRect, transition);
            DrawPanelSplitters(graphRect, leftWidth > 0f, rightWidth > 0f);
        }

        private void DrawRuleGraph(Rect rect, AnimStateTransition transition)
        {
            ruleViewportSize = rect.size;
            GUI.BeginGroup(rect);
            Rect localRect = new(0f, 0f, rect.width, rect.height);
            EditorGUI.DrawRect(localRect, GraphBackground);
            DrawGrid(localRect, graphGridSize * ruleZoom,
                new Color(1f, 1f, 1f, 0.03f), rulePan);
            DrawGrid(localRect, graphGridSize * ruleZoom * 5f,
                new Color(1f, 1f, 1f, 0.06f), rulePan);

            BuildRuleNodeRects(transition);
            Rect resultRect = ToRuleRect(transition.RuleResultPosition, RuleResultSize);
            DrawRuleConnections(transition, resultRect);

            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition == null || !ruleConditionRects.TryGetValue(condition, out Rect nodeRect))
                    continue;
                DrawRuleConditionNode(nodeRect, condition, selectedRuleIds.Contains(condition.Id));
            }

            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node == null || !ruleOperatorRects.TryGetValue(node.Id, out Rect nodeRect))
                    continue;
                DrawRuleOperatorNode(nodeRect, node, CountRuleInputs(transition, node.Id),
                    selectedRuleIds.Contains(node.Id));
            }

            DrawRuleResultNode(resultRect,
                string.IsNullOrEmpty(transition.RuleResultSourceId) ? 0 : 1,
                selectedRuleIds.Contains(RuleResultNodeId));
            DrawRuleSelectionBox();
            DrawRuleShortcutOverlay(localRect);
            HandleRuleGraphInput(localRect, transition, resultRect);
            GUI.EndGroup();
        }

        private void BuildRuleNodeRects(AnimStateTransition transition)
        {
            ruleConditionRects.Clear();
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition != null)
                    ruleConditionRects[condition] = ToRuleRect(GetRulePosition(condition, i), RuleNodeSize);
            }

            ruleOperatorRects.Clear();
            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node != null)
                    ruleOperatorRects[node.Id] = ToRuleRect(node.Position, RuleOperatorSize);
            }
        }

        private void DrawRuleConnections(AnimStateTransition transition, Rect resultRect)
        {
            Handles.BeginGUI();
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition == null || !ruleConditionRects.TryGetValue(condition, out Rect sourceRect))
                    continue;
                if (transition.RuleResultSourceId == condition.Id)
                    DrawRuleConnection(transition, condition.Id, string.Empty,
                        sourceRect, resultRect, selectedRuleIds.Contains(condition.Id));
                else if (!string.IsNullOrEmpty(condition.RuleTargetId))
                    DrawRuleConnection(transition, condition.Id, condition.RuleTargetId,
                        sourceRect, resultRect, selectedRuleIds.Contains(condition.Id));
            }

            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node == null || !ruleOperatorRects.TryGetValue(node.Id, out Rect sourceRect))
                    continue;
                if (transition.RuleResultSourceId == node.Id)
                    DrawRuleConnection(transition, node.Id, string.Empty,
                        sourceRect, resultRect, selectedRuleIds.Contains(node.Id));
                else if (!string.IsNullOrEmpty(node.TargetId))
                    DrawRuleConnection(transition, node.Id, node.TargetId,
                        sourceRect, resultRect, selectedRuleIds.Contains(node.Id));
            }

            if (!string.IsNullOrEmpty(connectingRuleSourceId)
                && TryGetRuleSourceRect(transition, connectingRuleSourceId, out Rect source))
            {
                Vector3 start = new(source.xMax, source.center.y);
                Vector3 end = Event.current.mousePosition;
                float tangent = Mathf.Max(55f, Mathf.Abs(end.x - start.x) * 0.4f);
                Color preview = new(1f, 0.72f, 0.2f);
                Handles.DrawBezier(start, end, start + Vector3.right * tangent,
                    end + Vector3.left * tangent, preview, null, 2.5f);
                Handles.DrawSolidDisc(start, Vector3.forward, 4f);
            }
            Handles.EndGUI();
        }

        private void DrawRuleConnection(
            AnimStateTransition transition,
            string sourceId,
            string targetId,
            Rect sourceRect,
            Rect resultRect,
            bool selected)
        {
            if (!TryGetRuleTargetRect(targetId, resultRect, out Rect targetRect))
                return;
            GetRuleInputSlot(transition, targetId, sourceId, out int slot, out int count);
            Vector3 start = new(sourceRect.xMax, sourceRect.center.y);
            Vector3 end = new(targetRect.xMin,
                targetRect.y + targetRect.height * (slot + 1f) / (count + 1f));
            float tangent = Mathf.Max(55f, Mathf.Abs(end.x - start.x) * 0.45f);
            Color color = selected ? new Color(1f, 0.72f, 0.2f) : new Color(0.52f, 0.67f, 0.86f);
            Vector3 startTangent = start + Vector3.right * tangent;
            Vector3 endTangent = end + Vector3.left * tangent;
            Handles.DrawBezier(start, end, startTangent, endTangent, color, null, selected ? 3f : 2.2f);
            DrawArrow(end, end - endTangent, color, 7f);
            Handles.color = color;
            Handles.DrawSolidDisc(start, Vector3.forward, 3.5f);
            Handles.DrawSolidDisc(end, Vector3.forward, 3.5f);
        }

        private bool TryGetRuleTargetRect(string targetId, Rect resultRect, out Rect rect)
        {
            if (string.IsNullOrEmpty(targetId))
            {
                rect = resultRect;
                return true;
            }
            return ruleOperatorRects.TryGetValue(targetId, out rect);
        }

        private void GetRuleInputSlot(
            AnimStateTransition transition,
            string targetId,
            string sourceId,
            out int slot,
            out int count)
        {
            slot = 0;
            count = 0;
            if (string.IsNullOrEmpty(targetId))
            {
                count = 1;
                return;
            }
            TryGetRuleSourceRect(transition, sourceId, out Rect selectedRect);
            float selectedY = selectedRect.center.y;

            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition == null || condition.RuleTargetId != targetId
                    || !ruleConditionRects.TryGetValue(condition, out Rect rect))
                    continue;
                count++;
                if (rect.center.y < selectedY
                    || Mathf.Approximately(rect.center.y, selectedY)
                    && string.CompareOrdinal(condition.Id, sourceId) < 0)
                    slot++;
            }
            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node == null || node.TargetId != targetId
                    || !ruleOperatorRects.TryGetValue(node.Id, out Rect rect))
                    continue;
                count++;
                if (rect.center.y < selectedY
                    || Mathf.Approximately(rect.center.y, selectedY)
                    && string.CompareOrdinal(node.Id, sourceId) < 0)
                    slot++;
            }
            count = Mathf.Max(1, count);
        }

        private static void DrawRuleConditionNode(Rect rect, AnimStateCondition condition, bool selected)
        {
            Color border = selected ? SelectionColor : new Color(0f, 0f, 0f, 0.75f);
            Color bodyColor = condition.Source == AnimStateConditionSource.OwnerMember
                ? OwnerNodeColor
                : ParameterNodeColor;
            EditorGUI.DrawRect(rect, border);
            Rect body = new(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f);
            EditorGUI.DrawRect(body, bodyColor);
            Rect header = new(body.x, body.y, body.width, Mathf.Min(27f, body.height));
            EditorGUI.DrawRect(header, Color.Lerp(bodyColor, Color.black, 0.2f));
            string source = condition.Source == AnimStateConditionSource.OwnerMember ? "OWNER" : "PARAMETER";
            GUI.Label(new Rect(header.x + 8f, header.y + 4f, header.width - 16f, 19f),
                source, EditorStyles.miniBoldLabel);
            if (body.height >= 52f)
            {
                string label = GetRuleConditionLabel(condition);
                GUI.Label(new Rect(body.x + 8f, body.y + 32f, body.width - 16f, body.height - 36f),
                    new GUIContent(label, label), WrappedMiniLabel);
            }
            EditorGUI.DrawRect(new Rect(rect.xMax - 4f, rect.center.y - 4f, 8f, 8f),
                selected ? new Color(1f, 0.72f, 0.2f) : new Color(0.62f, 0.76f, 0.96f));
        }

        private static void DrawRuleOperatorNode(
            Rect rect,
            AnimStateRuleNode node,
            int inputCount,
            bool selected)
        {
            Color border = selected ? SelectionColor : new Color(0f, 0f, 0f, 0.8f);
            Color body = node.Operation switch
            {
                AnimStateRuleOperator.Or => new Color(0.34f, 0.23f, 0.42f),
                AnimStateRuleOperator.Not => new Color(0.42f, 0.24f, 0.22f),
                _ => new Color(0.28f, 0.31f, 0.34f)
            };
            EditorGUI.DrawRect(rect, border);
            Rect inner = new(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f);
            EditorGUI.DrawRect(inner, body);
            GUI.Label(new Rect(inner.x + 8f, inner.y + 6f, inner.width - 16f, 21f),
                node.Operation.ToString().ToUpperInvariant(), CenteredBoldLabel);
            GUI.Label(new Rect(inner.x + 8f, inner.y + 30f, inner.width - 16f, 18f),
                node.Operation == AnimStateRuleOperator.Not
                    ? $"{inputCount}/1 input"
                    : $"{inputCount} inputs",
                CenteredMiniLabel);
            EditorGUI.DrawRect(new Rect(rect.xMin - 4f, rect.center.y - 4f, 8f, 8f),
                new Color(0.82f, 0.82f, 0.86f));
            EditorGUI.DrawRect(new Rect(rect.xMax - 4f, rect.center.y - 4f, 8f, 8f),
                selected ? new Color(1f, 0.72f, 0.2f) : new Color(0.82f, 0.82f, 0.86f));
        }

        private static void DrawRuleResultNode(Rect rect, int inputCount, bool selected)
        {
            EditorGUI.DrawRect(rect, selected ? SelectionColor : new Color(0f, 0f, 0f, 0.8f));
            Rect body = new(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f);
            EditorGUI.DrawRect(body, ResultNodeColor);
            GUI.Label(new Rect(body.x + 8f, body.y + 7f, body.width - 16f, 20f),
                "RESULT", EditorStyles.boldLabel);
            GUI.Label(new Rect(body.x + 8f, body.y + 31f, body.width - 16f, 22f),
                inputCount == 0 ? "Timing only" : $"All {inputCount} inputs must pass",
                EditorStyles.miniLabel);
            EditorGUI.DrawRect(new Rect(rect.xMin - 4f, rect.center.y - 4f, 8f, 8f),
                new Color(0.56f, 0.9f, 0.62f));
        }

        private void DrawRuleDetails(Rect rect, AnimStateTransition transition)
        {
            EditorGUI.DrawRect(rect, PanelBackground);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), new Color(0f, 0f, 0f, 0.6f));
            GUILayout.BeginArea(new Rect(rect.x + 12f, rect.y + 10f,
                Mathf.Max(1f, rect.width - 24f), rect.height - 20f));
            GUILayout.Label("Rule Details", EditorStyles.boldLabel);

            if (selectedRuleIds.Count > 1)
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField($"{selectedRuleIds.Count} Nodes Selected",
                    EditorStyles.largeLabel);
                GUILayout.EndArea();
                return;
            }

            if (selectedRuleIds.Count == 1 && selectedRuleIds.Contains(RuleResultNodeId))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("Result", EditorStyles.largeLabel);
                EditorGUILayout.LabelField("Input",
                    GetRuleSourceDisplayName(transition, transition.RuleResultSourceId));
                GUILayout.EndArea();
                return;
            }

            AnimStateRuleNode selectedNode = FindRuleNode(transition, selectedRuleNodeId);
            if (selectedNode != null)
            {
                DrawRuleOperatorDetails(transition, selectedNode);
                GUILayout.EndArea();
                return;
            }

            if (selectedRuleConditionIndex >= 0
                && selectedRuleConditionIndex < transition.Conditions.Count)
            {
                GUILayout.Label($"Condition {selectedRuleConditionIndex + 1}", EditorStyles.miniBoldLabel);
                ruleScroll = EditorGUILayout.BeginScrollView(ruleScroll);
                DrawRuleCondition(transition, selectedRuleConditionIndex,
                    transition.Conditions[selectedRuleConditionIndex]);
                EditorGUILayout.EndScrollView();
            }
            else
            {
                EditorGUILayout.HelpBox(
                    transition.Conditions.Count == 0 && transition.RuleNodes.Count == 0
                        ? "우클릭하거나 상단 + Node 버튼으로 Rule을 추가하세요."
                        : "편집할 조건 또는 논리 노드를 선택하세요.",
                    MessageType.None);
            }
            GUILayout.EndArea();
        }

        private static string GetRuleSourceDisplayName(
            AnimStateTransition transition,
            string sourceId)
        {
            if (string.IsNullOrEmpty(sourceId))
                return "None";
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition?.Id == sourceId)
                    return GetRuleConditionLabel(condition);
            }
            AnimStateRuleNode node = FindRuleNode(transition, sourceId);
            return node != null ? node.Operation.ToString().ToUpperInvariant() : "Missing";
        }

        private void DrawRuleOperatorDetails(
            AnimStateTransition transition,
            AnimStateRuleNode node)
        {
            GUILayout.Label("Boolean", EditorStyles.miniBoldLabel);
            AnimStateRuleOperator next = (AnimStateRuleOperator)EditorGUILayout.EnumPopup(
                "Operation", node.Operation);
            if (next != node.Operation)
            {
                Undo.RecordObject(stateMachine, "Change Rule Operation");
                node.Operation = next;
                if (next == AnimStateRuleOperator.Not)
                    KeepSingleRuleInput(transition, node.Id);
                Save();
            }

            int inputCount = CountRuleInputs(transition, node.Id);
            EditorGUILayout.LabelField("Inputs", next == AnimStateRuleOperator.Not
                ? $"{inputCount} / 1"
                : inputCount.ToString());
            EditorGUILayout.Space(8f);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Remove Node", GUILayout.Height(25f)))
            {
                Undo.RecordObject(stateMachine, "Remove Rule Node");
                transition.RemoveRuleNode(node.Id);
                selectedRuleIds.Remove(node.Id);
                UpdateRulePrimaryFromSelection(transition);
                Save();
                GUIUtility.ExitGUI();
            }
        }

        private static void DrawRuleShortcutOverlay(Rect rect)
        {
            const string text = "Wheel Zoom  |  RMB Pan  |  Box Select  |  Ctrl+C/V  |  Ctrl+A  |  F Frame  |  Del";
            float width = Mathf.Min(rect.width - 16f,
                EditorStyles.miniLabel.CalcSize(new GUIContent(text)).x + 18f);
            if (width <= 24f)
                return;
            Rect overlay = new(8f, rect.height - 27f, width, 20f);
            EditorGUI.DrawRect(overlay, new Color(0.04f, 0.045f, 0.055f, 0.9f));
            GUI.Label(overlay, text, CenteredMiniLabel);
        }

        private void HandleRuleGraphInput(Rect rect, AnimStateTransition transition, Rect resultRect)
        {
            Event evt = Event.current;
            if (EditorApplication.isPlaying)
                return;

            if (evt.type == EventType.MouseLeaveWindow)
            {
                CancelRuleGraphInteractions();
                Repaint();
                return;
            }
            if (!rect.Contains(evt.mousePosition))
            {
                if (ruleBoxSelecting || draggingRuleSelection
                    || !string.IsNullOrEmpty(connectingRuleSourceId) || ruleRightMousePressed)
                {
                    CancelRuleGraphInteractions();
                    Repaint();
                }
                return;
            }

            if (evt.type == EventType.ScrollWheel)
            {
                ZoomRuleAt(evt.mousePosition, -evt.delta.y * 0.05f);
                evt.Use();
                Repaint();
                return;
            }

            if (evt.type == EventType.MouseDown && evt.button == 1)
            {
                ruleRightMousePressed = true;
                ruleRightMousePanning = false;
                ruleRightMouseDown = evt.mousePosition;
                ruleRightMouseLast = evt.mousePosition;
                evt.Use();
                return;
            }
            if (evt.type == EventType.MouseDrag && evt.button == 1 && ruleRightMousePressed)
            {
                if (!ruleRightMousePanning && (evt.mousePosition - ruleRightMouseDown).sqrMagnitude >= 16f)
                    ruleRightMousePanning = true;
                if (ruleRightMousePanning)
                    rulePan += evt.mousePosition - ruleRightMouseLast;
                ruleRightMouseLast = evt.mousePosition;
                evt.Use();
                Repaint();
                return;
            }
            if (evt.type == EventType.MouseUp && evt.button == 1 && ruleRightMousePressed)
            {
                bool showMenu = !ruleRightMousePanning;
                ruleRightMousePressed = false;
                ruleRightMousePanning = false;
                if (showMenu)
                    ShowAddRuleConditionMenu(transition, RuleScreenToGraph(evt.mousePosition));
                evt.Use();
                return;
            }

            if (evt.type == EventType.MouseDown && evt.button == 0)
            {
                if (TryGetRuleOutputAt(transition, evt.mousePosition, out string sourceId))
                {
                    if (!selectedRuleIds.Contains(sourceId))
                        SelectOnlyRuleItem(transition, sourceId);
                    else
                        SetPrimaryRuleItem(transition, sourceId);
                    connectingRuleSourceId = sourceId;
                    evt.Use();
                    Repaint();
                    return;
                }

                if (TryGetRuleItemAt(transition, resultRect, evt.mousePosition, out string itemId))
                {
                    bool toggle = evt.control || evt.command || evt.shift;
                    if (UpdateRuleClickedSelection(transition, itemId, toggle))
                    {
                        FinishMoveUndo();
                        CaptureRuleDragStarts(transition);
                        draggingRuleSelection = true;
                        ruleDragStartMouse = RuleScreenToGraph(evt.mousePosition);
                    }
                    evt.Use();
                    Repaint();
                    return;
                }

                bool additive = evt.control || evt.command || evt.shift;
                if (!additive)
                    ClearRuleSelection();
                ruleBoxSelecting = true;
                ruleBoxSelectionAdditive = additive;
                ruleBoxStart = evt.mousePosition;
                ruleBoxEnd = evt.mousePosition;
                GUI.FocusControl(null);
                evt.Use();
                Repaint();
                return;
            }

            if (evt.type == EventType.MouseDrag && evt.button == 0)
            {
                if (!string.IsNullOrEmpty(connectingRuleSourceId))
                {
                    evt.Use();
                    Repaint();
                    return;
                }

                if (draggingRuleSelection)
                {
                    Vector2 delta = RuleScreenToGraph(evt.mousePosition) - ruleDragStartMouse;
                    if (WillMoveSelectedRuleItems(transition, delta))
                    {
                        BeginMoveUndo(selectedRuleIds.Count > 1
                            ? "Move Rule Nodes"
                            : "Move Rule Node");
                        MoveSelectedRuleItems(transition, delta);
                        Save();
                    }
                    evt.Use();
                    return;
                }

                if (ruleBoxSelecting)
                {
                    ruleBoxEnd = evt.mousePosition;
                    evt.Use();
                    Repaint();
                    return;
                }
            }

            if (evt.type == EventType.MouseUp && evt.button == 0)
            {
                if (!string.IsNullOrEmpty(connectingRuleSourceId))
                {
                    TryFinishRuleConnection(transition, resultRect, evt.mousePosition);
                    connectingRuleSourceId = null;
                    evt.Use();
                    Repaint();
                    return;
                }

                if (draggingRuleSelection)
                {
                    FinishMoveUndo();
                    draggingRuleSelection = false;
                    ruleDragStartPositions.Clear();
                    evt.Use();
                    return;
                }

                if (ruleBoxSelecting)
                {
                    FinishRuleBoxSelection(transition, resultRect);
                    ruleBoxSelecting = false;
                    evt.Use();
                    Repaint();
                }
            }
        }

        private bool TryGetRuleItemAt(
            AnimStateTransition transition,
            Rect resultRect,
            Vector2 mouse,
            out string itemId)
        {
            for (int i = transition.RuleNodes.Count - 1; i >= 0; i--)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node != null && ruleOperatorRects.TryGetValue(node.Id, out Rect rect)
                    && rect.Contains(mouse))
                {
                    itemId = node.Id;
                    return true;
                }
            }
            for (int i = transition.Conditions.Count - 1; i >= 0; i--)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition != null && ruleConditionRects.TryGetValue(condition, out Rect rect)
                    && rect.Contains(mouse))
                {
                    itemId = condition.Id;
                    return true;
                }
            }
            if (resultRect.Contains(mouse))
            {
                itemId = RuleResultNodeId;
                return true;
            }
            itemId = null;
            return false;
        }

        private bool UpdateRuleClickedSelection(
            AnimStateTransition transition,
            string itemId,
            bool toggle)
        {
            if (toggle)
            {
                if (!selectedRuleIds.Add(itemId))
                {
                    selectedRuleIds.Remove(itemId);
                    UpdateRulePrimaryFromSelection(transition);
                    return false;
                }
            }
            else if (!selectedRuleIds.Contains(itemId))
            {
                selectedRuleIds.Clear();
                selectedRuleIds.Add(itemId);
            }

            SetPrimaryRuleItem(transition, itemId);
            return selectedRuleIds.Contains(itemId);
        }

        private void SelectOnlyRuleItem(AnimStateTransition transition, string itemId)
        {
            selectedRuleIds.Clear();
            if (!string.IsNullOrEmpty(itemId))
                selectedRuleIds.Add(itemId);
            SetPrimaryRuleItem(transition, itemId);
        }

        private void SetPrimaryRuleItem(AnimStateTransition transition, string itemId)
        {
            selectedRuleConditionIndex = -1;
            selectedRuleNodeId = null;
            if (string.IsNullOrEmpty(itemId) || itemId == RuleResultNodeId)
                return;

            AnimStateRuleNode node = FindRuleNode(transition, itemId);
            if (node != null)
            {
                selectedRuleNodeId = node.Id;
                return;
            }

            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                if (transition.Conditions[i]?.Id == itemId)
                {
                    selectedRuleConditionIndex = i;
                    return;
                }
            }
        }

        private void UpdateRulePrimaryFromSelection(AnimStateTransition transition)
        {
            foreach (string itemId in selectedRuleIds)
            {
                SetPrimaryRuleItem(transition, itemId);
                return;
            }
            SetPrimaryRuleItem(transition, null);
        }

        private void ClearRuleSelection()
        {
            selectedRuleIds.Clear();
            selectedRuleConditionIndex = -1;
            selectedRuleNodeId = null;
        }

        private void CaptureRuleDragStarts(AnimStateTransition transition)
        {
            ruleDragStartPositions.Clear();
            foreach (string itemId in selectedRuleIds)
            {
                if (TryGetRuleItemPosition(transition, itemId, out Vector2 position))
                    ruleDragStartPositions[itemId] = position;
            }
        }

        private bool TryGetRuleItemPosition(
            AnimStateTransition transition,
            string itemId,
            out Vector2 position)
        {
            if (itemId == RuleResultNodeId)
            {
                position = transition.RuleResultPosition;
                return true;
            }
            AnimStateRuleNode node = FindRuleNode(transition, itemId);
            if (node != null)
            {
                position = node.Position;
                return true;
            }
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition?.Id != itemId)
                    continue;
                position = GetRulePosition(condition, i);
                return true;
            }
            position = default;
            return false;
        }

        private void SetRuleItemPosition(
            AnimStateTransition transition,
            string itemId,
            Vector2 position)
        {
            position = SnapRulePosition(position);
            if (itemId == RuleResultNodeId)
            {
                transition.RuleResultPosition = position;
                return;
            }
            AnimStateRuleNode node = FindRuleNode(transition, itemId);
            if (node != null)
            {
                node.Position = position;
                return;
            }
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition?.Id == itemId)
                {
                    condition.RulePosition = position;
                    return;
                }
            }
        }

        private void MoveSelectedRuleItems(AnimStateTransition transition, Vector2 delta)
        {
            foreach (KeyValuePair<string, Vector2> item in ruleDragStartPositions)
                SetRuleItemPosition(transition, item.Key, item.Value + delta);
        }

        private bool WillMoveSelectedRuleItems(AnimStateTransition transition, Vector2 delta)
        {
            foreach (KeyValuePair<string, Vector2> item in ruleDragStartPositions)
            {
                if (TryGetRuleItemPosition(transition, item.Key, out Vector2 current)
                    && current != SnapRulePosition(item.Value + delta))
                    return true;
            }
            return false;
        }

        private void DrawRuleSelectionBox()
        {
            if (!ruleBoxSelecting || Event.current.type != EventType.Repaint)
                return;
            Rect rect = GetRuleSelectionRect();
            EditorGUI.DrawRect(rect, new Color(0.2f, 0.55f, 0.95f, 0.12f));
            Handles.BeginGUI();
            Handles.DrawSolidRectangleWithOutline(rect, Color.clear,
                new Color(0.35f, 0.7f, 1f, 0.9f));
            Handles.EndGUI();
        }

        private Rect GetRuleSelectionRect() => Rect.MinMaxRect(
            Mathf.Min(ruleBoxStart.x, ruleBoxEnd.x),
            Mathf.Min(ruleBoxStart.y, ruleBoxEnd.y),
            Mathf.Max(ruleBoxStart.x, ruleBoxEnd.x),
            Mathf.Max(ruleBoxStart.y, ruleBoxEnd.y));

        private void FinishRuleBoxSelection(AnimStateTransition transition, Rect resultRect)
        {
            Rect selection = GetRuleSelectionRect();
            if (selection.width < 3f && selection.height < 3f)
                return;
            if (!ruleBoxSelectionAdditive)
                ClearRuleSelection();

            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition != null && ruleConditionRects.TryGetValue(condition, out Rect rect)
                    && selection.Overlaps(rect, true))
                    selectedRuleIds.Add(condition.Id);
            }
            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node != null && ruleOperatorRects.TryGetValue(node.Id, out Rect rect)
                    && selection.Overlaps(rect, true))
                    selectedRuleIds.Add(node.Id);
            }
            if (selection.Overlaps(resultRect, true))
                selectedRuleIds.Add(RuleResultNodeId);
            UpdateRulePrimaryFromSelection(transition);
        }

        private bool TryGetRuleOutputAt(
            AnimStateTransition transition,
            Vector2 mouse,
            out string sourceId)
        {
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition != null && ruleConditionRects.TryGetValue(condition, out Rect rect)
                    && new Rect(rect.xMax - 9f, rect.center.y - 9f, 18f, 18f).Contains(mouse))
                {
                    sourceId = condition.Id;
                    return true;
                }
            }

            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node != null && ruleOperatorRects.TryGetValue(node.Id, out Rect rect)
                    && new Rect(rect.xMax - 9f, rect.center.y - 9f, 18f, 18f).Contains(mouse))
                {
                    sourceId = node.Id;
                    return true;
                }
            }

            sourceId = null;
            return false;
        }

        private void TryFinishRuleConnection(
            AnimStateTransition transition,
            Rect resultRect,
            Vector2 mouse)
        {
            string targetId = null;
            bool hasTarget = resultRect.Contains(mouse);
            if (!hasTarget)
            {
                foreach (KeyValuePair<string, Rect> item in ruleOperatorRects)
                {
                    if (!item.Value.Contains(mouse))
                        continue;
                    targetId = item.Key;
                    hasTarget = true;
                    break;
                }
            }
            if (!hasTarget || targetId == connectingRuleSourceId
                || WouldCreateRuleCycle(transition, connectingRuleSourceId, targetId))
                return;

            Undo.RecordObject(stateMachine, "Connect Rule Nodes");
            if (string.IsNullOrEmpty(targetId))
            {
                SetRuleSourceTarget(transition, connectingRuleSourceId, string.Empty);
                transition.RuleResultSourceId = connectingRuleSourceId;
            }
            else
            {
                if (transition.RuleResultSourceId == connectingRuleSourceId)
                    transition.RuleResultSourceId = string.Empty;
                AnimStateRuleNode target = FindRuleNode(transition, targetId);
                if (target?.Operation == AnimStateRuleOperator.Not)
                    DisconnectOtherRuleInputs(transition, targetId, connectingRuleSourceId);
                SetRuleSourceTarget(transition, connectingRuleSourceId, targetId);
            }
            Save();
        }

        private static bool WouldCreateRuleCycle(
            AnimStateTransition transition,
            string sourceId,
            string targetId)
        {
            string current = targetId;
            int remaining = transition.RuleNodes.Count + 1;
            while (!string.IsNullOrEmpty(current) && remaining-- > 0)
            {
                if (current == sourceId)
                    return true;
                AnimStateRuleNode node = FindRuleNode(transition, current);
                if (node == null)
                    return false;
                current = node.TargetId;
            }
            return !string.IsNullOrEmpty(current);
        }

        private static void SetRuleSourceTarget(
            AnimStateTransition transition,
            string sourceId,
            string targetId)
        {
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition?.Id != sourceId)
                    continue;
                condition.RuleTargetId = targetId;
                return;
            }

            AnimStateRuleNode node = FindRuleNode(transition, sourceId);
            if (node != null)
                node.TargetId = targetId;
        }

        private static void DisconnectOtherRuleInputs(
            AnimStateTransition transition,
            string targetId,
            string keepSourceId)
        {
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition != null && condition.Id != keepSourceId
                    && condition.RuleTargetId == targetId)
                    condition.RuleTargetId = string.Empty;
            }
            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node != null && node.Id != keepSourceId && node.TargetId == targetId)
                    node.TargetId = string.Empty;
            }
        }

        private static void KeepSingleRuleInput(AnimStateTransition transition, string targetId)
        {
            string keep = null;
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition == null || condition.RuleTargetId != targetId)
                    continue;
                if (keep == null)
                    keep = condition.Id;
                else
                    condition.RuleTargetId = string.Empty;
            }
            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node == null || node.TargetId != targetId)
                    continue;
                if (keep == null)
                    keep = node.Id;
                else
                    node.TargetId = string.Empty;
            }
        }

        private bool TryGetRuleSourceRect(
            AnimStateTransition transition,
            string sourceId,
            out Rect rect)
        {
            if (ruleOperatorRects.TryGetValue(sourceId, out rect))
                return true;
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition?.Id == sourceId)
                    return ruleConditionRects.TryGetValue(condition, out rect);
            }
            rect = default;
            return false;
        }

        private static AnimStateRuleNode FindRuleNode(
            AnimStateTransition transition,
            string nodeId)
        {
            if (transition == null || string.IsNullOrEmpty(nodeId))
                return null;
            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node?.Id == nodeId)
                    return node;
            }
            return null;
        }

        private static int CountRuleInputs(AnimStateTransition transition, string targetId)
        {
            int count = 0;
            for (int i = 0; i < transition.Conditions.Count; i++)
                if (transition.Conditions[i]?.RuleTargetId == targetId)
                    count++;
            for (int i = 0; i < transition.RuleNodes.Count; i++)
                if (transition.RuleNodes[i]?.TargetId == targetId)
                    count++;
            return count;
        }

        private Vector2 GetRulePosition(AnimStateCondition condition, int index)
        {
            return condition.RulePosition == Vector2.zero
                ? GetDefaultRulePosition(index)
                : condition.RulePosition;
        }

        private int GetRuleConditionIndex(AnimStateTransition transition, AnimStateCondition condition)
        {
            for (int i = 0; i < transition.Conditions.Count; i++)
                if (ReferenceEquals(transition.Conditions[i], condition))
                    return i;
            return -1;
        }

        private Rect ToRuleRect(Vector2 graphPosition, Vector2 size) =>
            new(rulePan + graphPosition * ruleZoom, size * ruleZoom);

        private Vector2 RuleScreenToGraph(Vector2 screenPosition) =>
            (screenPosition - rulePan) / ruleZoom;

        private void ZoomRuleAt(Vector2 screenPosition, float amount)
        {
            Vector2 graphPosition = RuleScreenToGraph(screenPosition);
            ruleZoom = Mathf.Clamp(ruleZoom + amount, MinimumGraphZoom, MaximumGraphZoom);
            rulePan = screenPosition - graphPosition * ruleZoom;
        }

        private Vector2 SnapRulePosition(Vector2 position) => snapToGrid
            ? new Vector2(Mathf.Round(position.x / graphGridSize) * graphGridSize,
                Mathf.Round(position.y / graphGridSize) * graphGridSize)
            : position;

        private void FrameRuleGraph(AnimStateTransition transition)
        {
            Vector2 min = transition.RuleResultPosition;
            Vector2 max = min + RuleResultSize;
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition == null)
                    continue;
                Vector2 position = GetRulePosition(condition, i);
                min = Vector2.Min(min, position);
                max = Vector2.Max(max, position + RuleNodeSize);
            }
            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node == null)
                    continue;
                min = Vector2.Min(min, node.Position);
                max = Vector2.Max(max, node.Position + RuleOperatorSize);
            }
            Vector2 available = new(Mathf.Max(1f, ruleViewportSize.x - 100f),
                Mathf.Max(1f, ruleViewportSize.y - 100f));
            Vector2 size = max - min;
            ruleZoom = Mathf.Clamp(Mathf.Min(available.x / Mathf.Max(1f, size.x),
                available.y / Mathf.Max(1f, size.y)), MinimumGraphZoom, MaximumGraphZoom);
            rulePan = ruleViewportSize * 0.5f - (min + max) * 0.5f * ruleZoom;
            Repaint();
        }

        private static string GetRuleConditionLabel(AnimStateCondition condition)
        {
            if (condition == null)
                return "Missing Condition";

            string target;
            if (condition.Source == AnimStateConditionSource.Parameter)
            {
                target = string.IsNullOrEmpty(condition.Parameter)
                    ? "Parameter not selected"
                    : condition.Parameter;
            }
            else
            {
                if (string.IsNullOrEmpty(condition.OwnerType))
                    return "Owner type not selected";
                string member = GetOwnerMemberDisplayName(condition.OwnerMember);
                Type type = Type.GetType(condition.OwnerType, false);
                target = $"{type?.Name ?? "Missing Type"}.{member}";
            }

            if (condition.ValueType is AnimStateParameterType.Bool or AnimStateParameterType.Trigger)
                return $"{target} is {(condition.Mode == AnimStateConditionMode.IfNot ? "False" : "True")}";

            string comparison = condition.Mode switch
            {
                AnimStateConditionMode.Greater => ">",
                AnimStateConditionMode.GreaterOrEqual => ">=",
                AnimStateConditionMode.Less => "<",
                AnimStateConditionMode.LessOrEqual => "<=",
                AnimStateConditionMode.NotEqual => "!=",
                _ => "=="
            };
            string value = condition.ValueType == AnimStateParameterType.Int
                ? Mathf.RoundToInt(condition.Threshold).ToString()
                : condition.Threshold.ToString("0.###");
            return $"{target} {comparison} {value}";
        }

        private void DrawRuleCondition(AnimStateTransition transition, int index, AnimStateCondition condition)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    AnimStateConditionSource nextSource = (AnimStateConditionSource)EditorGUILayout.EnumPopup(
                        "Source", condition.Source);
                    if (GUILayout.Button(new GUIContent("-", "Remove condition"), GUILayout.Width(24f)))
                    {
                        Undo.RecordObject(stateMachine, "Remove Transition Condition");
                        selectedRuleIds.Remove(condition.Id);
                        transition.RemoveConditionAt(index);
                        UpdateRulePrimaryFromSelection(transition);
                        Save();
                        GUIUtility.ExitGUI();
                    }
                    if (nextSource != condition.Source)
                    {
                        Undo.RecordObject(stateMachine, "Change Transition Condition Source");
                        condition.Source = nextSource;
                        Save();
                    }
                }

                if (condition.Source == AnimStateConditionSource.OwnerMember)
                    DrawOwnerCondition(condition);
                else
                    DrawParameterCondition(condition);
            }
        }

        private void DrawParameterCondition(AnimStateCondition condition)
        {
            string[] names = GetParameterNames();
            if (names.Length == 0)
            {
                EditorGUILayout.HelpBox("Parameters 패널에서 Parameter를 먼저 추가하세요.", MessageType.Info);
                return;
            }

            int parameterIndex = Mathf.Max(0, Array.IndexOf(names, condition.Parameter));
            int nextIndex = EditorGUILayout.Popup("Parameter", parameterIndex, names);
            AnimStateParameter parameter = FindParameter(names[nextIndex]);
            AnimStateConditionMode nextMode = DrawConditionMode(parameter, condition.Mode);
            float nextThreshold = condition.Threshold;
            if (parameter?.Type == AnimStateParameterType.Float)
                nextThreshold = EditorGUILayout.FloatField("Value", nextThreshold);
            else if (parameter?.Type == AnimStateParameterType.Int)
                nextThreshold = EditorGUILayout.IntField("Value", Mathf.RoundToInt(nextThreshold));

            if (condition.Parameter == names[nextIndex] && condition.Mode == nextMode
                && Mathf.Approximately(condition.Threshold, nextThreshold))
                return;
            Undo.RecordObject(stateMachine, "Edit Parameter Condition");
            condition.Parameter = names[nextIndex];
            condition.ValueType = parameter?.Type ?? AnimStateParameterType.Float;
            condition.Mode = nextMode;
            condition.Threshold = nextThreshold;
            Save();
        }

        private void DrawOwnerCondition(AnimStateCondition condition)
        {
            Type ownerType = string.IsNullOrEmpty(condition.OwnerType)
                ? null
                : Type.GetType(condition.OwnerType, false);
            EditorGUILayout.LabelField("Owner Component", EditorStyles.miniBoldLabel);
            string typeLabel = ownerType != null
                ? ownerType.Name
                : "Select Component...";
            if (GUILayout.Button(new GUIContent(typeLabel,
                    ownerType?.FullName ?? "Search MonoBehaviour components"), GUILayout.Height(24f)))
                ShowOwnerTypeMenu(condition, GUILayoutUtility.GetLastRect());
            if (ownerType != null && !string.IsNullOrEmpty(ownerType.Namespace))
                EditorGUILayout.LabelField(ownerType.Namespace, EditorStyles.miniLabel);

            using (new EditorGUI.DisabledScope(ownerType == null))
            {
                string memberLabel = GetOwnerMemberDisplayName(condition.OwnerMember);
                if (GUILayout.Button(new GUIContent(memberLabel, condition.OwnerMember), GUILayout.Height(22f)))
                    ShowOwnerMemberMenu(condition, ownerType);
            }

            if (ownerType == null || string.IsNullOrEmpty(condition.OwnerMember))
            {
                EditorGUILayout.HelpBox("Owner 컴포넌트와 값을 읽을 멤버를 선택하세요.", MessageType.None);
                return;
            }

            EditorGUILayout.LabelField("Value Type", condition.ValueType.ToString());
            AnimStateParameter pseudoParameter = new() { Type = condition.ValueType };
            AnimStateConditionMode nextMode = DrawConditionMode(pseudoParameter, condition.Mode);
            float nextThreshold = condition.Threshold;
            if (condition.ValueType == AnimStateParameterType.Float)
                nextThreshold = EditorGUILayout.FloatField("Value", nextThreshold);
            else if (condition.ValueType == AnimStateParameterType.Int)
                nextThreshold = EditorGUILayout.IntField("Value", Mathf.RoundToInt(nextThreshold));
            if (nextMode == condition.Mode && Mathf.Approximately(nextThreshold, condition.Threshold))
                return;

            Undo.RecordObject(stateMachine, "Edit Owner Condition");
            condition.Mode = nextMode;
            condition.Threshold = nextThreshold;
            Save();
        }

        private void ShowAddRuleConditionMenu(AnimStateTransition transition, Vector2? graphPosition = null)
        {
            GenericMenu menu = new();
            if (stateMachine.Parameters.Count > 0)
            {
                menu.AddItem(new GUIContent("Condition/Parameter"), false, () =>
                {
                    AnimStateParameter parameter = stateMachine.Parameters[0];
                    Undo.RecordObject(stateMachine, "Add Parameter Condition");
                    transition.AddCondition(new AnimStateCondition
                    {
                        Source = AnimStateConditionSource.Parameter,
                        Parameter = parameter.Name,
                        ValueType = parameter.Type,
                        Mode = parameter.Type is AnimStateParameterType.Bool or AnimStateParameterType.Trigger
                            ? AnimStateConditionMode.If
                            : AnimStateConditionMode.Greater,
                        RulePosition = graphPosition ?? GetDefaultRulePosition(transition.Conditions.Count)
                    });
                    SelectOnlyRuleItem(transition,
                        transition.Conditions[transition.Conditions.Count - 1].Id);
                    Save();
                });
            }
            else
                menu.AddDisabledItem(new GUIContent("Condition/Parameter"));

            menu.AddItem(new GUIContent("Condition/Owner Member"), false, () =>
            {
                Undo.RecordObject(stateMachine, "Add Owner Condition");
                transition.AddCondition(new AnimStateCondition
                {
                    Source = AnimStateConditionSource.OwnerMember,
                    Mode = AnimStateConditionMode.If,
                    ValueType = AnimStateParameterType.Bool,
                    RulePosition = graphPosition ?? GetDefaultRulePosition(transition.Conditions.Count)
                });
                SelectOnlyRuleItem(transition,
                    transition.Conditions[transition.Conditions.Count - 1].Id);
                Save();
            });

            menu.AddSeparator(string.Empty);
            AddRuleOperatorMenuItem(menu, transition, AnimStateRuleOperator.And, graphPosition);
            AddRuleOperatorMenuItem(menu, transition, AnimStateRuleOperator.Or, graphPosition);
            AddRuleOperatorMenuItem(menu, transition, AnimStateRuleOperator.Not, graphPosition);
            menu.ShowAsContext();
        }

        private void AddRuleOperatorMenuItem(
            GenericMenu menu,
            AnimStateTransition transition,
            AnimStateRuleOperator operation,
            Vector2? graphPosition)
        {
            menu.AddItem(new GUIContent($"Boolean/{operation.ToString().ToUpperInvariant()}"), false, () =>
            {
                Undo.RecordObject(stateMachine, "Add Rule Operator");
                string selectedSource = GetSelectedRuleSourceId(transition);
                bool selectedWasResult = transition.RuleResultSourceId == selectedSource;
                Vector2 position = graphPosition
                                   ?? new Vector2(340f, 70f + transition.RuleNodes.Count * 90f);
                AnimStateRuleNode node = transition.AddRuleNode(operation, position);
                if (!string.IsNullOrEmpty(selectedSource)
                    && !WouldCreateRuleCycle(transition, selectedSource, node.Id))
                {
                    SetRuleSourceTarget(transition, selectedSource, node.Id);
                    if (selectedWasResult)
                        transition.RuleResultSourceId = node.Id;
                }
                SelectOnlyRuleItem(transition, node.Id);
                Save();
            });
        }

        private string GetSelectedRuleSourceId(AnimStateTransition transition)
        {
            if (!string.IsNullOrEmpty(selectedRuleNodeId))
                return selectedRuleNodeId;
            return selectedRuleConditionIndex >= 0
                   && selectedRuleConditionIndex < transition.Conditions.Count
                ? transition.Conditions[selectedRuleConditionIndex]?.Id
                : null;
        }

        private static Vector2 GetDefaultRulePosition(int index) =>
            new(60f, 60f + index * 110f);

        private void ShowOwnerTypeMenu(AnimStateCondition condition, Rect buttonRect)
        {
            var dropdown = new OwnerTypeDropdown(new AdvancedDropdownState(),
                GetOwnerComponentTypes(), condition.OwnerType, selectedType =>
                {
                    Undo.RecordObject(stateMachine, "Select Owner Type");
                    condition.OwnerType = selectedType?.AssemblyQualifiedName ?? string.Empty;
                    condition.OwnerMember = string.Empty;
                    Save();
                    Repaint();
                });
            dropdown.Show(buttonRect);
        }

        private static IReadOnlyList<Type> GetOwnerComponentTypes()
        {
            if (ownerComponentTypes != null)
                return ownerComponentTypes;
            ownerComponentTypes = new List<Type>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
            {
                if (!type.IsAbstract && !type.IsGenericTypeDefinition)
                    ownerComponentTypes.Add(type);
            }
            ownerComponentTypes.Sort((left, right) =>
                string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));
            return ownerComponentTypes;
        }

        private void ShowOwnerMemberMenu(AnimStateCondition condition, Type ownerType)
        {
            List<OwnerMemberOption> members = GetOwnerMembers(ownerType);
            GenericMenu menu = new();
            for (int i = 0; i < members.Count; i++)
            {
                OwnerMemberOption captured = members[i];
                menu.AddItem(new GUIContent(captured.Path), captured.Key == condition.OwnerMember, () =>
                {
                    Undo.RecordObject(stateMachine, "Select Owner Member");
                    condition.OwnerMember = captured.Key;
                    condition.ValueType = captured.ValueType;
                    condition.Mode = captured.ValueType == AnimStateParameterType.Bool
                        ? AnimStateConditionMode.If
                        : AnimStateConditionMode.Greater;
                    Save();
                });
            }
            if (members.Count == 0)
                menu.AddDisabledItem(new GUIContent("No supported members"));
            menu.ShowAsContext();
        }

        private static List<OwnerMemberOption> GetOwnerMembers(Type ownerType)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public
                                       | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var result = new List<OwnerMemberOption>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (Type type = ownerType; type != null && type != typeof(MonoBehaviour); type = type.BaseType)
            {
                FieldInfo[] fields = type.GetFields(flags);
                for (int i = 0; i < fields.Length; i++)
                {
                    FieldInfo field = fields[i];
                    if (field.IsStatic || !field.IsPublic && field.GetCustomAttribute<SerializeField>() == null
                        || !TryGetConditionValueType(field.FieldType, out AnimStateParameterType valueType))
                        continue;
                    AddOwnerMember(result, keys, "Fields/" + field.Name, "F:" + field.Name, valueType);
                }

                PropertyInfo[] properties = type.GetProperties(flags);
                for (int i = 0; i < properties.Length; i++)
                {
                    PropertyInfo property = properties[i];
                    MethodInfo getter = property.GetGetMethod(true);
                    if (getter == null || !getter.IsPublic || getter.IsStatic || property.GetIndexParameters().Length != 0
                        || !TryGetConditionValueType(property.PropertyType, out AnimStateParameterType valueType))
                        continue;
                    AddOwnerMember(result, keys, "Properties/" + property.Name, "P:" + property.Name, valueType);
                }

                MethodInfo[] methods = type.GetMethods(flags);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (!method.IsPublic || method.IsStatic || method.IsSpecialName || method.GetParameters().Length != 0
                        || !TryGetConditionValueType(method.ReturnType, out AnimStateParameterType valueType))
                        continue;
                    AddOwnerMember(result, keys, "Methods/" + method.Name + "()", "M:" + method.Name, valueType);
                }
            }
            result.Sort((left, right) => string.Compare(left.Path, right.Path, StringComparison.Ordinal));
            return result;
        }

        private static void AddOwnerMember(
            List<OwnerMemberOption> result,
            HashSet<string> keys,
            string path,
            string key,
            AnimStateParameterType valueType)
        {
            if (keys.Add(key))
                result.Add(new OwnerMemberOption(path, key, valueType));
        }

        private static bool TryGetConditionValueType(Type type, out AnimStateParameterType valueType)
        {
            if (type == typeof(bool))
            {
                valueType = AnimStateParameterType.Bool;
                return true;
            }
            if (type.IsEnum || type == typeof(byte) || type == typeof(sbyte) || type == typeof(short)
                || type == typeof(ushort) || type == typeof(int) || type == typeof(uint)
                || type == typeof(long) || type == typeof(ulong))
            {
                valueType = AnimStateParameterType.Int;
                return true;
            }
            if (type == typeof(float) || type == typeof(double))
            {
                valueType = AnimStateParameterType.Float;
                return true;
            }
            valueType = default;
            return false;
        }

        private static string GetOwnerMemberDisplayName(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length < 3)
                return "Select Field, Property, or Method";
            string suffix = key[0] == 'M' ? "()" : string.Empty;
            return key.Substring(2) + suffix;
        }
    }
}
