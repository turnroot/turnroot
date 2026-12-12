#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Turnroot.Characters.Components;
using UnityEditor;
using UnityEngine;

namespace Turnroot.Characters.Editor
{
    [CustomEditor(typeof(SupportRelationshipTable))]
    public class SupportRelationshipTableEditor : UnityEditor.Editor
    {
        private const float RowHeaderWidth = 140f;
        private const float CellWidth = 42f;
        private const float CellHeight = 24f;

        private Vector2 _matrixScroll;
        private Vector2 _detailScroll;
        private List<CharacterData> _characters;
        private int _selectedPairingIndex = -1;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var table = (SupportRelationshipTable)target;
            table.Pairings ??= new List<SupportRelationshipTable.SupportPairing>();
            _characters ??= LoadCharacters();

            DrawHeader(table);
            EditorGUILayout.Space(6);
            DrawMatrix(table);
            EditorGUILayout.Space(8);
            DrawIssues(table);
            EditorGUILayout.Space(8);
            DrawSelectedPairing(table);

            if (serializedObject.hasModifiedProperties)
            {
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }

        private void DrawHeader(SupportRelationshipTable table)
        {
            EditorGUILayout.LabelField("Support Pairing Matrix", EditorStyles.largeLabel);
            EditorGUILayout.HelpBox(
                "Green: one pairing. Yellow: duplicate pairing. Red: invalid/self pairing. "
                    + "Gray: no pairing. Click a cell to create or edit.",
                MessageType.Info
            );

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh Characters", GUILayout.Width(140)))
                {
                    _characters = LoadCharacters();
                }

                EditorGUILayout.LabelField(
                    $"{_characters.Count} characters · {table.Pairings.Count} pairings",
                    EditorStyles.miniLabel
                );
            }
        }

        private void DrawMatrix(SupportRelationshipTable table)
        {
            if (_characters.Count == 0)
            {
                EditorGUILayout.HelpBox("No CharacterData assets found.", MessageType.Warning);
                return;
            }

            _matrixScroll = EditorGUILayout.BeginScrollView(_matrixScroll, GUILayout.MinHeight(280));
            float matrixWidth =
                RowHeaderWidth + (_characters.Count * CellWidth);

            using (new EditorGUILayout.HorizontalScope(GUILayout.Width(matrixWidth)))
            {
                GUILayout.Space(RowHeaderWidth);
                foreach (var character in _characters)
                {
                    EditorGUILayout.LabelField(
                        GetShortName(character),
                        EditorStyles.miniBoldLabel,
                        GUILayout.Width(CellWidth),
                        GUILayout.Height(38)
                    );
                }
            }

            for (int row = 0; row < _characters.Count; row++)
            {
                var rowCharacter = _characters[row];
                using (new EditorGUILayout.HorizontalScope(GUILayout.Width(matrixWidth)))
                {
                    EditorGUILayout.LabelField(
                        rowCharacter.DisplayName,
                        GUILayout.Width(RowHeaderWidth),
                        GUILayout.Height(CellHeight)
                    );

                    for (int column = 0; column < _characters.Count; column++)
                    {
                        var columnCharacter = _characters[column];
                        DrawMatrixCell(table, rowCharacter, columnCharacter, row == column);
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawMatrixCell(
            SupportRelationshipTable table,
            CharacterData a,
            CharacterData b,
            bool diagonal
        )
        {
            if (diagonal)
            {
                GUI.enabled = false;
                GUILayout.Button("—", GUILayout.Width(CellWidth), GUILayout.Height(CellHeight));
                GUI.enabled = true;
                return;
            }

            var indices = FindPairingIndices(table, a, b);
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor =
                indices.Count == 1 ? new Color(0.35f, 0.75f, 0.4f)
                : indices.Count > 1 ? new Color(0.9f, 0.72f, 0.25f)
                : new Color(0.35f, 0.35f, 0.35f);

            string label = indices.Count == 0 ? ""
                : indices.Count == 1 ? GetMaxRank(table.Pairings[indices[0]])
                : $"×{indices.Count}";

            if (GUILayout.Button(label, GUILayout.Width(CellWidth), GUILayout.Height(CellHeight)))
            {
                if (indices.Count == 0)
                {
                    AddPairing(table, a, b);
                }
                else
                {
                    _selectedPairingIndex = indices[0];
                }
            }

            GUI.backgroundColor = previous;
        }

        private void DrawIssues(SupportRelationshipTable table)
        {
            var duplicateGroups = table.Pairings
                .Select((pairing, index) => new { pairing, index })
                .Where(entry =>
                    entry.pairing.CharacterA != null
                    && entry.pairing.CharacterB != null
                )
                .GroupBy(entry =>
                {
                    string a = AssetDatabase.AssetPathToGUID(
                        AssetDatabase.GetAssetPath(entry.pairing.CharacterA)
                    );
                    string b = AssetDatabase.AssetPathToGUID(
                        AssetDatabase.GetAssetPath(entry.pairing.CharacterB)
                    );
                    return string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
                })
                .Where(group => group.Count() > 1)
                .ToList();

            int invalidCount = table.Pairings.Count(pairing =>
                pairing.CharacterA == null
                || pairing.CharacterB == null
                || pairing.CharacterA == pairing.CharacterB
            );

            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
            if (duplicateGroups.Count == 0 && invalidCount == 0)
            {
                EditorGUILayout.HelpBox("No duplicate or invalid pairings found.", MessageType.None);
                return;
            }

            EditorGUILayout.HelpBox(
                $"{duplicateGroups.Count} duplicate pair(s), {invalidCount} invalid entry/entries.",
                MessageType.Warning
            );
        }

        private void DrawSelectedPairing(SupportRelationshipTable table)
        {
            if (
                _selectedPairingIndex < 0
                || _selectedPairingIndex >= table.Pairings.Count
            )
            {
                EditorGUILayout.HelpBox(
                    "Select a matrix cell to edit its pairing inline.",
                    MessageType.None
                );
                return;
            }

            EditorGUILayout.LabelField(
                $"Pairing {_selectedPairingIndex + 1}",
                EditorStyles.boldLabel
            );
            var pairings = serializedObject.FindProperty("Pairings");
            if (pairings == null || _selectedPairingIndex >= pairings.arraySize)
            {
                return;
            }

            _detailScroll = EditorGUILayout.BeginScrollView(
                _detailScroll,
                GUILayout.MinHeight(150),
                GUILayout.MaxHeight(320)
            );
            var pairingProperty = pairings.GetArrayElementAtIndex(_selectedPairingIndex);
            DrawExpandedProperty(pairingProperty.FindPropertyRelative("CharacterA"), "Character A");
            DrawExpandedProperty(pairingProperty.FindPropertyRelative("CharacterB"), "Character B");
            DrawExpandedProperty(
                pairingProperty.FindPropertyRelative("MaxSupportLevel"),
                "Max Support Level"
            );
            DrawExpandedProperty(
                pairingProperty.FindPropertyRelative("SupportGainMultiplier"),
                "Support Gain Multiplier"
            );

            var conversations = pairingProperty.FindPropertyRelative("SupportConversations");
            if (conversations != null)
            {
                conversations.isExpanded = true;
                for (int i = 0; i < conversations.arraySize; i++)
                {
                    var conversation = conversations.GetArrayElementAtIndex(i);
                    conversation.isExpanded = true;
                    var supportLevel = conversation.FindPropertyRelative("SupportLevel");
                    if (supportLevel != null)
                    {
                        supportLevel.isExpanded = true;
                    }
                }

                EditorGUILayout.PropertyField(
                    conversations,
                    new GUIContent("Support Conversations"),
                    includeChildren: true
                );
            }
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Ping Characters"))
                {
                    var selectedPairing = table.Pairings[_selectedPairingIndex];
                    if (selectedPairing.CharacterA != null)
                    {
                        EditorGUIUtility.PingObject(selectedPairing.CharacterA);
                    }
                    if (selectedPairing.CharacterB != null)
                    {
                        EditorGUIUtility.PingObject(selectedPairing.CharacterB);
                    }
                }

                GUI.backgroundColor = new Color(0.9f, 0.35f, 0.35f);
                if (GUILayout.Button("Remove Pairing"))
                {
                    Undo.RecordObject(table, "Remove Support Pairing");
                    table.Pairings.RemoveAt(_selectedPairingIndex);
                    _selectedPairingIndex = -1;
                }
                GUI.backgroundColor = Color.white;
            }
        }

        private static void DrawExpandedProperty(SerializedProperty property, string label)
        {
            if (property == null)
            {
                return;
            }

            property.isExpanded = true;
            EditorGUILayout.PropertyField(property, new GUIContent(label), includeChildren: true);
        }

        private void AddPairing(
            SupportRelationshipTable table,
            CharacterData a,
            CharacterData b
        )
        {
            Undo.RecordObject(table, "Add Support Pairing");
            table.Pairings.Add(
                new SupportRelationshipTable.SupportPairing
                {
                    CharacterA = a,
                    CharacterB = b,
                    SupportGainMultiplier = 1f,
                    SupportConversations = new List<SupportRelationshipTable.SupportConversation>(),
                }
            );
            _selectedPairingIndex = table.Pairings.Count - 1;
        }

        private static List<int> FindPairingIndices(
            SupportRelationshipTable table,
            CharacterData a,
            CharacterData b
        )
        {
            var indices = new List<int>();
            for (int i = 0; i < table.Pairings.Count; i++)
            {
                var pairing = table.Pairings[i];
                if (
                    pairing.CharacterA == a && pairing.CharacterB == b
                    || pairing.CharacterA == b && pairing.CharacterB == a
                )
                {
                    indices.Add(i);
                }
            }
            return indices;
        }

        private static string GetMaxRank(SupportRelationshipTable.SupportPairing pairing) =>
            pairing.MaxSupportLevel?.Value ?? "A";

        private static string GetShortName(CharacterData character)
        {
            string name = character?.DisplayName ?? "?";
            return name.Length <= 7 ? name : name.Substring(0, 7);
        }

        private static bool IsEligibleForSupportMatrix(CharacterData character)
        {
            if (character == null)
            {
                return false;
            }

            if (character.Which is CharacterWhich.AVATAR or CharacterWhich.ALLY)
            {
                return true;
            }

            return character.Which == CharacterWhich.ENEMY && character.IsRecruitable;
        }

        private static List<CharacterData> LoadCharacters()
        {
            var guids = AssetDatabase.FindAssets("t:CharacterData");
            return guids
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<CharacterData>)
                .Where(IsEligibleForSupportMatrix)
                .Distinct()
                .OrderBy(character => character.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
#endif
