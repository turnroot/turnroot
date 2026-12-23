#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using NaughtyAttributes;
using NaughtyAttributes.Editor;
using UnityEditor;
using UnityEngine;

namespace Turnroot.GameSettings
{
    [CustomEditor(typeof(GameplayGeneralSettings))]
    public class GameplayGeneralSettingsEditor : NaughtyInspector
    {
        private static readonly string[] TabNames =
        {
            "Core",
            "Combat",
            "Units/Classes",
            "Presentation",
            "Support",
        };

        private int _selectedTab;
        private List<SerializedProperty> _properties = new();
        private static readonly HashSet<string> RecruitmentModeProperties = new()
        {
            "MaxRenown",
            "StartingRenown",
            "StartingReputation",
            "PositiveReputationLabel",
            "NegativeReputationLabel",
            "BattleAdjacencyChangesReputation",
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawScriptReference();

            EditorGUILayout.Space(4);
            _selectedTab = GUILayout.Toolbar(_selectedTab, TabNames, GUILayout.MinHeight(25));
            EditorGUILayout.Space(6);

            GetSerializedProperties(ref _properties);
            DrawTab(_selectedTab);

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
                if (group.Key == "Recruitment")
                {
                    DrawRecruitmentSettings(visible);
                }
                else if (group.Key == "Reputation Settings")
                {
                    DrawReputationSettings(visible);
                }
                else
                {
                    foreach (var property in visible)
                    {
                        NaughtyEditorGUI.PropertyField_Layout(property, includeChildren: true);
                    }
                }
                NaughtyEditorGUI.EndBoxGroup_Layout();
            }
        }

        private void DrawRecruitmentSettings(List<SerializedProperty> properties)
        {
            foreach (var property in properties)
            {
                if (!RecruitmentModeProperties.Contains(property.name))
                {
                    if (
                        property.name
                        == nameof(GameplayGeneralSettings.UseRenownReputationForRecruitment)
                    )
                    {
                        EditorGUILayout.PropertyField(
                            property,
                            new GUIContent("Use Renown/Reputation", property.tooltip),
                            includeChildren: true
                        );
                    }
                    else
                    {
                        NaughtyEditorGUI.PropertyField_Layout(property, includeChildren: true);
                    }
                }
            }

            var modeProperty = serializedObject.FindProperty(
                nameof(GameplayGeneralSettings.UseRenownReputationForRecruitment)
            );
            if (modeProperty == null)
            {
                return;
            }

            var mode = (GameplayGeneralSettings.RecruitmentRenownReputationMode)
                modeProperty.enumValueIndex;
            switch (mode)
            {
                case GameplayGeneralSettings.RecruitmentRenownReputationMode.Renown:
                    DrawRecruitmentModeProperty(nameof(GameplayGeneralSettings.MaxRenown));
                    DrawRecruitmentModeProperty(nameof(GameplayGeneralSettings.StartingRenown));
                    break;
                case GameplayGeneralSettings.RecruitmentRenownReputationMode.Reputation:
                    DrawRecruitmentModeProperty(nameof(GameplayGeneralSettings.StartingReputation));
                    DrawRecruitmentModeProperty(
                        nameof(GameplayGeneralSettings.PositiveReputationLabel)
                    );
                    DrawRecruitmentModeProperty(
                        nameof(GameplayGeneralSettings.NegativeReputationLabel)
                    );
                    break;
            }
        }

        private void DrawRecruitmentModeProperty(string propertyName)
        {
            var property = serializedObject.FindProperty(propertyName);
            if (property != null)
            {
                NaughtyEditorGUI.PropertyField_Layout(property, includeChildren: true);
            }
        }

        private void DrawReputationSettings(List<SerializedProperty> properties)
        {
            var modeProperty = serializedObject.FindProperty(
                nameof(GameplayGeneralSettings.UseRenownReputationForRecruitment)
            );
            var isReputationMode =
                modeProperty != null
                && (GameplayGeneralSettings.RecruitmentRenownReputationMode)
                    modeProperty.enumValueIndex
                    == GameplayGeneralSettings.RecruitmentRenownReputationMode.Reputation;

            foreach (var property in properties)
            {
                if (
                    property.name == nameof(GameplayGeneralSettings.BattleAdjacentReputationChange)
                    && !isReputationMode
                )
                {
                    continue;
                }

                if (
                    property.name == nameof(GameplayGeneralSettings.BattleAdjacentReputationChange)
                    && isReputationMode
                )
                {
                    var battleAdjacencyToggle = serializedObject.FindProperty(
                        nameof(GameplayGeneralSettings.BattleAdjacencyChangesReputation)
                    );
                    if (battleAdjacencyToggle != null && !battleAdjacencyToggle.boolValue)
                    {
                        continue;
                    }
                }

                NaughtyEditorGUI.PropertyField_Layout(property, includeChildren: true);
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
                // combat
                "Combat Mechanics"
                or "Combat Formulas"
                or "AI"
                or "Experience/Class"
                or "Experience/Level"
                or "Experience/Weapon"
                or "Extra Experience Types"
                or "Experience/Extra Types" => 1,
                // units/classes
                "Unit Classes"
                or "Characters"
                or "Default Stat Values"
                or "Range Constants"
                or "Extra Unit Stats"
                or "Level Up"
                or "Unit Body"
                or "Unit Animation"
                or "Skills" => 2,
                //presentation
                "UI" or "Visuals" or "Visuals/3D/Fog" or "Audio" or "Animations" or "Maps" => 3,
                // support
                "Support Settings" or "Reputation Settings" or "Recruitment" => 4,
                _ => 0,
            };
        }
    }
}
#endif
