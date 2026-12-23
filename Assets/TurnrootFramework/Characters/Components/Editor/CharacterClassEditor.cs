using System;
using System.Collections.Generic;
using System.Linq;
using NaughtyAttributes.Editor;
using Turnroot.Characters.Stats;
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

        private const float StatLabelWidth = 120f;
        private const float StatColumnWidth = 80f;

        // Fixed-stat list names shown in the stat table. Growth is shown in its own table.
        private static readonly string[] StatTableListNames =
        {
            "StatMinimums",
            "StatCaps",
            "StatBonuses",
            "ClassChangeBonuses",
        };

        private static readonly string[] StatTableHeaders = { "Min", "Cap", "Bonus", "Change" };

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
            DrawOutfitGroup();
            NaughtyEditorGUI.BeginBoxGroup_Layout("Textures");
            EditorGUILayout.HelpBox(
                "Class textures are applied to every class outfit material that exposes them.\n"
                    + "- Base: the base color texture (_BaseMap).\n"
                    + "- Tint Mask: the RGB mask (_TintMask) that picks which region takes each accent color. Skin regions are where all three channels are white.",
                MessageType.Info
            );
            NaughtyEditorGUI.PropertyField_Layout(
                serializedObject.FindProperty("Identity.Base"),
                includeChildren: true
            );
            NaughtyEditorGUI.PropertyField_Layout(
                serializedObject.FindProperty("Identity.TintMask"),
                includeChildren: true
            );
            NaughtyEditorGUI.EndBoxGroup_Layout();
            DrawPronounClassModels();
        }

        private void DrawStatsTab()
        {
            var stats = serializedObject.FindProperty("Stats");
            if (stats == null)
            {
                EditorGUILayout.HelpBox("Missing serialized property: Stats", MessageType.Warning);
                return;
            }

            NaughtyEditorGUI.BeginBoxGroup_Layout("Stats");
            EditorGUILayout.HelpBox(
                "Min: a unit below this value is raised to it when changing into this class (0 = none).\n"
                    + "Cap: the highest value this class allows the stat to reach (0 = none).\n"
                    + "Bonus: a flat amount added to the stat while in this class.\n"
                    + "Change: a one-time bonus applied when a unit first changes into this class.",
                MessageType.Info
            );

            DrawTableHeader("Stat", StatTableHeaders);
            foreach (var type in GetUnboundedStatTypes())
            {
                DrawStatRow(type.ToString(), stats, StatTableListNames, false, (int)type);
            }
            NaughtyEditorGUI.EndBoxGroup_Layout();

            NaughtyEditorGUI.BeginBoxGroup_Layout("Growth Rates");
            EditorGUILayout.HelpBox(
                "Growth %: the chance (-100 to 100) that a stat rises on level up. It is added to the "
                    + "character's personal growth rate. Health is the only bounded stat in class data, "
                    + "and its growth is set here.",
                MessageType.Info
            );

            DrawTableHeader("Stat", new[] { "Growth %" });
            foreach (var type in GetUnboundedStatTypes())
            {
                DrawGrowthRow(type.ToString(), stats, false, (int)type);
            }
            DrawGrowthRow(BoundedStatType.Health.ToString(), stats, true, (int)BoundedStatType.Health);
            NaughtyEditorGUI.EndBoxGroup_Layout();
        }

        private static void DrawTableHeader(string labelHeader, string[] columnHeaders)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(labelHeader, EditorStyles.boldLabel, GUILayout.Width(StatLabelWidth));
            foreach (var header in columnHeaders)
            {
                GUILayout.Label(header, EditorStyles.boldLabel, GUILayout.Width(StatColumnWidth));
            }
            EditorGUILayout.EndHorizontal();
        }

        private static void DrawStatRow(
            string label,
            SerializedProperty stats,
            string[] listNames,
            bool isBounded,
            int statType
        )
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(StatLabelWidth));
            foreach (var listName in listNames)
            {
                var valueProp = FindStatValue(
                    stats.FindPropertyRelative(listName),
                    isBounded,
                    statType
                );
                if (valueProp == null)
                {
                    GUILayout.Label(
                        "-",
                        EditorStyles.centeredGreyMiniLabel,
                        GUILayout.Width(StatColumnWidth)
                    );
                }
                else
                {
                    EditorGUILayout.PropertyField(
                        valueProp,
                        GUIContent.none,
                        GUILayout.Width(StatColumnWidth)
                    );
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        // Growth is a whole-number percentage in [-100, 100], stored in the modifier's float value.
        private static void DrawGrowthRow(string label, SerializedProperty stats, bool isBounded, int statType)
        {
            const float suffixWidth = 16f;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(StatLabelWidth));
            var valueProp = FindStatValue(stats.FindPropertyRelative("GrowthRateModifiers"), isBounded, statType);
            if (valueProp == null)
            {
                GUILayout.Label("-", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(StatColumnWidth));
            }
            else
            {
                int displayed = Mathf.RoundToInt(valueProp.floatValue);
                int edited = Mathf.Clamp(
                    EditorGUILayout.IntField(displayed, GUILayout.Width(StatColumnWidth - suffixWidth)),
                    -100,
                    100
                );
                if (edited != displayed)
                {
                    valueProp.floatValue = edited;
                }
                GUILayout.Label("%", GUILayout.Width(suffixWidth));
            }
            EditorGUILayout.EndHorizontal();
        }

        // Stats are fixed by the class data (see CharacterClassData.ValidateStatLists), so rows are
        // read-only labels and only the value cells are editable.
        private static IEnumerable<UnboundedStatType> GetUnboundedStatTypes() =>
            Enum.GetValues(typeof(UnboundedStatType))
                .Cast<UnboundedStatType>()
                .Where(type => type != UnboundedStatType.Movement);

        private static SerializedProperty FindStatValue(
            SerializedProperty list,
            bool isBounded,
            int statType
        )
        {
            if (list == null)
            {
                return null;
            }

            string typeField = isBounded ? "boundedStatType" : "unboundedStatType";
            for (int i = 0; i < list.arraySize; i++)
            {
                var entry = list.GetArrayElementAtIndex(i);
                if (
                    entry.FindPropertyRelative("isBounded").boolValue == isBounded
                    && entry.FindPropertyRelative(typeField).intValue == statType
                )
                {
                    return entry.FindPropertyRelative("value");
                }
            }

            return null;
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

            if (mode == GameplayGeneralSettings.ClassSelectionMode.PromotionBased)
            {
                DrawGroup("Promotion Paths", "Requirements.PromotionPaths");
            }
        }

        private void DrawMasteryTab()
        {
            DrawUnlabeledListGroup("Innate Skills", "Mastery.InnateSkills");
            DrawGroup("Mastery", "Mastery.MasteredSkill");
            DrawUnlabeledListGroup("Weapon Level Bonuses", "Mastery.WeaponLevelBonuses");
        }

        // The box title names the list, so the list's own foldout label is left blank.
        private void DrawUnlabeledListGroup(string title, string propertyPath)
        {
            var prop = serializedObject.FindProperty(propertyPath);
            if (prop == null)
            {
                EditorGUILayout.HelpBox(
                    $"Missing serialized property: {propertyPath}",
                    MessageType.Warning
                );
                return;
            }

            NaughtyEditorGUI.BeginBoxGroup_Layout(title);
            EditorGUILayout.PropertyField(prop, GUIContent.none, includeChildren: true);
            NaughtyEditorGUI.EndBoxGroup_Layout();
        }

        private void DrawOutfitGroup()
        {
            var hasOutfit = serializedObject.FindProperty("HasOutfit");
            var prefab = serializedObject.FindProperty("Identity.ClassModelPrefab");
            if (hasOutfit == null || prefab == null)
            {
                DrawGroup("Outfit", "HasOutfit", "Identity.ClassModelPrefab");
                return;
            }

            NaughtyEditorGUI.BeginBoxGroup_Layout("Outfit");
            NaughtyEditorGUI.PropertyField_Layout(hasOutfit, includeChildren: true);
            EditorGUILayout.HelpBox(
                "Class Model Prefab is a prefab containing only the class outfit meshes.\n"
                    + "- Each mesh is a SkinnedMeshRenderer tagged with UnitOutfitPart. Exactly one mesh is Part = Body, and any other mesh is Part = Hat.\n"
                    + "- Do not add UnitModelParts. The game adds it at runtime to the unit root and fills in the outfit, head/hands, hair, and armature.\n"
                    + "- Do not include a Hair mesh. Hair comes from the character's own prefab, and only unique characters get it.\n"
                    + "- Materials should expose the class texture properties (_BaseMap, _TintMask) so class textures apply. Use TurnrootClassOutfitCelShader.",
                MessageType.Info
            );
            NaughtyEditorGUI.PropertyField_Layout(prefab, includeChildren: true);
            NaughtyEditorGUI.EndBoxGroup_Layout();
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
            EditorGUILayout.HelpBox(
                "Optional overrides. When a unit's pronouns match an entry's key, that entry's prefab is used instead of Class Model Prefab.\n"
                    + "- Each override must follow the same rules as Class Model Prefab: UnitOutfitPart on every mesh, exactly one Body, and no Hair mesh.\n"
                    + "- Leave an override out to use Class Model Prefab for that pronoun set.\n"
                    + "- Class textures above still apply to overrides.",
                MessageType.Info
            );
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
