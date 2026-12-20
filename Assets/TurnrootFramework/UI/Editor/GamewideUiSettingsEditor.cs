#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using NaughtyAttributes;
using NaughtyAttributes.Editor;
using Turnroot.UI;
using UnityEditor;
using UnityEngine;

namespace Turnroot.GameSettings
{
    /// <summary>
    /// Tabbed inspector for GamewideUiSettings. Fields are routed to tabs by their BoxGroup name.
    /// </summary>
    [CustomEditor(typeof(GamewideUiSettings))]
    public class GamewideUiSettingsEditor : NaughtyInspector
    {
        private static readonly string[] TabNames =
        {
            "Menus",
            "Maps",
            "Battle",
            "Conversations",
            "Icons",
        };

        private const int MenusTab = 0;

        private int _selectedTab;
        private List<SerializedProperty> _properties = new();

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawScriptReference();

            EditorGUILayout.Space(4);
            _selectedTab = GUILayout.Toolbar(_selectedTab, TabNames, GUILayout.MinHeight(25));
            EditorGUILayout.Space(6);

            GetSerializedProperties(ref _properties);
            DrawTab(_selectedTab);

            if (_selectedTab == MenusTab)
            {
                GUILayout.Space(8);
                if (GUILayout.Button("Apply Menu Button Spacing"))
                {
                    UiTools.ApplyMenuButtonSpacing();
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawScriptReference()
        {
            var script = serializedObject.FindProperty("m_Script");
            if (script == null)
            {
                return;
            }

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(script);
            }
        }

        private void DrawTab(int tabIndex)
        {
            var groups = _properties
                .Where(property => property.name != "m_Script")
                .GroupBy(GetGroupName)
                .Where(group => GetTabForGroup(group.Key) == tabIndex)
                .ToList();

            foreach (var group in groups)
            {
                var visible = group.Where(PropertyUtility.IsVisible).ToList();
                if (visible.Count == 0)
                {
                    continue;
                }

                string title = string.IsNullOrEmpty(group.Key) ? "General" : group.Key;

                NaughtyEditorGUI.BeginBoxGroup_Layout(title);
                foreach (var property in visible)
                {
                    NaughtyEditorGUI.PropertyField_Layout(property, includeChildren: true);
                }
                NaughtyEditorGUI.EndBoxGroup_Layout();
            }
        }

        private static string GetGroupName(SerializedProperty property)
        {
            var boxGroup = PropertyUtility.GetAttribute<BoxGroupAttribute>(property);
            if (boxGroup != null)
            {
                return boxGroup.Name;
            }

            var foldout = PropertyUtility.GetAttribute<FoldoutAttribute>(property);
            return foldout?.Name ?? string.Empty;
        }

        private static int GetTabForGroup(string group)
        {
            return group switch
            {
                "Battle Graphics" or "Battle Camera" or "Battle UI" or "Battle Grid" => 2,
                "Map Rendering" or "Map Conditions" => 1,
                "Portraits" or "Conversation UI" => 3,
                "Shop Item Type Icons" or "Aptitude Letter Icons" => 4,
                _ => 0,
            };
        }
    }
}
#endif
