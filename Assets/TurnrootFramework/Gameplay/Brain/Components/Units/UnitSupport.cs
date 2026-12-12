using Turnroot.Characters;
using Turnroot.Characters.Stats;
using Turnroot.Gameplay.Brain.Components;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    public enum ReputationInteractionType
    {
        HubInteraction,
        HubTalk,
        Gift,
        LostItem,
        RecruitmentSuccess,
        RecruitmentFailure,
        ConversationAction,
        SupportConversation,
        BattleAdjacent,
        BattleCombat,
        BattleHeal,
        BattleDefeatAdjacent,
        BattleDefeatNearby,
        BattleCompletion,
    }

    /// <summary>
    /// Manages character support relationships, including increasing support levels and handling support-related operations.
    /// </summary>
    [RequireComponent(typeof(LongTermMemory))]
    public partial class CharactersBrain : BrainComponent
    {
        #region Support System API

        public void IncreaseSupport(
            CharacterInstance character,
            CharacterData targetCharacter,
            float amount
        )
        {
            if (
                !Validate(character, targetCharacter)
                || float.IsNaN(amount)
                || float.IsInfinity(amount)
                || amount == 0f
            )
            {
                return;
            }

            var previousRelationship = character.GetSupportRelationship(targetCharacter);
            var previousPoints = previousRelationship?.SupportPoints ?? 0f;
            var result = character.IncreaseSupport(targetCharacter, amount);
            if (!result.Success)
            {
                $"CharactersBrain: Could not change support for {character.CharacterTemplate?.name}/{targetCharacter.name}.".LogWarning();
                return;
            }

            var relationship = character.GetSupportRelationship(targetCharacter);
            if (relationship == null)
            {
                $"CharactersBrain: Support change succeeded without a relationship for {character.CharacterTemplate?.name}/{targetCharacter.name}.".LogWarning();
                return;
            }

            if (previousRelationship == null)
            {
                Brain.PublishSupportRelationshipAdded(character, relationship);
            }

            var actualChange = relationship.SupportPoints - previousPoints;
            if (actualChange == 0f)
            {
                return;
            }

            Brain.PublishSupportIncreased(character, targetCharacter, actualChange);
            Brain.PublishSupportPointsChanged(relationship);
            if (character.HasSupportConversationAvailable(targetCharacter))
            {
                Brain.PublishSupportConversationAvailable(relationship);
            }

            $"Support increased between {character.CharacterTemplate?.DisplayName} and {targetCharacter.DisplayName}".LogInfo();
        }

        public void AddSupportRelationship(
            CharacterInstance character,
            Characters.Components.Support.SupportRelationship template
        )
        {
            if (!Validate(character, template) || template?.Character == null)
            {
                return;
            }

            if (character.GetSupportRelationship(template.Character) != null)
            {
                return;
            }

            var result = character.AddSupportRelationship(template);
            if (!result.Success)
            {
                $"CharactersBrain: Could not add support relationship for {character.CharacterTemplate?.name}/{template.Character.name}.".LogWarning();
                return;
            }

            var added = character.GetSupportRelationship(template.Character);
            if (added != null)
            {
                Brain.PublishSupportRelationshipAdded(character, added);
            }

            $"Added support relationship for {template.Character.DisplayName} on {character.Id}".LogInfo();
        }

        public void RemoveSupportRelationship(CharacterInstance character, CharacterData target)
        {
            if (!Validate(character, target))
            {
                return;
            }

            if (character.GetSupportRelationship(target) == null)
            {
                return;
            }

            var result = character.RemoveSupportRelationship(target);
            if (!result.Success)
            {
                $"CharactersBrain: Could not remove support relationship for {character.CharacterTemplate?.name}/{target.name}.".LogWarning();
                return;
            }

            Brain.PublishSupportRelationshipRemoved(character, target);

            $"Removed support relationship for {target.DisplayName} on {character.Id}".LogInfo();
        }

        #endregion

        #region Hub Support Handlers

        internal void HandleHubCharacterInteracted(CharacterInstance visitedCharacter)
        {
            var fullName = visitedCharacter?.CharacterTemplate?.FullName;
            if (string.IsNullOrEmpty(fullName))
            {
                return;
            }

            AwardReputationForUnitInteraction(
                visitedCharacter.CharacterTemplate,
                ReputationInteractionType.HubInteraction
            );

            if (NonCombatScenes.Hub.HubDayStateStore.HasInteractionHappenedToday(fullName))
            {
                $"Hub interaction support points already awarded for {fullName} today — skipping.".LogInfo();
                return;
            }

            NonCombatScenes.Hub.HubDayStateStore.MarkInteractionHappenedToday(Brain, fullName);
            AwardHubSupportPointsAvatarPairing(
                visitedCharacter,
                GameplayGeneralSettings.Instance?.HubInteractionSupportPoints ?? 0f
            );
        }

        internal void HandleHubCharacterTalked(CharacterInstance visitedCharacter)
        {
            AwardHubSupportPointsAvatarPairing(
                visitedCharacter,
                GameplayGeneralSettings.Instance?.HubInteractionTalkSupportPoints ?? 0f,
                ReputationInteractionType.HubTalk
            );
        }

        public void AwardHubSupportPointsAvatarPairing(
            CharacterInstance visitedCharacter,
            float basePoints,
            ReputationInteractionType? reputationEvent = null
        )
        {
            if (visitedCharacter?.CharacterTemplate == null)
            {
                return;
            }

            if (reputationEvent.HasValue)
            {
                AwardReputationForUnitInteraction(
                    visitedCharacter.CharacterTemplate,
                    reputationEvent.Value
                );
            }

            var avatar = _gamewideContextBrain?.GetOrCreateAvatarInstance();
            if (avatar?.CharacterTemplate == null)
            {
                return;
            }

            if (basePoints == 0f)
            {
                return;
            }

            AwardSupportBetween(avatar, visitedCharacter, basePoints);
        }

        public void AwardSupportBetween(
            CharacterInstance source,
            CharacterInstance target,
            float basePoints
        )
        {
            if (
                source?.CharacterTemplate == null
                || target?.CharacterTemplate == null
                || basePoints == 0f
            )
            {
                return;
            }

            var settings = GameplayGeneralSettings.Instance;
            var finalPoints = CalculateSupportPoints(source, target, basePoints, settings);
            IncreaseSupport(source, target.CharacterTemplate, finalPoints);
        }

        private static float CalculateSupportPoints(
            CharacterInstance source,
            CharacterInstance target,
            float basePoints,
            GameplayGeneralSettings settings
        )
        {
            var charmA = source.GetUnboundedStat(UnboundedStatType.Charm)?.Get() ?? 0f;
            var charmB = target.GetUnboundedStat(UnboundedStatType.Charm)?.Get() ?? 0f;
            var useCharmMultiplier =
                basePoints >= 0f || settings?.UseCharmMultiplierForNegativePoints == true;
            var charmMultiplier = useCharmMultiplier
                ? 1f + ((charmA + charmB) / 25f)
                : 1f;

            var speed = settings?.SupportGrowthSpeed ?? 1f;
            return basePoints * charmMultiplier * speed;
        }

        public bool AwardReputationForUnitInteraction(
            CharacterData unit,
            ReputationInteractionType interactionType
        )
        {
            var settings = GameplayGeneralSettings.Instance;
            if (
                unit == null
                || settings?.UseRenownReputationForRecruitment
                    != GameplayGeneralSettings.RecruitmentRenownReputationMode.Reputation
                || _ltm == null
                || !_ltm.Initialized
            )
            {
                return false;
            }

            if (
                interactionType == ReputationInteractionType.BattleAdjacent
                && !settings.BattleAdjacencyChangesReputation
            )
            {
                return false;
            }

            float amount = GetReputationChange(settings, interactionType);
            if (amount <= 0f)
            {
                return false;
            }

            var unitId = string.IsNullOrWhiteSpace(unit.name) ? unit.FullName : unit.name;
            var eventKey = LtmKeys.ReputationDailyInteraction(
                _ltm.GetGameDate(),
                unitId,
                interactionType.ToString()
            );
            if (_ltm.RecallBool(eventKey))
            {
                return false;
            }

            var savedKeys = _ltm.RecallKeysByPrefix(LtmKeys.Reputation);
            float currentReputation = savedKeys.Contains(LtmKeys.Reputation)
                ? _ltm.RecallFloat(LtmKeys.Reputation)
                : settings.StartingReputation;
            currentReputation = Mathf.Clamp(currentReputation, -10f, 10f);
            var change = unit.ReputationIsPositive ? amount : -amount;
            var newReputation = Mathf.Clamp(currentReputation + change, -10f, 10f);

            _ltm.RememberFloat(LtmKeys.Reputation, newReputation);
            _ltm.RememberBool(eventKey, true);
            if (newReputation != currentReputation)
            {
                Brain.PublishReputationChanged(
                    unit,
                    Mathf.RoundToInt(currentReputation),
                    Mathf.RoundToInt(newReputation),
                    interactionType
                );
            }

            $"Reputation changed by {newReputation - currentReputation} after {interactionType} with {unit.DisplayName}.".LogInfo();
            return true;
        }

        private static float GetReputationChange(
            GameplayGeneralSettings settings,
            ReputationInteractionType interactionType
        ) =>
            interactionType switch
            {
                ReputationInteractionType.HubInteraction =>
                    settings.HubInteractionReputationChange,
                ReputationInteractionType.HubTalk => settings.HubTalkReputationChange,
                ReputationInteractionType.Gift => settings.GiftReputationChange,
                ReputationInteractionType.LostItem => settings.LostItemReputationChange,
                ReputationInteractionType.RecruitmentSuccess =>
                    settings.RecruitmentSuccessReputationChange,
                ReputationInteractionType.RecruitmentFailure =>
                    settings.RecruitmentFailureReputationChange,
                ReputationInteractionType.ConversationAction =>
                    settings.ConversationActionReputationChange,
                ReputationInteractionType.SupportConversation =>
                    settings.SupportConversationReputationChange,
                ReputationInteractionType.BattleAdjacent =>
                    settings.BattleAdjacentReputationChange,
                ReputationInteractionType.BattleCombat => settings.BattleCombatReputationChange,
                ReputationInteractionType.BattleHeal => settings.BattleHealReputationChange,
                ReputationInteractionType.BattleDefeatAdjacent =>
                    settings.BattleDefeatAdjacentReputationChange,
                ReputationInteractionType.BattleDefeatNearby =>
                    settings.BattleDefeatNearbyReputationChange,
                ReputationInteractionType.BattleCompletion =>
                    settings.BattleCompletionReputationChange,
                _ => 0f,
            };

        #endregion
    }
}
