using System;
using System.Linq;
using Turnroot.Characters.Stats;
using UnityEditor;
using UnityEngine;

namespace Turnroot.Characters.CharacterClass
{
    /// <summary>
    /// Custom property drawer for UnboundedStatModifier that displays the stat type name as the label.
    /// Supports both unbounded and bounded (HP) entries.
    /// </summary>
    [CustomPropertyDrawer(typeof(UnboundedStatModifier))]
    public class UnboundedStatModifierDrawer : PropertyDrawer
    {
        private const float ToggleWidth = 16f;
        private const float ValueWidth = 70f;
        private const float Gap = 4f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var isBoundedProp = property.FindPropertyRelative("isBounded");
            var unboundedProp = property.FindPropertyRelative("unboundedStatType");
            var boundedProp = property.FindPropertyRelative("boundedStatType");
            var valueProp = property.FindPropertyRelative("value");

            float lineH = EditorGUIUtility.singleLineHeight;
            float y = position.y;

            // Single row: [bounded toggle] [stat type] [value]
            var toggleRect = new Rect(position.x, y, ToggleWidth, lineH);
            var valueRect = new Rect(position.xMax - ValueWidth, y, ValueWidth, lineH);
            var enumRect = new Rect(
                toggleRect.xMax + Gap,
                y,
                valueRect.x - toggleRect.xMax - Gap * 2f,
                lineH
            );

            EditorGUI.PropertyField(
                toggleRect,
                isBoundedProp,
                new GUIContent(string.Empty, "Bounded stat (checked) or unbounded stat (unchecked)")
            );

            if (isBoundedProp.boolValue)
            {
                EditorGUI.PropertyField(enumRect, boundedProp, GUIContent.none);
            }
            else
            {
                var allowedTypes = Enum
                    .GetValues(typeof(UnboundedStatType))
                    .Cast<UnboundedStatType>()
                    .Where(type => type != UnboundedStatType.Movement)
                    .ToArray();
                var options = allowedTypes.Select(type => type.ToString()).ToArray();
                int selectedIndex = Array.IndexOf(
                    allowedTypes,
                    (UnboundedStatType)unboundedProp.intValue
                );
                int nextIndex = EditorGUI.Popup(enumRect, selectedIndex, options);
                if (nextIndex >= 0 && nextIndex < allowedTypes.Length && nextIndex != selectedIndex)
                {
                    unboundedProp.intValue = (int)allowedTypes[nextIndex];
                }
            }

            EditorGUI.PropertyField(valueRect, valueProp, GUIContent.none);

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) =>
            EditorGUIUtility.singleLineHeight;
    }
}
