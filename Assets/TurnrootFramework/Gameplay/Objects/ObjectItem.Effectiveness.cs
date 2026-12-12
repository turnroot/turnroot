using Turnroot.Characters;
using Turnroot.GameSettings;

namespace Turnroot.Gameplay.Objects
{
    public partial class ObjectItem
    {
        public bool EffectiveAgainstMovementType(CharacterInstance target) =>
            target != null && EffectiveAgainstMovementType(target.GetEffectiveMovementType());

        public bool EffectiveAgainstMovementType(MovementType movementType) =>
            movementType switch
            {
                MovementType.Infantry => EffectiveAgainstInfantry,
                MovementType.Flying => EffectiveAgainstFlying,
                MovementType.Armored => EffectiveAgainstArmored,
                MovementType.Riding => EffectiveAgainstRiding,
                _ => false,
            };
    }
}
