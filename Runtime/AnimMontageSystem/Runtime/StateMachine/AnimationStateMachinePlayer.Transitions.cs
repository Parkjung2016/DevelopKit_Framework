using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PJDev.DevelopKit.Framework.AnimMontageSystem.Runtime
{
    public sealed partial class AnimationStateMachinePlayer
    {
        private void BuildOwnerConditions()
        {
            ownerConditions.Clear();
            if (stateMachine == null)
                return;

            for (int i = 0; i < stateMachine.Transitions.Count; i++)
            {
                IReadOnlyList<AnimStateCondition> conditions = stateMachine.Transitions[i].Conditions;
                for (int j = 0; j < conditions.Count; j++)
                {
                    AnimStateCondition condition = conditions[j];
                    if (condition == null || condition.Source != AnimStateConditionSource.OwnerMember)
                        continue;
                    OwnerConditionBinding binding = OwnerConditionBinding.Create(gameObject, condition);
                    if (binding != null)
                        ownerConditions[condition] = binding;
                }
            }
        }
        private bool TryFindTransition(
            out AnimStateTransition selectedTransition,
            out AnimSequenceState destination)
        {
            if (TryFindTransitionFrom(currentState.Id, out selectedTransition, out destination))
                return true;

            for (int i = 0; i < stateMachine.Aliases.Count; i++)
            {
                AnimStateAlias alias = stateMachine.Aliases[i];
                if (alias != null && AliasMatchesCurrentState(alias)
                    && TryFindTransitionFrom(alias.Id, out selectedTransition, out destination))
                    return true;
            }

            string parentId = currentState.ParentStateMachineId;
            while (!string.IsNullOrEmpty(parentId))
            {
                if (TryFindTransitionFrom(parentId, out selectedTransition, out destination))
                    return true;
                parentId = stateMachine.FindStateMachine(parentId)?.ParentStateMachineId;
            }

            selectedTransition = null;
            destination = null;
            return false;
        }

        private bool TryFindTransitionFrom(
            string sourceNodeId,
            out AnimStateTransition selectedTransition,
            out AnimSequenceState destination)
        {
            for (int i = 0; i < stateMachine.Transitions.Count; i++)
            {
                AnimStateTransition transition = stateMachine.Transitions[i];
                if (transition == null || transition.FromStateId != sourceNodeId)
                    continue;
                if (!IsTransitionTimingReady(transition, currentState, currentTime))
                    continue;
                if (!ConditionsPass(transition))
                    continue;

                transitionPathCount = 0;
                transitionPath[transitionPathCount++] = transition;
                if (!TryResolveNode(transition.ToStateId, 0, out destination)
                    || destination == currentState || destination?.Sequence?.Clip == null)
                    continue;

                selectedTransition = transitionPath[transitionPathCount - 1];
                return true;
            }

            selectedTransition = null;
            destination = null;
            transitionPathCount = 0;
            return false;
        }

        private bool TryResolveNode(string nodeId, int depth, out AnimSequenceState destination)
        {
            destination = null;
            if (depth >= transitionPath.Length)
                return false;

            AnimStateNode node = stateMachine.FindNode(nodeId);
            switch (node)
            {
                case AnimSequenceState state:
                    destination = state;
                    return true;
                case AnimStateMachineNode nested:
                    return TryResolveNode(nested.DefaultNodeId, depth + 1, out destination);
                case AnimStateConduit conduit:
                    return TryResolveConduit(conduit, depth + 1, out destination);
                default:
                    return false;
            }
        }

        private bool TryResolveConduit(AnimStateConduit conduit, int depth, out AnimSequenceState destination)
        {
            for (int i = 0; i < stateMachine.Transitions.Count; i++)
            {
                AnimStateTransition transition = stateMachine.Transitions[i];
                if (transition == null || transition.FromStateId != conduit.Id || !ConditionsPass(transition))
                    continue;
                if (transitionPathCount >= transitionPath.Length)
                    break;

                int previousCount = transitionPathCount;
                transitionPath[transitionPathCount++] = transition;
                if (TryResolveNode(transition.ToStateId, depth + 1, out destination))
                    return true;
                transitionPathCount = previousCount;
            }

            destination = null;
            return false;
        }

        private bool AliasMatchesCurrentState(AnimStateAlias alias)
        {
            for (int i = 0; i < alias.SourceNodeIds.Count; i++)
            {
                string sourceId = alias.SourceNodeIds[i];
                if (sourceId == currentState.Id
                    || stateMachine.FindStateMachine(sourceId) != null
                    && stateMachine.IsInStateMachine(currentState.Id, sourceId))
                    return true;
            }
            return false;
        }
        private bool ConditionsPass(AnimStateTransition transition)
        {
            string sourceId = transition.RuleResultSourceId;
            if (string.IsNullOrEmpty(sourceId))
                return true;

            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition?.Id == sourceId)
                    return EvaluateCondition(condition);
            }

            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode node = transition.RuleNodes[i];
                if (node?.Id == sourceId)
                    return EvaluateRuleNode(transition, node, 0);
            }
            return false;
        }
        private bool EvaluateRuleNode(AnimStateTransition transition, AnimStateRuleNode node, int depth)
        {
            if (node == null || depth > transition.Conditions.Count + transition.RuleNodes.Count)
                return false;

            bool hasInput = false;
            bool value = node.Operation != AnimStateRuleOperator.Or;
            for (int i = 0; i < transition.Conditions.Count; i++)
            {
                AnimStateCondition condition = transition.Conditions[i];
                if (condition == null || condition.RuleTargetId != node.Id)
                    continue;
                if (!ApplyRuleInput(node.Operation, EvaluateCondition(condition), ref hasInput, ref value))
                    return value;
            }

            for (int i = 0; i < transition.RuleNodes.Count; i++)
            {
                AnimStateRuleNode input = transition.RuleNodes[i];
                if (input == null || input.TargetId != node.Id)
                    continue;
                if (!ApplyRuleInput(node.Operation,
                        EvaluateRuleNode(transition, input, depth + 1), ref hasInput, ref value))
                    return value;
            }

            return node.Operation == AnimStateRuleOperator.Not
                ? hasInput && !value
                : hasInput && value;
        }

        private static bool ApplyRuleInput(
            AnimStateRuleOperator operation,
            bool input,
            ref bool hasInput,
            ref bool value)
        {
            if (operation == AnimStateRuleOperator.Not)
            {
                if (hasInput)
                {
                    value = false;
                    return false;
                }
                hasInput = true;
                value = input;
                return true;
            }

            hasInput = true;
            if (operation == AnimStateRuleOperator.And)
            {
                value &= input;
                return value;
            }

            value |= input;
            return !value;
        }

        private bool EvaluateCondition(AnimStateCondition condition)
        {
            if (condition.Source == AnimStateConditionSource.OwnerMember)
            {
                return ownerConditions.TryGetValue(condition, out OwnerConditionBinding binding)
                       && binding.TryRead(condition.ValueType, out ParameterValue ownerValue)
                       && ConditionPasses(condition.ValueType, ownerValue, condition, 0);
            }

            return parameterByName.TryGetValue(condition.Parameter, out AnimStateParameter parameter)
                   && ConditionPasses(parameter.Type, GetValue(parameter.Name), condition, parameter.Hash);
        }

        private bool ConditionPasses(
            AnimStateParameterType type,
            ParameterValue value,
            AnimStateCondition condition,
            int parameterHash)
        {
            return type switch
            {
                AnimStateParameterType.Bool => condition.Mode == AnimStateConditionMode.If ? value.Bool : !value.Bool,
                AnimStateParameterType.Trigger => condition.Mode == AnimStateConditionMode.If
                    ? triggers.Contains(parameterHash)
                    : !triggers.Contains(parameterHash),
                AnimStateParameterType.Int => Compare(value.Int, Mathf.RoundToInt(condition.Threshold), condition.Mode),
                _ => Compare(value.Float, condition.Threshold, condition.Mode)
            };
        }

        private static bool Compare(float value, float threshold, AnimStateConditionMode mode) => mode switch
        {
            AnimStateConditionMode.Greater => value > threshold,
            AnimStateConditionMode.GreaterOrEqual => value >= threshold,
            AnimStateConditionMode.Less => value < threshold,
            AnimStateConditionMode.LessOrEqual => value <= threshold,
            AnimStateConditionMode.NotEqual => !Mathf.Approximately(value, threshold),
            _ => Mathf.Approximately(value, threshold)
        };

        private sealed class OwnerConditionBinding
        {
            private const BindingFlags MemberFlags = BindingFlags.Instance
                                                     | BindingFlags.Public
                                                     | BindingFlags.NonPublic
                                                     | BindingFlags.DeclaredOnly;

            private readonly Component owner;
            private readonly FieldInfo field;
            private readonly PropertyInfo property;
            private readonly MethodInfo method;

            private OwnerConditionBinding(Component owner, MemberInfo member)
            {
                this.owner = owner;
                field = member as FieldInfo;
                property = member as PropertyInfo;
                method = member as MethodInfo;
            }

            public static OwnerConditionBinding Create(GameObject ownerObject, AnimStateCondition condition)
            {
                if (string.IsNullOrEmpty(condition.OwnerType))
                    return null;
                Type ownerType = Type.GetType(condition.OwnerType, false);
                if (ownerType == null || !typeof(Component).IsAssignableFrom(ownerType))
                    return null;

                Component owner = ownerObject.GetComponent(ownerType) ?? ownerObject.GetComponentInParent(ownerType);
                if (owner == null || !TryFindMember(ownerType, condition.OwnerMember, out MemberInfo member))
                    return null;
                return new OwnerConditionBinding(owner, member);
            }

            public bool TryRead(AnimStateParameterType valueType, out ParameterValue value)
            {
                value = default;
                try
                {
                    object raw = field != null ? field.GetValue(owner)
                        : property != null ? property.GetValue(owner)
                        : method?.Invoke(owner, null);
                    if (raw == null)
                        return false;

                    switch (valueType)
                    {
                        case AnimStateParameterType.Bool when raw is bool boolValue:
                            value.Bool = boolValue;
                            return true;
                        case AnimStateParameterType.Int:
                            value.Int = Convert.ToInt32(raw);
                            return true;
                        case AnimStateParameterType.Float:
                            value.Float = Convert.ToSingle(raw);
                            return true;
                        default:
                            return false;
                    }
                }
                catch (Exception)
                {
                    return false;
                }
            }

            private static bool TryFindMember(Type ownerType, string memberKey, out MemberInfo member)
            {
                member = null;
                if (string.IsNullOrEmpty(memberKey) || memberKey.Length < 3 || memberKey[1] != ':')
                    return false;

                char kind = memberKey[0];
                string memberName = memberKey.Substring(2);
                for (Type type = ownerType; type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                {
                    if (kind == 'F')
                        member = type.GetField(memberName, MemberFlags);
                    else if (kind == 'P')
                        member = type.GetProperty(memberName, MemberFlags);
                    else if (kind == 'M')
                    {
                        MethodInfo[] methods = type.GetMethods(MemberFlags);
                        for (int i = 0; i < methods.Length; i++)
                        {
                            if (methods[i].Name == memberName && methods[i].GetParameters().Length == 0)
                            {
                                member = methods[i];
                                break;
                            }
                        }
                    }
                    if (member != null)
                        return true;
                }
                return false;
            }
        }
    }
}
