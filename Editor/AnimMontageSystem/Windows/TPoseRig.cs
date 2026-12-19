using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PJDev.DevelopKit.Framework.Editors.AnimMontageSystem
{
    internal static class TPoseRig
    {
        internal static bool CanApply(Animator animator)
        {
            if (animator == null || EditorUtility.IsPersistent(animator) || !animator.gameObject.scene.IsValid())
                return false;

            Avatar avatar = animator.avatar;
            return avatar != null && avatar.isValid && avatar.isHuman &&
                   animator.GetBoneTransform(HumanBodyBones.Hips) != null;
        }

        internal static void Apply(Animator animator)
        {
            // Avatar Configure의 Enforce T-Pose와 같은 에디터 함수를 사용합니다.
            Type setupType = typeof(Editor).Assembly.GetType("UnityEditor.AvatarSetupTool");
            Type wrapperType = setupType?.GetNestedType("BoneWrapper", BindingFlags.NonPublic | BindingFlags.Public);
            ConstructorInfo wrapperConstructor = wrapperType?.GetConstructor(new[] { typeof(string), typeof(Transform) });
            MethodInfo enforcePose = wrapperType == null ? null : setupType.GetMethod("MakePoseValid",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                new[] { wrapperType.MakeArrayType() }, null);
            if (wrapperConstructor == null || enforcePose == null)
                throw new InvalidOperationException("This Unity version does not expose the Avatar Configure T-Pose tool.");

            SkeletonBone[] skeleton = animator.avatar.humanDescription.skeleton;
            if (skeleton == null || skeleton.Length == 0)
                throw new InvalidOperationException("The Avatar has no reference skeleton.");

            Transform root = animator.transform;
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            try
            {
                var referenceBones = new Dictionary<string, SkeletonBone>(StringComparer.Ordinal);
                for (int i = 1; i < skeleton.Length; i++)
                    referenceBones.TryAdd(skeleton[i].name, skeleton[i]);

                // 씬 배치나 Animator가 영향을 주지 않도록 Transform만 복제합니다.
                var previewRoot = new GameObject("T-Pose Skeleton").transform;
                SceneManager.MoveGameObjectToScene(previewRoot.gameObject, previewScene);
                var copies = new Dictionary<Transform, Transform> { { root, previewRoot } };
                CopySkeleton(root, previewRoot, referenceBones, copies);

                string[] names = HumanTrait.BoneName;
                Array mappedBones = Array.CreateInstance(wrapperType, names.Length);
                for (int i = 0; i < names.Length; i++)
                {
                    Transform source = animator.GetBoneTransform((HumanBodyBones)i);
                    Transform copy = null;
                    if (source != null && !copies.TryGetValue(source, out copy))
                        throw new InvalidOperationException("A mapped bone is outside the Animator hierarchy.");

                    mappedBones.SetValue(wrapperConstructor.Invoke(new object[] { names[i], copy }), i);
                }

                try
                {
                    enforcePose.Invoke(null, new object[] { mappedBones });
                }
                catch (TargetInvocationException exception)
                {
                    throw new InvalidOperationException("Unity could not enforce the Avatar T-Pose.",
                        exception.InnerException ?? exception);
                }

                ApplyPose(root, copies);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        private static void CopySkeleton(Transform source, Transform copy,
            Dictionary<string, SkeletonBone> referenceBones, Dictionary<Transform, Transform> copies)
        {
            foreach (Transform child in source)
            {
                var joint = new GameObject(child.name).transform;
                SceneManager.MoveGameObjectToScene(joint.gameObject, copy.gameObject.scene);
                joint.SetParent(copy, false);
                if (referenceBones.TryGetValue(child.name, out SkeletonBone reference))
                {
                    joint.SetLocalPositionAndRotation(reference.position, reference.rotation);
                    joint.localScale = reference.scale;
                }
                else
                {
                    joint.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                    joint.localScale = child.localScale;
                }

                copies.Add(child, joint);
                CopySkeleton(child, joint, referenceBones, copies);
            }
        }

        private static void ApplyPose(Transform root, Dictionary<Transform, Transform> copies)
        {
            var changed = new List<Transform>();
            foreach (var pair in copies)
            {
                Transform joint = pair.Key;
                Transform pose = pair.Value;
                if (joint != root && (!joint.localPosition.Equals(pose.localPosition) ||
                    !joint.localRotation.Equals(pose.localRotation) || !joint.localScale.Equals(pose.localScale)))
                    changed.Add(joint);
            }

            if (changed.Count == 0)
                return;

            const string action = "Apply T-Pose";
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(action);
            Undo.RegisterCompleteObjectUndo(changed.ToArray(), action);
            try
            {
                foreach (Transform joint in changed)
                {
                    Transform pose = copies[joint];
                    joint.SetLocalPositionAndRotation(pose.localPosition, pose.localRotation);
                    joint.localScale = pose.localScale;
                    if (PrefabUtility.IsPartOfPrefabInstance(joint))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(joint);
                }

                Undo.CollapseUndoOperations(group);
                Undo.IncrementCurrentGroup();
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }
    }
}
