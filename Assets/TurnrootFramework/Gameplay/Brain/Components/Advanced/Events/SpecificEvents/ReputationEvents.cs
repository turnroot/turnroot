using System;
using Turnroot.Characters;

namespace Turnroot.Gameplay.Brain
{
    public partial class Brain
    {
        public event Action<CharacterData, int, int, ReputationInteractionType> OnReputationChanged;

        public void PublishReputationChanged(
            CharacterData unit,
            int previousValue,
            int newValue,
            ReputationInteractionType interactionType
        ) => OnReputationChanged?.Invoke(unit, previousValue, newValue, interactionType);
    }
}
