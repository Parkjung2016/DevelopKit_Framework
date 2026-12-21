using System;
using UnityEditor;
using UnityEngine;

namespace PJDev.DevelopKit.Framework.Editors
{
    internal static class EditorAssetAutoFill
    {
        internal static T Find<T>(UnityEngine.Object relatedAsset = null) where T : ScriptableObject
        {
            if (Selection.activeObject is T selected && AssetDatabase.Contains(selected))
                return selected;

            string path = AssetDatabase.GetAssetPath(relatedAsset != null ? relatedAsset : Selection.activeObject);
            int separator = string.IsNullOrEmpty(path) ? -1 : path.LastIndexOf('/');
            string folder = !string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path)
                ? path : separator >= 0 ? path[..separator] : null;
            if (folder != null && folder.StartsWith("Assets/", StringComparison.Ordinal))
            {
                T nearby = FindUnique<T>(folder, exactFolder: true);
                if (nearby != null)
                    return nearby;
            }

            return FindUnique<T>("Assets");
        }

        private static T FindUnique<T>(string folder, bool exactFolder = false) where T : ScriptableObject
        {
            string candidate = null;
            foreach (string guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (exactFolder && path.LastIndexOf('/') != folder.Length)
                    continue;

                if (candidate != null)
                    return null;
                candidate = path;
            }

            return candidate != null ? AssetDatabase.LoadAssetAtPath<T>(candidate) : null;
        }
    }
}
