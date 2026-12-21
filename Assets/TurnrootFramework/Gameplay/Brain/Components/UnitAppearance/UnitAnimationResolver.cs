using Turnroot.Characters;
using Turnroot.GameSettings;
using Turnroot.Utilities;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Chooses a unit's animation set from its equipped weapon type and mount state. Mounted units never
    /// fall back to ground sets, since a walking leg cycle on a horse looks wrong.
    /// </summary>
    public static class UnitAnimationResolver
    {
        /// <summary>
        /// Hub units hold no weapons or mounts, so they always get the unarmed set when not in battle.
        /// </summary>
        public static UnitAnimationSet Resolve(CharacterInstance unit, bool inBattle)
        {
            var settings = GameplayGeneralSettings.Instance;
            if (settings == null)
            {
                return null;
            }

            if (!inBattle)
            {
                return settings.UnarmedAnimationSet;
            }

            bool mounted = unit.IsMounted;
            bool flying = mounted && unit.GetEffectiveMovementType() == MovementType.Flying;
            var weaponType = unit.GetEquippedWeapon()?.Template?.WeaponType;

            UnitAnimationSet unarmed = !mounted ? settings.UnarmedAnimationSet
                : flying ? settings.UnarmedFlyingSet
                : settings.UnarmedRidingSet;

            if (weaponType == null)
            {
                return unarmed;
            }

            var set = !mounted ? weaponType.UnmountedSet
                : flying ? weaponType.FlyingSet
                : weaponType.RidingSet;

            if (set != null)
            {
                return set;
            }

            $"UnitAnimationResolver: '{weaponType.Name}' has no {(!mounted ? "unmounted" : flying ? "flying" : "riding")} animation set. Using the unarmed set.".LogWarning();
            return unarmed;
        }
    }
}
