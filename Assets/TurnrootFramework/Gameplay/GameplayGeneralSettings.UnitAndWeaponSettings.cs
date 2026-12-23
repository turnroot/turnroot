using NaughtyAttributes;
using Turnroot.Characters;
using Turnroot.Characters.CharacterClass;
using Turnroot.Gameplay.Brain;
using Turnroot.Gameplay.Objects.Components;
using UnityEngine;

namespace Turnroot.GameSettings
{
    public partial class GameplayGeneralSettings
    {
        [
            BoxGroup("Unit Classes"),
            InfoBox(
                "Class selection mode affects how characters may change classes:\n- PromotionBased: classes can only be obtained via configured PromotionPaths (use for restrictive progression).\n- RequirementBased: characters may change to any class they meet the requirements for; if they narrowly miss requirements an adjustable 'class exam' chance may allow success."
            ),
            HorizontalLine(color: EColor.Blue)
        ]
        public ClassSelectionMode ClassSelection = ClassSelectionMode.PromotionBased;

        public ClassSelectionMode GetClassSelectionMode() => ClassSelection;

        [BoxGroup("Unit Classes"), InfoBox("Units without a class assigned will use this class")]
        public CharacterClassData DefaultStartingClass;

        public CharacterClassData GetDefaultStartingClass() => DefaultStartingClass;

        [
            BoxGroup("Unit Classes"),
            InfoBox(
                "Don't change this unless you're making your own shader graph system to handle unit appearance!",
                EInfoBoxType.Warning
            )
        ]
        public Material UnitOutfitMaterialTemplate;

        [
            BoxGroup("Unit Body"),
            InfoBox(
                "Height in centimetres of the reference rig. Each character's model is scaled by its HeightCm divided by this value."
            )
        ]
        public float ReferenceHeightCm = 170f;

        [
            BoxGroup("Unit Animation"),
            InfoBox(
                "The humanoid base controller shared by every humanoid unit. Its Idle, Walk, and Run states need placeholder clips named exactly Idle, Walk, and Run."
            )
        ]
        public RuntimeAnimatorController UnitHumanoidController;

        [BoxGroup("Unit Animation"), InfoBox("Used when no weapon is equipped.")]
        public UnitAnimationSet UnarmedAnimationSet;

        [BoxGroup("Unit Animation"), InfoBox("Used by an unarmed unit on a riding mount.")]
        public UnitAnimationSet UnarmedRidingSet;

        [BoxGroup("Unit Animation"), InfoBox("Used by an unarmed unit on a flying mount.")]
        public UnitAnimationSet UnarmedFlyingSet;

        [
            BoxGroup("Unit Animation"),
            InfoBox(
                "The arm a shield is worn on when no weapon is equipped. With a weapon, the weapon type's Shield Arm is used."
            )
        ]
        public BodySide ShieldOnlyArm = BodySide.Left;

        [BoxGroup("Animations")]
        public bool ProceduralHairSimulation;

        [BoxGroup("Weapons"), InfoBox("Put all of the weapon types your game uses here")]
        public WeaponType[] WeaponTypes;

        [BoxGroup("Magic"), InfoBox("Put all of the magic types your game uses here")]
        public WeaponType[] MagicTypes;

        [BoxGroup("Magic")]
        public bool MagicHasDurability;

        [
            BoxGroup("Combat Mechanics"),
            InfoBox("Weapon triangle relationship: Top > Left, Left > Right, Right > Top")
        ]
        public bool WeaponTriangleIsActive;

        [
            BoxGroup("Combat Mechanics"),
            InfoBox("Weapon types that live in the Top triangle position")
        ]
        public WeaponType[] TopTriangleWeaponTypes;

        [
            BoxGroup("Combat Mechanics"),
            InfoBox("Weapon types that live in the Left triangle position")
        ]
        public WeaponType[] LeftTriangleWeaponTypes;

        [
            BoxGroup("Combat Mechanics"),
            InfoBox("Weapon types that live in the Right triangle position")
        ]
        public WeaponType[] RightTriangleWeaponTypes;

        [BoxGroup("Combat Mechanics"), InfoBox("Weapon types that are not on the triangle")]
        public WeaponType[] NotOnTriangleWeaponTypes;

        public WeaponType GetWeaponTypeById(string id)
        {
            if (string.IsNullOrEmpty(id) || WeaponTypes == null)
            {
                return null;
            }

            foreach (var weapon in WeaponTypes)
            {
                if (
                    weapon != null
                    && string.Equals(weapon.Id, id, System.StringComparison.OrdinalIgnoreCase)
                )
                {
                    return weapon;
                }
            }
            return null;
        }

        public TrianglePositionEnum GetWeaponTrianglePosition(string weaponId)
        {
            var weapon = GetWeaponTypeById(weaponId);
            return weapon == null ? TrianglePositionEnum.NotOnTriangle
                : TopTriangleWeaponTypes != null
                && System.Array.Exists(TopTriangleWeaponTypes, w => w == weapon)
                    ? TrianglePositionEnum.Top
                : LeftTriangleWeaponTypes != null
                && System.Array.Exists(LeftTriangleWeaponTypes, w => w == weapon)
                    ? TrianglePositionEnum.Left
                : RightTriangleWeaponTypes != null
                && System.Array.Exists(RightTriangleWeaponTypes, w => w == weapon)
                    ? TrianglePositionEnum.Right
                : NotOnTriangleWeaponTypes != null
                && System.Array.Exists(NotOnTriangleWeaponTypes, w => w == weapon)
                    ? TrianglePositionEnum.NotOnTriangle
                : weapon.TrianglePosition != null ? weapon.TrianglePosition.Position
                : TrianglePositionEnum.NotOnTriangle;
        }

        [BoxGroup("Characters"), InfoBox("Put all of the species types your game uses here")]
        public SpeciesType[] SpeciesTypes;

        [
            BoxGroup("Level Up"),
            InfoBox(
                "If true, growth rates above 100% automatically gain +1 and have a chance to gain an additional +1"
            )
        ]
        public bool LevelUpExtraGrowthChance = false;

        [BoxGroup("Weapons"), InfoBox("If true, weapons can be forged into higher-tier weapons")]
        public bool WeaponsCanBeForged;

        [BoxGroup("Weapons"), InfoBox("If true, weapons can be repaired to renew uses")]
        public bool WeaponsCanBeRepaired;

        [BoxGroup("Weapons"), InfoBox("If true, weapons have a set number of uses")]
        public bool WeaponsHaveDurability;

        [
            BoxGroup("Combat Mechanics"),
            InfoBox("If true, units can attack even when unarmed. Maximum range will be 1.")
        ]
        public bool UnitCanAttackWithoutWeapons;

        [BoxGroup("General Gameplay")]
        [Tooltip("Experience points required to advance one weapon/skill rank (E→D, D→C, etc.).")]
        public int ExperienceRankUpThreshold = 100;

        [BoxGroup("Experience/Level")]
        [Min(0)]
        public int BaseCombatLevelExperience = 10;

        [BoxGroup("Experience/Level")]
        public bool UseCombatLevelDifference;

        [BoxGroup("Experience/Level"), ShowIf(nameof(UseCombatLevelDifference)), Min(0)]
        [Tooltip("Level EXP added for every level the opponent is above the participant.")]
        public int LevelExperiencePerHigherOpponentLevel = 2;

        [BoxGroup("Experience/Level"), ShowIf(nameof(UseCombatLevelDifference)), Min(0)]
        [Tooltip("Level EXP removed for every level the opponent is below the participant.")]
        public int LevelExperiencePenaltyPerLowerOpponentLevel = 1;

        [BoxGroup("Experience/Level"), ShowIf(nameof(UseCombatLevelDifference)), Min(0)]
        public int MinimumCombatLevelExperience = 1;

        [BoxGroup("Experience/Level")]
        public bool UseCombatKillExperienceBonus = true;

        [BoxGroup("Experience/Level"), ShowIf(nameof(UseCombatKillExperienceBonus)), Min(0)]
        public int CombatKillExperienceBonus = 20;

        [BoxGroup("Experience/Level")]
        public bool UseCombatBossExperienceBonus;

        [BoxGroup("Experience/Level"), ShowIf(nameof(UseCombatBossExperienceBonus)), Min(0)]
        public int CombatBossExperienceBonus = 20;

        [BoxGroup("Experience/Level")]
        public bool UseCombatEffectivenessExperienceBonus;

        [
            BoxGroup("Experience/Level"),
            ShowIf(nameof(UseCombatEffectivenessExperienceBonus)),
            Min(0)
        ]
        [Tooltip("Bonus when fighting an opponent the weapon is explicitly effective against.")]
        public int CombatEffectivenessExperienceBonus = 5;

        [BoxGroup("Experience/Level"), ShowIf(nameof(UseCombatEffectivenessExperienceBonus))]
        public bool CombatEffectivenessExperienceBonusRequiresKill = true;

        [BoxGroup("Experience/Level")]
        public bool UseCombatTriangleAdvantageExperienceBonus;

        [
            BoxGroup("Experience/Level"),
            ShowIf(nameof(UseCombatTriangleAdvantageExperienceBonus)),
            Min(0)
        ]
        public int CombatTriangleAdvantageExperienceBonus = 5;

        [BoxGroup("Experience/Level"), ShowIf(nameof(UseCombatTriangleAdvantageExperienceBonus))]
        public bool CombatTriangleAdvantageExperienceBonusRequiresKill = false;

        [BoxGroup("Experience/Weapon")]
        [Min(0)]
        public int BaseCombatWeaponExperience = 1;

        [BoxGroup("Experience/Weapon")]
        public bool UseCombatKillWeaponExperienceBonus = true;

        [BoxGroup("Experience/Weapon"), ShowIf(nameof(UseCombatKillWeaponExperienceBonus)), Min(0)]
        public int CombatKillWeaponExperienceBonus = 1;

        [BoxGroup("Experience/Extra Types"), ShowIf(nameof(IsRidingExperienceEnabled)), Min(0)]
        public int RidingExperiencePerCombat = 1;

        [BoxGroup("Experience/Extra Types"), ShowIf(nameof(IsRidingExperienceEnabled)), Min(0)]
        public int RidingExperiencePerKill = 1;

        [BoxGroup("Experience/Extra Types"), ShowIf(nameof(IsFlyingExperienceEnabled)), Min(0)]
        public int FlyingExperiencePerCombat = 1;

        [BoxGroup("Experience/Extra Types"), ShowIf(nameof(IsFlyingExperienceEnabled)), Min(0)]
        public int FlyingExperiencePerKill = 1;

        [BoxGroup("Experience/Extra Types"), ShowIf(nameof(IsArmorExperienceEnabled)), Min(0)]
        public int ArmorExperiencePerCombat = 1;

        [BoxGroup("Experience/Extra Types"), ShowIf(nameof(IsArmorExperienceEnabled)), Min(0)]
        public int ArmorExperiencePerKill = 1;

        private bool IsRidingExperienceEnabled() => RidingExperienceType?.Enabled == true;

        private bool IsFlyingExperienceEnabled() => FlyingExperienceType?.Enabled == true;

        private bool IsArmorExperienceEnabled() => ArmorExperienceType?.Enabled == true;

        [BoxGroup("Hub")]
        public bool HubHasTeamLocations;

        [BoxGroup("Hub")]
        [Tooltip("Maximum number of units allowed at a single hub location.")]
        public int MaxUnitsPerHubLocation = 6;

        [BoxGroup("General Gameplay")]
        public int StartingGold = 2500;
    }
}
