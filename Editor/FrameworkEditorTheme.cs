using System;
using UnityEditor;
using UnityEngine.UIElements;

namespace PJDev.DevelopKit.Framework.Editors
{
    internal static class FrameworkEditorTheme
    {
        private const string StyleGuid = "053afee8112a4df697716ec2170712a7";

        internal static void Apply(VisualElement root)
        {
            root.EnableInClassList("pjdev-dark", EditorGUIUtility.isProSkin);
            root.EnableInClassList("pjdev-light", !EditorGUIUtility.isProSkin);
            string path = AssetDatabase.GUIDToAssetPath(StyleGuid);
            if (!string.IsNullOrEmpty(path) && AssetDatabase.LoadAssetAtPath<StyleSheet>(path) is { } sheet &&
                !root.styleSheets.Contains(sheet))
                root.styleSheets.Add(sheet);
        }

        internal static Button CreateChoice(string title, Action action)
        {
            var button = new Button(action) { text = title };
            button.AddToClassList("cheats-choice");
            return button;
        }

        internal static void SetSelected(Button button, bool selected) =>
            button.EnableInClassList("cheats-selected", selected);

        internal static Button StyleAction(Button button, bool primary = false, bool destructive = false)
        {
            if (button == null)
                return null;

            button.AddToClassList("cheats-action");
            button.EnableInClassList("cheats-primary", primary);
            button.EnableInClassList("cheats-danger", destructive);
            return button;
        }
    }
}
