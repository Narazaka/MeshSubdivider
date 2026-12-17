using UnityEditor;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    internal static class AmountGUI
    {
        const float MinTargetEdgeLength = 0.0001f;

        static readonly string[] AllModeNames = { "なし", "段数", "目標辺長さ" };
        static readonly int[] AllModeValues = { (int)SubdivisionMode.None, (int)SubdivisionMode.Levels, (int)SubdivisionMode.TargetEdgeLength };

        public static void Draw(SerializedProperty amount, bool allowNone)
        {
            var mode = amount.FindPropertyRelative(nameof(SubdivisionAmount.mode));
            if (!allowNone && mode.intValue == (int)SubdivisionMode.None && !mode.hasMultipleDifferentValues)
            {
                mode.intValue = (int)SubdivisionMode.Levels;
            }

            var skip = allowNone ? 0 : 1;
            var names = new string[AllModeNames.Length - skip];
            var values = new int[names.Length];
            System.Array.Copy(AllModeNames, skip, names, 0, names.Length);
            System.Array.Copy(AllModeValues, skip, values, 0, values.Length);
            Popup("方式", mode, names, values);

            switch ((SubdivisionMode)mode.intValue)
            {
                case SubdivisionMode.Levels:
                    EditorGUILayout.IntSlider(
                        amount.FindPropertyRelative(nameof(SubdivisionAmount.levels)),
                        SubdivisionAmount.MinLevels,
                        SubdivisionAmount.MaxLevelsForLevels,
                        "段数");
                    break;
                case SubdivisionMode.TargetEdgeLength:
                    var length = amount.FindPropertyRelative(nameof(SubdivisionAmount.targetEdgeLength));
                    EditorGUILayout.PropertyField(length, new GUIContent("目標辺長さ (m)"));
                    if (!(length.floatValue >= MinTargetEdgeLength)) length.floatValue = MinTargetEdgeLength;
                    EditorGUILayout.IntSlider(
                        amount.FindPropertyRelative(nameof(SubdivisionAmount.maxLevels)),
                        SubdivisionAmount.MinMaxLevels,
                        SubdivisionAmount.MaxMaxLevels,
                        "最大段数");
                    break;
            }
        }

        public static void Popup(string label, SerializedProperty property, string[] names, int[] values)
        {
            var rect = EditorGUILayout.GetControlRect();
            var content = new GUIContent(label);
            EditorGUI.BeginProperty(rect, content, property);
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            using (var check = new EditorGUI.ChangeCheckScope())
            {
                var value = EditorGUI.IntPopup(rect, content, property.intValue, System.Array.ConvertAll(names, n => new GUIContent(n)), values);
                if (check.changed) property.intValue = value;
            }
            EditorGUI.showMixedValue = false;
            EditorGUI.EndProperty();
        }
    }
}
