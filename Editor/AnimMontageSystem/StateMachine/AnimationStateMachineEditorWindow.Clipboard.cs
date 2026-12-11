using System;
using System.Collections.Generic;
using PJDev.DevelopKit.Framework.AnimMontageSystem.Runtime;
using UnityEditor;
using UnityEngine;

namespace PJDev.DevelopKit.Framework.Editors.AnimMontageSystem
{
    internal sealed partial class AnimationStateMachineEditorWindow
    {
        private enum ClipboardNodeType
        {
            State,
            Conduit,
            Alias,
            StateMachine
        }

        private sealed class StateGraphClipboard
        {
            public readonly List<StateNodeCopy> Nodes = new();
            public readonly List<TransitionCopy> Transitions = new();
            public int PasteCount;
        }

        private sealed class StateNodeCopy
        {
            public string SourceId;
            public ClipboardNodeType Type;
            public string Name;
            public Vector2 Position;
            public AnimSequenceSO Sequence;
            public float Speed;
            public bool Loop;
            public Vector2 EntryPosition;
            public string DefaultNodeId;
            public readonly List<string> AliasSources = new();
        }

        private sealed class TransitionCopy
        {
            public string FromId;
            public string ToId;
            public AnimStateTransitionTiming Timing;
            public float ExitTime;
            public float Duration;
            public RuleGraphClipboard Rule;
        }

        private sealed class RuleGraphClipboard
        {
            public readonly List<RuleConditionCopy> Conditions = new();
            public readonly List<RuleOperatorCopy> Operators = new();
            public string ResultSourceId;
            public Vector2 ResultPosition;
            public int PasteCount;
        }

        private sealed class RuleConditionCopy
        {
            public string SourceId;
            public AnimStateConditionSource Source;
            public string Parameter;
            public string OwnerType;
            public string OwnerMember;
            public AnimStateParameterType ValueType;
            public AnimStateConditionMode Mode;
            public float Threshold;
            public Vector2 Position;
            public string TargetId;
        }

        private sealed class RuleOperatorCopy
        {
            public string SourceId;
            public AnimStateRuleOperator Operation;
            public Vector2 Position;
            public string TargetId;
        }
        private void CopyStateSelection()
        {
            List<AnimStateNode> nodes = GetSelectedNodes();
            if (nodes.Count == 0)
                return;

            var clipboard = new StateGraphClipboard();
            var copiedIds = new HashSet<string>();
            for (int i = 0; i < nodes.Count; i++)
            {
                AnimStateNode node = nodes[i];
                copiedIds.Add(node.Id);
                var copy = new StateNodeCopy
                {
                    SourceId = node.Id,
                    Name = node.Name,
                    Position = node.Position
                };
                switch (node)
                {
                    case AnimSequenceState state:
                        copy.Type = ClipboardNodeType.State;
                        copy.Sequence = state.Sequence;
                        copy.Speed = state.Speed;
                        copy.Loop = state.Loop;
                        break;
                    case AnimStateConduit:
                        copy.Type = ClipboardNodeType.Conduit;
                        break;
                    case AnimStateAlias alias:
                        copy.Type = ClipboardNodeType.Alias;
                        for (int sourceIndex = 0; sourceIndex < alias.SourceNodeIds.Count; sourceIndex++)
                            copy.AliasSources.Add(alias.SourceNodeIds[sourceIndex]);
                        break;
                    case AnimStateMachineNode machine:
                        copy.Type = ClipboardNodeType.StateMachine;
                        copy.EntryPosition = machine.EntryPosition;
                        copy.DefaultNodeId = machine.DefaultNodeId;
                        break;
                }
                clipboard.Nodes.Add(copy);
            }

            for (int i = 0; i < stateMachine.Transitions.Count; i++)
            {
                AnimStateTransition transition = stateMachine.Transitions[i];
                if (transition == null || !copiedIds.Contains(transition.FromStateId)
                    || !copiedIds.Contains(transition.ToStateId))
                    continue;
                clipboard.Transitions.Add(new TransitionCopy
                {
                    FromId = transition.FromStateId,
                    ToId = transition.ToStateId,
                    Timing = transition.Timing,
                    ExitTime = transition.ExitTime,
                    Duration = transition.Duration,
                    Rule = CaptureRule(transition, null)
                });
            }
            stateClipboard = clipboard;
        }

        private void PasteStateSelection()
        {
            if (stateClipboard == null || stateClipboard.Nodes.Count == 0)
                return;

            Undo.RecordObject(stateMachine, "Paste Animation Nodes");
            stateClipboard.PasteCount++;
            Vector2 offset = Vector2.one * (32f * stateClipboard.PasteCount);
            var idMap = new Dictionary<string, string>();
            var pastedNodes = new List<AnimStateNode>();

            for (int i = 0; i < stateClipboard.Nodes.Count; i++)
            {
                StateNodeCopy copy = stateClipboard.Nodes[i];
                AnimStateNode node = copy.Type switch
                {
                    ClipboardNodeType.State => stateMachine.AddState(copy.Sequence,
                        copy.Position + offset, currentStateMachineId),
                    ClipboardNodeType.Conduit => stateMachine.AddConduit(
                        copy.Position + offset, currentStateMachineId),
                    ClipboardNodeType.Alias => stateMachine.AddAlias(
                        copy.Position + offset, currentStateMachineId),
                    ClipboardNodeType.StateMachine => stateMachine.AddStateMachine(
                        copy.Position + offset, currentStateMachineId),
                    _ => null
                };
                if (node == null)
                    continue;
                node.Name = copy.Name + " Copy";
                if (node is AnimSequenceState state)
                {
                    state.Speed = copy.Speed;
                    state.Loop = copy.Loop;
                }
                else if (node is AnimStateMachineNode machine)
                    machine.EntryPosition = copy.EntryPosition;
                idMap[copy.SourceId] = node.Id;
                pastedNodes.Add(node);
            }

            for (int i = 0; i < stateClipboard.Nodes.Count; i++)
            {
                StateNodeCopy copy = stateClipboard.Nodes[i];
                if (!idMap.TryGetValue(copy.SourceId, out string newId))
                    continue;
                if (stateMachine.FindNode(newId) is AnimStateAlias alias)
                {
                    for (int sourceIndex = 0; sourceIndex < copy.AliasSources.Count; sourceIndex++)
                        if (idMap.TryGetValue(copy.AliasSources[sourceIndex], out string sourceId))
                            alias.AddSource(sourceId);
                }
                else if (stateMachine.FindNode(newId) is AnimStateMachineNode
                         && idMap.TryGetValue(copy.DefaultNodeId, out string defaultId))
                    stateMachine.SetDefaultNode(newId, defaultId);
            }

            for (int i = 0; i < stateClipboard.Transitions.Count; i++)
            {
                TransitionCopy copy = stateClipboard.Transitions[i];
                if (!idMap.TryGetValue(copy.FromId, out string fromId)
                    || !idMap.TryGetValue(copy.ToId, out string toId))
                    continue;
                AnimStateTransition transition = stateMachine.AddTransition(fromId, toId);
                if (transition == null)
                    continue;
                transition.Timing = copy.Timing;
                transition.ExitTime = copy.ExitTime;
                transition.Duration = copy.Duration;
                PasteRule(transition, copy.Rule, Vector2.zero, false);
            }

            ClearSelection();
            for (int i = 0; i < pastedNodes.Count; i++)
                selectedNodeIds.Add(pastedNodes[i].Id);
            selectedNodeId = pastedNodes.Count > 0 ? pastedNodes[0].Id : null;
            showInspector = pastedNodes.Count > 0;
            Save();
        }

        private void CopyRuleSelection(AnimStateTransition transition)
        {
            var copiedIds = new HashSet<string>(selectedRuleIds);
            copiedIds.Remove(RuleResultNodeId);
            if (copiedIds.Count == 0)
                return;
            ruleClipboard = CaptureRule(transition, copiedIds);
        }

        private void PasteRuleSelection(AnimStateTransition transition)
        {
            if (ruleClipboard == null
                || ruleClipboard.Conditions.Count + ruleClipboard.Operators.Count == 0)
                return;
            Undo.RecordObject(stateMachine, "Paste Rule Nodes");
            ruleClipboard.PasteCount++;
            PasteRule(transition, ruleClipboard,
                Vector2.one * (32f * ruleClipboard.PasteCount), true);
            Save();
        }

        private static RuleGraphClipboard CaptureRule(
            AnimStateTransition transition,
            HashSet<string> includedIds)
        {
            var clipboard = new RuleGraphClipboard
            {
                ResultPosition = transition.RuleResultPosition,
                ResultSourceId = transition.RuleResultSourceId
            };
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition == null || includedIds != null && !includedIds.Contains(condition.Id))
                    continue;
                clipboard.Conditions.Add(new RuleConditionCopy
                {
                    SourceId = condition.Id,
                    Source = condition.Source,
                    Parameter = condition.Parameter,
                    OwnerType = condition.OwnerType,
                    OwnerMember = condition.OwnerMember,
                    ValueType = condition.ValueType,
                    Mode = condition.Mode,
                    Threshold = condition.Threshold,
                    Position = condition.RulePosition,
                    TargetId = condition.RuleTargetId
                });
            }
            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node == null || includedIds != null && !includedIds.Contains(node.Id))
                    continue;
                clipboard.Operators.Add(new RuleOperatorCopy
                {
                    SourceId = node.Id,
                    Operation = node.Operation,
                    Position = node.Position,
                    TargetId = node.TargetId
                });
            }
            return clipboard;
        }

        private void PasteRule(AnimStateTransition transition, RuleGraphClipboard clipboard,
            Vector2 offset, bool selectPasted)
        {
            if (clipboard == null)
                return;
            bool hadResult = !string.IsNullOrEmpty(transition.RuleResultSourceId);
            var idMap = new Dictionary<string, string>();
            var pastedIds = new List<string>();

            for (int i = 0; i < clipboard.Conditions.Count; i++)
            {
                RuleConditionCopy copy = clipboard.Conditions[i];
                var condition = new AnimStateCondition
                {
                    Source = copy.Source,
                    Parameter = copy.Parameter,
                    OwnerType = copy.OwnerType,
                    OwnerMember = copy.OwnerMember,
                    ValueType = copy.ValueType,
                    Mode = copy.Mode,
                    Threshold = copy.Threshold,
                    RulePosition = copy.Position + offset
                };
                transition.AddCondition(condition);
                idMap[copy.SourceId] = condition.Id;
                pastedIds.Add(condition.Id);
            }
            for (int i = 0; i < clipboard.Operators.Count; i++)
            {
                RuleOperatorCopy copy = clipboard.Operators[i];
                AnimStateRuleNode node = transition.AddRuleNode(copy.Operation, copy.Position + offset);
                idMap[copy.SourceId] = node.Id;
                pastedIds.Add(node.Id);
            }
            for (int i = 0; i < clipboard.Conditions.Count; i++)
            {
                RuleConditionCopy copy = clipboard.Conditions[i];
                if (idMap.TryGetValue(copy.SourceId, out string id))
                    FindRuleCondition(transition, id).RuleTargetId =
                        idMap.TryGetValue(copy.TargetId, out string targetId) ? targetId : string.Empty;
            }
            for (int i = 0; i < clipboard.Operators.Count; i++)
            {
                RuleOperatorCopy copy = clipboard.Operators[i];
                if (idMap.TryGetValue(copy.SourceId, out string id))
                    FindRuleNode(transition, id).TargetId =
                        idMap.TryGetValue(copy.TargetId, out string targetId) ? targetId : string.Empty;
            }
            if (!hadResult && idMap.TryGetValue(clipboard.ResultSourceId, out string resultId))
                transition.RuleResultSourceId = resultId;
            if (!selectPasted)
            {
                transition.RuleResultPosition = clipboard.ResultPosition;
                return;
            }
            ClearRuleSelection();
            for (int i = 0; i < pastedIds.Count; i++)
                selectedRuleIds.Add(pastedIds[i]);
            UpdateRulePrimaryFromSelection(transition);
        }

        private static AnimStateCondition FindRuleCondition(
            AnimStateTransition transition,
            string conditionId)
        {
            for (int i = 0; i < transition.Conditions.Count; i++)
                if (transition.Conditions[i]?.Id == conditionId)
                    return transition.Conditions[i];
            return null;
        }
    }
}
