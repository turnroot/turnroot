using TMPro;
using Turnroot.Characters;
using Turnroot.Characters.CharacterClass;
using Turnroot.Gameplay.Maps;
using Turnroot.GameSettings;
using UnityEngine;
using UnityEngine.UI;

namespace Turnroot.UI.Components
{
    public class TerrainInfoOverlay : MonoBehaviour
    {
        public bool IsVisible;
        public TextMeshProUGUI TerrainNameText;
        public TextMeshProUGUI HealthModifierText;
        public Image OverlayBackground;
        public Sprite PositiveHealth;
        public Sprite NegativeHealth;
        public Sprite NoHealthEffect;
        public TextMeshProUGUI DefenseModifierText;
        public TextMeshProUGUI AvoidModifierText;
        private TerrainType terrainType;

        public void UpdateTerrainInfo(MapGridPoint point, CharacterInstance selectedUnit = null)
        {
            if (point == null)
            {
                return;
            }

            terrainType = point.GetCachedTerrainType();

            TerrainNameText.text = terrainType.Name;

            CharacterClassDataInstance currentClass = selectedUnit?.GetCurrentClass();
            MovementType movementType =
                currentClass?.ClassData.Identity.MovementType ?? MovementType.Infantry;

            UpdateHealthChangeInternal(movementType);
            UpdateDefenseAndAvoidModifiersInternal(movementType);
        }

        private void UpdateDefenseAndAvoidModifiersInternal(MovementType movementType)
        {
            int defenseBonus = 0;
            int avoidBonus = 0;

            switch (movementType)
            {
                case MovementType.Infantry:
                    defenseBonus = terrainType.DefenseBonusWalk;
                    avoidBonus = terrainType.AvoidBonusWalk;
                    break;
                case MovementType.Riding:
                    defenseBonus = terrainType.DefenseBonusRiding;
                    avoidBonus = terrainType.AvoidBonusRiding;
                    break;
                case MovementType.Flying:
                    defenseBonus = terrainType.DefenseBonusFlying;
                    avoidBonus = terrainType.AvoidBonusFlying;
                    break;
                case MovementType.Armored:
                    defenseBonus = terrainType.DefenseBonusArmor;
                    avoidBonus = terrainType.AvoidBonusArmor;
                    break;
            }

            DefenseModifierText.SetText("{}", defenseBonus);
            AvoidModifierText.SetText("{}", avoidBonus);
        }

        private void UpdateHealthChangeInternal(MovementType movementType)
        {
            switch (movementType)
            {
                case MovementType.Infantry:
                    if (terrainType.HealthChangePerTurnWalk != 0)
                    {
                        HealthModifierText.SetText("{}", terrainType.HealthChangePerTurnWalk);
                        OverlayBackground.sprite =
                            terrainType.HealthChangePerTurnWalk > 0
                                ? PositiveHealth
                                : NegativeHealth;
                    }
                    else
                    {
                        HealthModifierText.SetText("", 0);
                        OverlayBackground.sprite = NoHealthEffect;
                    }
                    break;
                case MovementType.Riding:
                    if (terrainType.HealthChangePerTurnRiding != 0)
                    {
                        HealthModifierText.SetText("{}", terrainType.HealthChangePerTurnRiding);
                        OverlayBackground.sprite =
                            terrainType.HealthChangePerTurnRiding > 0
                                ? PositiveHealth
                                : NegativeHealth;
                    }
                    else
                    {
                        HealthModifierText.SetText("", 0);
                        OverlayBackground.sprite = NoHealthEffect;
                    }
                    break;
                case MovementType.Flying:
                    if (terrainType.HealthChangePerTurnFlying != 0)
                    {
                        HealthModifierText.SetText("{}", terrainType.HealthChangePerTurnFlying);
                        OverlayBackground.sprite =
                            terrainType.HealthChangePerTurnFlying > 0
                                ? PositiveHealth
                                : NegativeHealth;
                    }
                    else
                    {
                        HealthModifierText.SetText("", 0);
                        OverlayBackground.sprite = NoHealthEffect;
                    }
                    break;
                case MovementType.Armored:
                    if (terrainType.HealthChangePerTurnArmored != 0)
                    {
                        HealthModifierText.SetText("{}", terrainType.HealthChangePerTurnArmored);
                        OverlayBackground.sprite =
                            terrainType.HealthChangePerTurnArmored > 0
                                ? PositiveHealth
                                : NegativeHealth;
                    }
                    else
                    {
                        HealthModifierText.SetText("", 0);
                        OverlayBackground.sprite = NoHealthEffect;
                    }
                    break;
            }
        }
    }
}
