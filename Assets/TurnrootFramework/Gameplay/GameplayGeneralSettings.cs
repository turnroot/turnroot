using NaughtyAttributes;
using Turnroot.Utilities.AbstractScripts;
using UnityEngine;

namespace Turnroot.GameSettings
{
    [System.Serializable]
    public struct GoldDisplay
    {
        public string OneLetter;
        public string FullName;
    }

    public enum ProgressionLevel
    {
        Starter = 0,
        Base = 1,
        Advanced = 2,
        Master = 3,
        Expert = 4,
    }

    public enum MovementType
    {
        Infantry,
        Riding,
        Flying,
        Armored,
        None,
    }

    public enum EquipableObjectType
    {
        Accessory,
        Shield,
        Staff,
        Ring,
    }

    public enum EquipableOutfitType
    {
        Helmet,
        Hat,
        Shirt,
        Pants,
        Dress,
        Skirt,
        Robe,
        Gloves,
        Coat,
        Armor,
        Boots,
        Cloak,
    }

    public enum EnemyMovementPathDisplay
    {
        FullPath,
        DestinationOnly,
        None,
    }

    public enum ReplenishUseType
    {
        None,
        Quarter,
        Third,
        Half,
        Full,
        One,
        Two,
        Three,
        Four,
        Five,
        Six,
        Seven,
        Eight,
        Nine,
        Ten,
    }

    [CreateAssetMenu(
        fileName = "GameplayGeneralSettings",
        menuName = "Turnroot/Game Settings/Gameplay/General Settings"
    )]
    public partial class GameplayGeneralSettings
        : SingletonScriptableObject<GameplayGeneralSettings>
    {
        public enum ClassSelectionMode
        {
            PromotionBased,
            RequirementBased,
        }

        public enum RecruitmentRenownReputationMode
        {
            Neither,
            Renown,
            Reputation,
        }

        [BoxGroup("Recruitment")]
        [Tooltip("Choose whether recruitment uses Renown, Reputation, or neither.")]
        public RecruitmentRenownReputationMode UseRenownReputationForRecruitment =
            RecruitmentRenownReputationMode.Neither;

        [BoxGroup("Recruitment")]
        [Tooltip("Maximum Renown value before it clamps.")]
        [Range(0, 9999)]
        public int MaxRenown = 9999;

        [BoxGroup("Recruitment")]
        [Tooltip("Initial Renown value for a new save file.")]
        [Range(0, 9999)]
        public int StartingRenown = 0;

        [BoxGroup("Recruitment")]
        [Tooltip("Initial Reputation value for a new save file.")]
        [Range(-10f, 10f)]
        public float StartingReputation = 0f;

        [BoxGroup("Recruitment")]
        [Tooltip("Label shown for positive reputation in UI.")]
        public string PositiveReputationLabel = "Positive";

        [BoxGroup("Recruitment")]
        [Tooltip("Label shown for negative reputation in UI.")]
        public string NegativeReputationLabel = "Negative";

        public float MinimumPercentChanceToAttemptClassChange => .6f;

        [System.Serializable]
        public struct MasteryTuning
        {
            [BoxGroup("Experience/Class")]
            public bool AwardAtPhaseStart;

            [BoxGroup("Experience/Class"), ShowIf(nameof(AwardAtPhaseStart)), Min(0)]
            public int BasePointsPerPhase;

            [BoxGroup("Experience/Class"), ShowIf(nameof(AwardAtPhaseStart)), Min(0)]
            public int KillBonusPoints;

            [Tooltip(
                "Multiplier applied to battle-based mastery points (applies to points passed into IncrementBattleCount)"
            ), BoxGroup("Experience/Class")]
            public float BattlePointMultiplier;

            [Tooltip(
                "Additional multiplier applied when the battle was 'successful' (e.g. unit scored a kill)"
            ), BoxGroup("Experience/Class")]
            public float BattleSuccessMultiplier;

            public static MasteryTuning Default() =>
                new()
                {
                    AwardAtPhaseStart = true,
                    BasePointsPerPhase = 1,
                    KillBonusPoints = 1,
                    BattlePointMultiplier = 1f,
                    BattleSuccessMultiplier = 1f,
                };
        }

        [System.Serializable]
        public struct RequirementExamTuning
        {
            [
                Range(0f, 1f),
                Tooltip("Minimum floor applied to Requirement-based class exam chance (0..1)")
            ]
            public float ExamFloor;

            [Tooltip("Weight applied to level-proximity when calculating exam chance")]
            public float WeightLevel;

            [Tooltip("Weight applied to stat-proximity when calculating exam chance")]
            public float WeightStats;

            [Tooltip("Weight applied to experience-proximity when calculating exam chance")]
            public float WeightExperience;

            public static RequirementExamTuning Default() =>
                new()
                {
                    ExamFloor = 0f,
                    WeightLevel = 1f,
                    WeightStats = 1f,
                    WeightExperience = 1f,
                };
        }

        [BoxGroup("Unit Classes")]
        public MasteryTuning MasterySettings = MasteryTuning.Default();

        [BoxGroup("Unit Classes")]
        public RequirementExamTuning RequirementExamSettings = RequirementExamTuning.Default();

        public enum HitFormulaType
        {
            ClassicSkillHeavy,
            ExtraSkillHeavy,
            ModernBalanced,
            WeaponOnly,
            Custom,
        }

        public enum CritFormulaType
        {
            SkillHalf,
            SkillAndLuck,
            WeaponOnly,
            Custom,
        }

        public enum AvoidFormulaType
        {
            ClassicSpeedHeavy,
            ModernBalanced,
            SpeedOnly,
            Custom,
        }

        [BoxGroup("Audio"), HorizontalLine(color: EColor.Blue)]
        public AudioClip HubGrassFootstep;

        [BoxGroup("Audio")]
        public AudioClip HubSandFootstep;

        [BoxGroup("Audio")]
        public AudioClip HubRockFootstep;

        [BoxGroup("Audio")]
        public AudioClip HubSnowFootstep;

        [BoxGroup("Audio")]
        public AudioClip FlyingMovementSound;

        [BoxGroup("Audio")]
        public AudioClip RidingMovementSound;

        [BoxGroup("Audio")]
        [Min(0.01f)]
        public float BattleWalkFootstepInterval = 0.5f;

        [BoxGroup("Audio")]
        [Min(0.01f)]
        public float BattleRideFootstepInterval = 0.5f;

        [BoxGroup("Audio")]
        [Min(0.01f)]
        public float BattleFlyFootstepInterval = 0.5f;

        [BoxGroup("Audio")]
        public float FootstepIntervalScale = 0.5f;

        [BoxGroup("AI")]
        [Min(0f)]
        [Tooltip("Time the selected enemy movement path remains visible before movement begins.")]
        public float EnemyMovementPreviewDelay = 0.5f;

        [BoxGroup("AI")]
        public EnemyMovementPathDisplay ShowEnemyMovementPath =
            EnemyMovementPathDisplay.FullPath;

        public float GetFootstepInterval(float movementSpeed) =>
            Mathf.Max(
                FootstepIntervalScale / Mathf.Max(movementSpeed, 0.01f),
                0.01f
            );
    }
}
