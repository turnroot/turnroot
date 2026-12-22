using System;
using System.Collections.Generic;
using System.Linq;
using Turnroot.Characters.CharacterClass;
using Turnroot.Characters.Components;
using Turnroot.Characters.Components.Support;
using Turnroot.Characters.Stats;
using Turnroot.Characters.StatusEffects;
using Turnroot.Gameplay.Brain;
using Turnroot.Gameplay.Maps;
using Turnroot.GameSettings;
using Turnroot.Skills;
using Turnroot.Utilities;
using UnityEngine;
using UnityEngine.Splines;

namespace Turnroot.Characters
{
    /// <summary>
    /// Runtime instance of a character. Core state and initialization.
    /// Functionality is split across partial class files in Components/InstanceComponents:
    /// - CharacterBattleStats.cs: Battle statistics tracking
    /// - CharacterProgression.cs: Level up, stat growth, experience ranks
    /// - CharacterStatusEffects.cs: Status effect management
    /// - CharacterSupportSystem.cs: Support relationships
    /// - CharacterClassManager.cs: Class management and requirements
    /// - CharacterSkillManager.cs: Skill management
    /// </summary>
    [Serializable]
    public partial class CharacterInstance : Serialization.IPostDeserialize, IHasStats
    {
        #region Serialized Fields
        [NonSerialized]
        private Vector2Int _mapGridPosition = new(-9999, -9999);

        [NonSerialized]
        private bool _isDefeatedInCurrentBattle = false;

        [NonSerialized]
        private bool _wasSpawnedDuringBattle = false;

        [NonSerialized]
        private bool _isBattleCopy;

        [NonSerialized]
        private CharacterInstance _persistentSource;

        [NonSerialized]
        private string _id;

        [NonSerialized]
        private CharacterData _characterTemplate;

        [NonSerialized]
        private SkinnedMeshRenderer _meshRenderer;

        [NonSerialized]
        private bool _useBattleModel = true;

        [NonSerialized]
        private int _currentLevel = 1;

        [NonSerialized]
        private int _currentExp = 0;

        [NonSerialized]
        private List<BoundedCharacterStat> _runtimeBoundedStats = new();

        [NonSerialized]
        private List<CharacterStat> _runtimeUnboundedStats = new();

        [NonSerialized]
        private CharacterInventoryInstance _inventoryInstance;

        [NonSerialized]
        private List<SkillInstance> _skillInstances = new();

        [NonSerialized]
        private List<SupportRelationshipInstance> _supportRelationships = new();

        [NonSerialized]
        private List<ExperienceRankInstance> _experienceRanks = new();

        [NonSerialized]
        private CharacterClassDataInstance _currentClass;

        [NonSerialized]
        private ProgressionLevel? _currentProgressionTier;

        [NonSerialized]
        public List<CharacterClassData> _equippedClassHistory = new();

        [NonSerialized]
        private List<StatusEffectInstance> _activeStatusEffects = new();

        [NonSerialized]
        private GameObject _currentWeaponPrefab;

        [NonSerialized]
        private GameObject _currentShieldPrefab;

        [NonSerialized]
        private bool _isMounted;

        [NonSerialized]
        private GameObject _currentMountModel;

        [NonSerialized]
        public UnitAnimationDriver AnimationDriver;

        [NonSerialized]
        public AnimatorOverrideController AnimationController;
        #endregion

        #region Properties
        public Vector2Int MapGridPosition
        {
            get => _mapGridPosition;
            set => _mapGridPosition = value;
        }
        public GameObject CurrentWeaponPrefab
        {
            get => _currentWeaponPrefab;
            set => _currentWeaponPrefab = value;
        }

        public GameObject CurrentShieldPrefab
        {
            get => _currentShieldPrefab;
            set => _currentShieldPrefab = value;
        }

        public bool IsMounted
        {
            get => _isMounted;
            set => _isMounted = value;
        }

        public GameObject CurrentMountModel
        {
            get => _currentMountModel;
            set => _currentMountModel = value;
        }

        public bool IsDefeatedInCurrentBattle
        {
            get => _isDefeatedInCurrentBattle;
            set => _isDefeatedInCurrentBattle = value;
        }
        public bool WasSpawnedDuringBattle
        {
            get => _wasSpawnedDuringBattle;
            set => _wasSpawnedDuringBattle = value;
        }
        public bool IsBattleCopy => _isBattleCopy;
        public bool IsSelectedForBattle { get; set; } = false;
        public bool UseBattleModel => _useBattleModel;
        public SkinnedMeshRenderer Renderer => _meshRenderer;
        public string Id => _id;
        public CharacterData CharacterTemplate => _characterTemplate;
        public int CurrentLevel => _currentLevel;
        public int CurrentExp => _currentExp;
        public List<BoundedCharacterStat> RuntimeBoundedStats => _runtimeBoundedStats;
        public List<CharacterStat> RuntimeUnboundedStats => _runtimeUnboundedStats;
        public CharacterInventoryInstance InventoryInstance => _inventoryInstance;
        public List<SkillInstance> SkillInstances => _skillInstances;
        public List<ExperienceRankInstance> ExperienceRanks => _experienceRanks;
        public CharacterClassDataInstance CurrentClass => _currentClass;
        public CharacterClassData CurrentClassTemplate =>
            _currentClass?.ClassData ?? _characterTemplate?.StartingClass;
        public ProgressionLevel? CurrentProgressionTier
        {
            get => _currentProgressionTier;
            set => _currentProgressionTier = value;
        }
        public IReadOnlyList<StatusEffectInstance> ActiveStatusEffects => _activeStatusEffects;
        public List<BoundedCharacterStat> BoundedStats => _runtimeBoundedStats;
        public List<CharacterStat> UnboundedStats => _runtimeUnboundedStats;
        public CharacterInstance LastAttackedTarget { get; set; }

        public Spline CurrentMovementSpline { get; set; }
        public float WalkingSpeed { get; set; } = 3.5f;
        #endregion


        #region Map Position Management
        public MapGridPoint UnitPositionToMapGridPoint(Vector2Int unitPosition, MapGrid mapGrid) =>
            mapGrid.GetGridPoint(unitPosition.x, unitPosition.y);

        public OperationResult MoveToPosition(Vector2Int newPosition, MapGrid mapGrid)
        {
            var gridPoint = UnitPositionToMapGridPoint(newPosition, mapGrid);
            if (!ValidationHelper.ValidateNotNull(gridPoint, nameof(gridPoint), "MoveToPosition"))
            {
                return OperationResult.Failure("New position is out of bounds");
            }

            _mapGridPosition = newPosition;
            return OperationResult.Successful();
        }
        #endregion


        #region Battle Copy for Roster Decoupling

        /// <summary>
        /// Private parameterless constructor for CreateBattleCopy() only.
        /// </summary>
        private CharacterInstance() { }

        /// <summary>
        /// Creates a battle-specific copy of this instance for use in battle rosters.
        /// Shares persistent data (stats, skills, template) but has isolated battle state (position, flags).
        /// This prevents serialization of the persistent roster from corrupting active battle state.
        /// </summary>
        public CharacterInstance CreateBattleCopy()
        {
            var copy = new CharacterInstance
            {
                _id = _id,
                _characterTemplate = _characterTemplate,
                settings = settings,

                _currentLevel = _currentLevel,
                _currentExp = _currentExp,
                _runtimeBoundedStats = _runtimeBoundedStats
                    ?.Select(stat => new BoundedCharacterStat(stat))
                    .ToList(),
                _runtimeUnboundedStats = _runtimeUnboundedStats
                    ?.Select(stat => new CharacterStat(stat))
                    .ToList(),
                _inventoryInstance = _inventoryInstance?.CreateBattleCopy(),
                _skillInstances = _skillInstances
                    ?.Select(skill =>
                    {
                        var clone = new SkillInstance(skill.SkillTemplate);
                        clone.SetEquipped(skill.Equipped);
                        clone.SetReadyToFire(skill.ReadyToFire);
                        return clone;
                    })
                    .ToList(),
                _supportRelationships = _supportRelationships,
                _experienceRanks = _experienceRanks
                    ?.Select(rank => new ExperienceRankInstance(
                        rank.ExperienceTypeId,
                        new CommonAncestors.LeveledLetteredField(rank.Rank.Value),
                        rank.ExperiencePoints
                    ))
                    .ToList(),
                _equippedClassHistory = _equippedClassHistory?.ToList(),

                _meshRenderer = _meshRenderer,
                _useBattleModel = _useBattleModel,
                _currentWeaponPrefab = _currentWeaponPrefab,
                _currentShieldPrefab = _currentShieldPrefab,
                _isMounted = _isMounted,
                _currentMountModel = _currentMountModel,
                _currentProgressionTier = _currentProgressionTier,

                // Battle-specific state (RESET for new battle)
                _mapGridPosition = new Vector2Int(-9999, -9999),
                _isDefeatedInCurrentBattle = false,
                _wasSpawnedDuringBattle = false,
                IsSelectedForBattle = IsSelectedForBattle,
                _activeStatusEffects = new List<StatusEffectInstance>(),
                LastAttackedTarget = null,
                CurrentMovementSpline = null,
                WalkingSpeed = WalkingSpeed,
                _totalKills = _totalKills,
                _totalBattles = _totalBattles,
                _isBattleCopy = true,
                _persistentSource = this,
            };

            copy._currentClass = _currentClass?.CreateBattleCopy(copy);
            copy._currentClass ??=
                _characterTemplate?.StartingClass != null
                    ? new CharacterClassDataInstance(
                        copy,
                        _characterTemplate.StartingClass,
                        copy._meshRenderer
                    )
                    : null;
            if (copy._currentClass != null)
            {
                copy._currentClass.InitializeWithRenderer(copy._meshRenderer);
                copy._currentClass.ApplyClassBonuses(copy);
            }

            copy.GetAvailableWeapons();
            if (copy._inventoryInstance != null)
            {
                copy._inventoryInstance.OnAfterDeserialize();
                if (copy._currentClass != null)
                {
                    copy.EnsureEquippedWeaponMatchesClass();
                }
                else if (copy.GetEquippedWeapon() == null)
                {
                    copy._inventoryInstance.AutoEquipNextWeapon();
                    copy.GetAvailableWeapons();
                }
            }
            return copy;
        }

        public CharacterInstance GetPersistentSource() => _isBattleCopy ? _persistentSource : this;
        #endregion
    }
}
