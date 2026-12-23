using System;
using System.Collections.Generic;
using System.Linq;
using Turnroot.Characters.Stats;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Turnroot.Characters.CharacterClass
{
    public partial class CharacterClassData : ScriptableObject
    {
        /// <summary>
        /// Validate class data when modified in editor.
        /// </summary>
        private void OnValidate()
        {
            // Update cached mode so ShowIf can see changes
            _cachedClassSelectionMode = GetProjectClassSelectionMode();

            ValidateStatLists();
            ValidatePromotionPaths();
#if UNITY_EDITOR
            ForceInspectorRefresh();
#endif
        }

        private OperationResult ValidateStatLists()
        {
            Stats ??= new ClassStats();
            Stats.StatMinimums ??= new List<UnboundedStatModifier>();
            Stats.StatCaps ??= new List<UnboundedStatModifier>();
            Stats.StatBonuses ??= new List<UnboundedStatModifier>();
            Stats.GrowthRateModifiers ??= new List<UnboundedStatModifier>();
            Stats.ClassChangeBonuses ??= new List<UnboundedStatModifier>();

            var classStatTypes = Enum
                .GetValues(typeof(UnboundedStatType))
                .Cast<UnboundedStatType>()
                .Where(statType => statType != UnboundedStatType.Movement);
            ValidateUnboundedStatList(
                Stats.StatMinimums,
                classStatTypes,
                nameof(Stats.StatMinimums),
                statType => new UnboundedStatModifier(statType, 0)
            );
            ValidateUnboundedStatList(
                Stats.StatCaps,
                classStatTypes,
                nameof(Stats.StatCaps),
                statType => new UnboundedStatModifier(statType, 0)
            );
            ValidateUnboundedStatList(
                Stats.StatBonuses,
                classStatTypes,
                nameof(Stats.StatBonuses),
                statType => new UnboundedStatModifier(statType, 0)
            );
            ValidateUnboundedStatList(
                Stats.GrowthRateModifiers,
                classStatTypes,
                nameof(Stats.GrowthRateModifiers),
                statType => new UnboundedStatModifier(statType, 0),
                includesHealthGrowth: true
            );
            ValidateUnboundedStatList(
                Stats.ClassChangeBonuses,
                classStatTypes,
                nameof(Stats.ClassChangeBonuses),
                statType => new UnboundedStatModifier(statType, 0)
            );

            return OperationResult.Successful();
        }

        private void ValidateUnboundedStatList(
            List<UnboundedStatModifier> list,
            IEnumerable<UnboundedStatType> defaults,
            string listName,
            Func<UnboundedStatType, UnboundedStatModifier> creator,
            bool includesHealthGrowth = false
        )
        {
            var defaultList = defaults is ICollection<UnboundedStatType> c
                ? c
                : new List<UnboundedStatType>(defaults);

            // Class lists hold only the fixed unbounded stat set. The only bounded entry allowed is
            // Health growth, and only when includesHealthGrowth is set; anything else is dropped.
            var seen = new HashSet<UnboundedStatType>();
            bool hasHealth = false;
            list.RemoveAll(modifier =>
            {
                if (modifier.isBounded)
                {
                    bool keep = includesHealthGrowth && modifier.IsHpGrowth && !hasHealth;
                    hasHealth |= keep;
                    return !keep;
                }

                return !defaultList.Contains(modifier.unboundedStatType)
                    || !seen.Add(modifier.unboundedStatType);
            });

            foreach (var statType in defaultList)
            {
                if (!list.Exists(m => !m.isBounded && m.unboundedStatType == statType))
                {
                    list.Add(creator(statType));
                }
            }

            if (includesHealthGrowth && !hasHealth)
            {
                list.Add(new UnboundedStatModifier(BoundedStatType.Health, 0f));
            }
        }

        private void ValidatePromotionPaths()
        {
            if (Requirements.PromotionPaths == null || Requirements.PromotionPaths.Count == 0)
            {
                return;
            }

            // Warn if project is configured for requirement-based selection but promotion paths were set
            if (
                GetProjectClassSelectionMode()
                == GameplayGeneralSettings.ClassSelectionMode.RequirementBased
            )
            {
                $"{name}: PromotionPaths are configured but project ClassSelection mode is RequirementBased — promotion paths will be ignored at runtime.".LogWarning();
            }

            if (Requirements.PromotionPaths.Contains(this))
            {
                $"{name}: Class cannot have itself in its promotion paths. This creates a cycle.".LogWarning();
            }

            // Check for simple 2-step cycles (A -> B -> A)
            foreach (var promotion in Requirements.PromotionPaths)
            {
                if (
                    promotion != null
                    && promotion.Requirements.PromotionPaths != null
                    && promotion.Requirements.PromotionPaths.Contains(this)
                )
                {
                    $"{name}: Detected circular promotion path with {promotion.Identity.ClassName}. This may cause issues.".LogWarning();
                }
            }
        }

#if UNITY_EDITOR
        private void ForceInspectorRefresh()
        {
            // Force inspector refresh when validating to update ShowIf conditions
            // This ensures promotion/requirement fields show/hide correctly based on GameplayGeneralSettings
            EditorApplication.delayCall += () =>
            {
                if (this != null)
                {
                    EditorUtility.SetDirty(this);
                }
            };
        }
#endif

    }
}
