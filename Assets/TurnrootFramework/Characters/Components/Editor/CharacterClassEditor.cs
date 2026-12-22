using System;
using System.Collections.Generic;
using System.Linq;
using NaughtyAttributes.Editor;
using Turnroot.GameSettings;
using UnityEditor;
using UnityEngine;

namespace Turnroot.Characters.CharacterClass
{
    /// <summary>
    /// Tabbed inspector for CharacterClassData. Fields are grouped into tabs and box groups by
    /// property path, with custom multi-select UI for allowed and pronoun-specific data.
    /// </summary>
    [CustomEditor(typeof(CharacterClassData))]
    public class CharacterClassEditor : NaughtyAttributes.Editor.NaughtyInspector
    {
        private static readonly string[] TabNames =
        {
            "Identity",
            "Visuals",
            "Stats",
            "Requirements",
            "Mastery",
        };

        private int _selectedTab;
        private SerializedProperty allowedPronounKeysProp;
        private SerializedProperty pronounClassModelPrefabsProp;

        protected override void OnEnable()
        {
            base.OnEnable();
            allowedPronounKeysProp = serializedObject.FindProperty("allowedPronounKeys");
            pronounClassModelPrefabsProp = serializedObject.FindProperty(
                "Identity.PronounClassModelPrefabs"
            );
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawScriptReference();

            var mode =
                GameplayGeneralSettings.Instance?.GetClassSelectionMode()
                ?? GameplayGeneralSettings.ClassSelectionMode.PromotionBased;
            EditorGUILayout.HelpBox($"Project Class Selection mode: {mode}", MessageType.Info);

            EditorGUILayout.Space(4);
            _selectedTab = GUILayout.Toolbar(_selectedTab, TabNames, GUILayout.MinHeight(25));
            EditorGUILayout.Space(6);

            switch (_selectedTab)
            {
                case 0:
                    DrawIdentityTab();
                    break;
                case 1:
                    DrawVisualsTab();
                    break;
                case 2:
                    DrawStatsTab();
                    break;
                case 3:
                    DrawRequirementsTab(mode);
                    break;
                case 4:
                    DrawMasteryTab();
                    break;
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

        private void DrawIdentityTab()
        {
            DrawGroup(
                "Class",
                "Identity.ClassName",
                "Identity.Description",
                "Identity.Icon",
                "Identity.ClassTier",
                "Identity.IsMagic",
                "Identity.CanHeal",
                "Identity.IsUnique"
            );
            DrawGroup(
                "Movement",
                "Identity.MovementType",
                "Identity.Movement",
                "Identity.MountPrefab",
                "Identity.MountAnimator",
                "Identity.MountOffset"
            );
            DrawAllowedPronouns();
        }

        private void DrawVisualsTab()
        {
            DrawGroup("Outfit", "HasOutfit", "Identity.ClassModelPrefab");
            DrawGroup("Textures", "Identity.Base", "Identity.MSE", "Identity.TintMask");
            DrawPronounClassModels();
        }

        private void DrawStatsTab()
        {
            DrawGroup("Stat Minimums", "Stats.StatMinimums");
            DrawGroup("Stat Caps", "Stats.StatCaps");
            DrawGroup("Stat Bonuses", "Stats.StatBonuses");
            DrawGroup("Growth Rate Modifiers", "Stats.GrowthRateModifiers");
            DrawGroup("Class Change Bonuses", "Stats.ClassChangeBonuses");
        }

        private void DrawRequirementsTab(GameplayGeneralSettings.ClassSelectionMode mode)
        {
            DrawGroup(
                "Eligibility",
                "Requirements.MinimumLevelRequirement",
                "Requirements.CertificationItem",
                "Requirements.AllowedSpecies"
            );
            DrawGroup("Weapon Types", "Requirements.AllowedWeaponTypes");
            DrawGroup("Experience", "Requirements.ExperienceRequirements");
            DrawGroup("Required Stats", "Requirements.MinimumStats");

            if (mode == GameplayGeneralSettings.ClassSelectionMode.PromotionBased)
            {
                DrawGroup("Promotion Paths", "Requirements.PromotionPaths");
            }
        }

        private void DrawMasteryTab()
        {
            DrawGroup("Innate Skills", "Mastery.InnateSkills");
            DrawGroup("Mastery", "Mastery.MasteredSkill");
            DrawGroup("Weapon Level Bonuses", "Mastery.WeaponLevelBonuses");
        }

        private void DrawGroup(string title, params string[] propertyPaths)
        {
            var visible = new List<SerializedProperty>();
            foreach (var path in propertyPaths)
            {
                var prop = serializedObject.FindProperty(path);
                if (prop == null)
                {
                    EditorGUILayout.HelpBox(
                        $"Missing serialized property: {path}",
                        MessageType.Warning
                    );
                    continue;
                }

                if (PropertyUtility.IsVisible(prop))
                {
                    visible.Add(prop);
                }
            }

            if (visible.Count == 0)
            {
                return;
            }

            NaughtyEditorGUI.BeginBoxGroup_Layout(title);
            foreach (var prop in visible)
            {
                NaughtyEditorGUI.PropertyField_Layout(prop, includeChildren: true);
            }
            NaughtyEditorGUI.EndBoxGroup_Layout();
        }

        private void DrawAllowedPronouns()
        {
            var pronounKeys = Subclasses.Pronouns.GetAvailablePronounKeys();

            NaughtyEditorGUI.BeginBoxGroup_Layout("Allowed Pronouns");
            if (pronounKeys == null || pronounKeys.Length == 0)
            {
                EditorGUILayout.HelpBox("No pronoun sets are available.", MessageType.Warning);
            }
            else
            {
                // Read current (serialized) list into a HashSet for quick lookup
                var currentSet = new HashSet<string>();
                for (var i = 0; i < allowedPronounKeysProp.arraySize; i++)
                {
                    var val = allowedPronounKeysProp.GetArrayElementAtIndex(i).stringValue;
                    if (!string.IsNullOrEmpty(val))
                    {
                        currentSet.Add(val);
                    }
                }

                EditorGUI.indentLevel++;
                foreach (var key in pronounKeys)
                {
                    var has = currentSet.Contains(key);
                    var newHas = EditorGUILayout.ToggleLeft(key, has);
                    if (newHas && !has)
                    {
                        currentSet.Add(key);
                    }
                    else if (!newHas && has)
                    {
                        currentSet.Remove(key);
                    }
                }
                EditorGUI.indentLevel--;

                // Write back set to serialized property (keep order same as pronounKeys)
                allowedPronounKeysProp.ClearArray();
                var pIdx = 0;
                foreach (var key in pronounKeys)
                {
                    if (!currentSet.Contains(key))
                    {
                        continue;
                    }

                    allowedPronounKeysProp.InsertArrayElementAtIndex(pIdx);
                    allowedPronounKeysProp.GetArrayElementAtIndex(pIdx).stringValue = key;
                    pIdx++;
                }
            }
            NaughtyEditorGUI.EndBoxGroup_Layout();
        }

        private void DrawPronounClassModels()
        {
            var pronounKeys = Subclasses.Pronouns.GetAvailablePronounKeys();

            NaughtyEditorGUI.BeginBoxGroup_Layout("Pronoun-specific Class Models");
            if (pronounClassModelPrefabsProp == null)
            {
                EditorGUILayout.HelpBox(
                    "Pronoun model array not found on this asset.",
                    MessageType.Warning
                );
            }
            else if (pronounKeys == null || pronounKeys.Length == 0)
            {
                EditorGUILayout.HelpBox("No pronoun keys available to assign.", MessageType.Info);
            }
            else
            {
                EditorGUI.indentLevel++;
                foreach (var key in pronounKeys)
                {
                    // Find existing array element for this key (if any)
                    var foundIndex = -1;
                    for (var i = 0; i < pronounClassModelPrefabsProp.arraySize; i++)
                    {
                        var el = pronounClassModelPrefabsProp.GetArrayElementAtIndex(i);
                        var keyProp = el.FindPropertyRelative("pronounKey");
                        if (
                            string.Equals(
                                keyProp.stringValue,
                                key,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            foundIndex = i;
                            break;
                        }
                    }

                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField(key, GUILayout.Width(80));

                    if (foundIndex >= 0)
                    {
                        var el = pronounClassModelPrefabsProp.GetArrayElementAtIndex(foundIndex);
                        var prefabProp = el.FindPropertyRelative("prefab");
                        EditorGUILayout.PropertyField(prefabProp, GUIContent.none);

                        if (GUILayout.Button("Remove", GUILayout.Width(70)))
                        {
                            pronounClassModelPrefabsProp.DeleteArrayElementAtIndex(foundIndex);
                        }
                    }
                    else
                    {
                        EditorGUILayout.LabelField("(no override)", GUILayout.MaxWidth(120));
                        if (GUILayout.Button("Add", GUILayout.Width(50)))
                        {
                            var insertIdx = pronounClassModelPrefabsProp.arraySize;
                            pronounClassModelPrefabsProp.InsertArrayElementAtIndex(insertIdx);
                            var newEl = pronounClassModelPrefabsProp.GetArrayElementAtIndex(
                                insertIdx
                            );
                            newEl.FindPropertyRelative("pronounKey").stringValue = key;
                            newEl.FindPropertyRelative("prefab").objectReferenceValue = null;
                        }
                    }

                    EditorGUILayout.EndHorizontal();
                }
                EditorGUI.indentLevel--;
            }
            NaughtyEditorGUI.EndBoxGroup_Layout();
        }
    }
}
