#if UNITY_EDITOR
using System.Collections.Generic;
using Turnroot.Characters.CharacterClass;
using Turnroot.Gameplay.Combat.FundamentalComponents;
using Turnroot.GameSettings;
using UnityEditor;
using UnityEngine;

namespace Turnroot.Editor.PropertyDrawers
{
    /// <summary>
    /// Draws string fields marked with <see cref="ExperienceTypeDropdownAttribute"/> as a popup
    /// populated from GameplayGeneralSettings experience types.
    /// </summary>
    [CustomPropertyDrawer(typeof(ExperienceTypeDropdownAttribute))]
    public class ExperienceTypeDropdownDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var names = new List<string>();
            var values = new List<string>();

            var settings = GameplayGeneralSettings.Instance;
            var types = settings != null ? settings.GetAllExperienceTypes() : null;
            if (types != null)
            {
                foreach (ExperienceType type in types)
                {
                    if (type == null || string.IsNullOrEmpty(type.Name))
                    {
                        continue;
                    }

                    names.Add(type.Name);
                    values.Add(type.Name);
                }
            }

            string current = property.stringValue ?? string.Empty;
            int currentIndex = values.IndexOf(current);
            if (currentIndex < 0)
            {
                // Keep an empty or stale value visible so it is not silently replaced by the first option.
                names.Insert(
                    0,
                    string.IsNullOrEmpty(current) ? "<Select experience type>" : $"{current} (missing)"
                );
                values.Insert(0, current);
                currentIndex = 0;
            }

            int choice = EditorGUI.Popup(position, label.text, currentIndex, names.ToArray());
            if (choice != currentIndex)
            {
                property.stringValue = values[choice];
            }

            EditorGUI.EndProperty();
        }
    }
}
#endif
