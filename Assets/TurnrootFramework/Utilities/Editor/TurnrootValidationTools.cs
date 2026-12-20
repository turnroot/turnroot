using System.Collections.Generic;
using Turnroot.Characters;
using UnityEditor;
using UnityEngine;

namespace Turnroot.Utilities.Editor
{
    public static class TurnrootValidationTools
    {
        [MenuItem("Tools/Turnroot/Validation/Check Roster Ids")]
        public static void CheckRosterIds()
        {
            var rosters = new List<Roster>();
            foreach (var type in new[] { "GenericRoster", "PlayerTeamRoster" })
            {
                foreach (var guid in AssetDatabase.FindAssets($"t:{type}"))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var roster = AssetDatabase.LoadAssetAtPath<Roster>(path);
                    if (roster != null)
                    {
                        rosters.Add(roster);
                    }
                }
            }

            var byId = new Dictionary<string, List<Roster>>();
            foreach (var roster in rosters)
            {
                if (string.IsNullOrEmpty(roster.Id))
                {
                    Debug.LogWarning(
                        $"[Turnroot] Roster '{roster.name}' ({AssetDatabase.GetAssetPath(roster)}) has an empty Id.",
                        roster
                    );
                    continue;
                }

                if (!byId.TryGetValue(roster.Id, out var list))
                {
                    list = new List<Roster>();
                    byId[roster.Id] = list;
                }
                list.Add(roster);
            }

            int duplicateCount = 0;
            foreach (var pair in byId)
            {
                if (pair.Value.Count < 2)
                {
                    continue;
                }

                duplicateCount++;
                var paths = new List<string>();
                foreach (var roster in pair.Value)
                {
                    paths.Add(AssetDatabase.GetAssetPath(roster));
                }
                Debug.LogWarning(
                    $"[Turnroot] Roster Id '{pair.Key}' is shared by: {string.Join(", ", paths)}. Clear the Id on the duplicates and let it regenerate.",
                    pair.Value[0]
                );
            }

            Debug.Log(
                $"[Turnroot] Checked {rosters.Count} roster(s); {duplicateCount} duplicated Id(s) found."
            );
        }

        [MenuItem("Tools/Turnroot/Validation/Refresh Gameplay Dependent Assets")]
        public static void RefreshGameplayDependentAssets()
        {
            RefreshAssetsOfType("ObjectItem");
            RefreshAssetsOfType("CharacterClassData");
            RefreshAssetsOfType("CharacterData");
            Debug.Log("[Turnroot] Refreshed ObjectItem, CharacterClassData, and CharacterData assets.");
        }

        private static void RefreshAssetsOfType(string typeName)
        {
            foreach (var guid in AssetDatabase.FindAssets($"t:{typeName}"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }
    }
}
