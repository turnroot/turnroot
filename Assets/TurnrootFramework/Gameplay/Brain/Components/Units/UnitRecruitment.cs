using System.Linq;
using Turnroot.Characters;
using Turnroot.Gameplay.Brain.Components;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using Turnroot.Utilities.AbstractScripts.UI;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    public enum RecruitmentAttemptOutcome
    {
        Failure,
        NearlySucceeded,
        Success,
    }

    [RequireComponent(typeof(LongTermMemory))]
    public partial class CharactersBrain : BrainComponent
    {
        private struct NullSafeAvatar
        {
            public CharacterInstance Avatar { get; }
            public bool IsValid => Avatar != null;

            public NullSafeAvatar(CharacterInstance avatar)
            {
                Avatar = avatar;
            }
        }

        private NullSafeAvatar avatar;

        private bool AvatarMeetsRecruitRenownRequirement(
            CharacterData characterData,
            out bool isNearMiss
        )
        {
            isNearMiss = false;
            if (!characterData.UseRenownToRecruit)
            {
                return true;
            }

            var settings = GameplayGeneralSettings.Instance;
            var hasSavedRenown =
                _ltm != null && _ltm.RecallKeysByPrefix(LtmKeys.Renown).Contains(LtmKeys.Renown);
            var currentRenown = RecruitmentOutcomeRules.ResolveRenownValue(
                hasSavedRenown,
                hasSavedRenown && _ltm != null ? _ltm.RecallInt(LtmKeys.Renown) : 0,
                settings != null ? settings.StartingRenown : 0,
                settings != null ? settings.MaxRenown : 9999
            );
            var minRenown = RecruitmentOutcomeRules.ClampRenownRequirement(
                characterData.MinRenownToRecruit
            );
            return RecruitmentOutcomeRules.MeetsIntegerMinimum(
                currentRenown,
                minRenown,
                out isNearMiss
            );
        }

        private bool AvatarMeetsRecruitReputationRequirement(
            CharacterData characterData,
            out bool isNearMiss
        )
        {
            isNearMiss = false;
            if (!characterData.UseReputationToRecruit)
            {
                return true;
            }

            var settings = GameplayGeneralSettings.Instance;
            var hasSavedReputation =
                _ltm != null
                && _ltm.RecallKeysByPrefix(LtmKeys.Reputation).Contains(LtmKeys.Reputation);
            var currentReputation = RecruitmentOutcomeRules.ResolveReputationValue(
                hasSavedReputation,
                hasSavedReputation && _ltm != null
                    ? _ltm.RecallFloat(LtmKeys.Reputation)
                    : 0f,
                settings != null ? settings.StartingReputation : 0f
            );
            var minReputation = RecruitmentOutcomeRules.ClampReputationRequirement(
                characterData.MinReputationToRecruit
            );
            return RecruitmentOutcomeRules.MeetsFloatMinimum(
                currentReputation,
                minReputation,
                out isNearMiss
            );
        }

        private bool AvatarHasMinExperienceLevels(CharacterData characterData, out bool isNearMiss)
            => RecruitmentOutcomeRules.MeetsExperienceRequirements(
                characterData.AvatarMustHaveMinimumExperienceLevelsToRecruit,
                characterData.AvatarMinimumExperienceRanksToRecruit,
                avatar.Avatar.ExperienceRanks,
                out isNearMiss
            );

        private bool AvatarMeetsRecruitSupportRequirement(
            CharacterData characterData,
            out bool isNearMiss
        )
        {
            var requirementEnabled = characterData.RecruitRequiresMinSupportLevel;
            var supportRel = requirementEnabled
                ? avatar.Avatar.GetSupportRelationship(characterData)
                : null;
            return RecruitmentOutcomeRules.MeetsSupportRequirement(
                requirementEnabled,
                supportRel != null,
                characterData.RecruitSupportRelationshipMinRank,
                supportRel?.CurrentLevel,
                out isNearMiss
            );
        }

        private bool AvatarMeetsRecruitCompensationSupportLevel(CharacterData characterData)
        {
            var supportRel = avatar.Avatar.GetSupportRelationship(characterData);
            return RecruitmentOutcomeRules.MeetsCompensationSupportLevel(
                supportRel != null,
                characterData.RecruitCompensationSupportLevel,
                supportRel?.CurrentLevel
            );
        }

        private bool RequiredAllyIsRecruited(CharacterData characterData)
        {
            if (!characterData.WillJoinIfAllyIsAlreadyRecruited)
            {
                return false;
            }

            var requiredAlly = characterData.SpecificAllyRequiredForRecruitment;
            if (requiredAlly == null)
            {
                return false;
            }

            var roster = _brain.gamewideContextBrain.CreateOrRecallGamewidePersistentPlayerRoster();
            if (roster == null)
            {
                return false;
            }

            var rosterInstance = _gamewideContextBrain?.GetOrCreatePlayerTeamRoster(roster);
            var specificAllyIsRecruited = rosterInstance?.Instances?.Any(instance =>
                instance?.CharacterTemplate != null
                && instance.CharacterTemplate.Matches(requiredAlly)
            ) == true;
            return RecruitmentOutcomeRules.ShouldUseAllyBypass(
                characterData.WillJoinIfAllyIsAlreadyRecruited,
                true,
                specificAllyIsRecruited
            );
        }

        private int GetCurrentPlayerRosterAverageLevel()
        {
            var rosterInstance = _gamewideContextBrain?.GetPersistentPlayerTeamRosterInstance();
            var levels = rosterInstance
                ?.Instances?.Where(i => i != null)
                .Select(i => i.CurrentLevel)
                .ToArray();
            return levels == null || levels.Length == 0
                ? 1
                : Mathf.Max(1, Mathf.FloorToInt((float)levels.Average()));
        }

        public RecruitmentAttemptOutcome GetRecruitmentAttemptOutcome(CharacterInstance character)
        {
            avatar = new NullSafeAvatar(_gamewideContextBrain?.GetOrCreateAvatarInstance());
            if (
                !RecruitmentOutcomeRules.HasValidRecruitmentInputs(
                    avatar.IsValid,
                    character?.CharacterTemplate != null
                )
            )
            {
                return RecruitmentAttemptOutcome.Failure;
            }

            var characterData = character.CharacterTemplate;
            var recruitmentMode =
                GameplayGeneralSettings.Instance?.UseRenownReputationForRecruitment
                ?? GameplayGeneralSettings.RecruitmentRenownReputationMode.Neither;

            if (RequiredAllyIsRecruited(characterData))
            {
                return RecruitmentOutcomeRules.Evaluate(
                    true,
                    recruitmentMode,
                    false,
                    false,
                    false,
                    false,
                    false,
                    false,
                    false,
                    false
                );
            }

            var experienceNearMiss = false;
            var supportNearMiss = false;
            var renownNearMiss = false;
            var reputationNearMiss = false;
            var renownMet = true;
            var reputationMet = true;
            switch (recruitmentMode)
            {
                case GameplayGeneralSettings.RecruitmentRenownReputationMode.Renown:
                    renownMet = AvatarMeetsRecruitRenownRequirement(
                        characterData,
                        out renownNearMiss
                    );
                    break;

                case GameplayGeneralSettings.RecruitmentRenownReputationMode.Reputation:
                    reputationMet = AvatarMeetsRecruitReputationRequirement(
                        characterData,
                        out reputationNearMiss
                    );
                    break;
            }

            var experienceMet = AvatarHasMinExperienceLevels(characterData, out experienceNearMiss);
            var supportMet = AvatarMeetsRecruitSupportRequirement(
                characterData,
                out supportNearMiss
            );

            var renownCompensationEnabled =
                recruitmentMode == GameplayGeneralSettings.RecruitmentRenownReputationMode.Renown
                && !renownMet
                && characterData.SupportCanCompensateForMissingRenown;
            var reputationCompensationEnabled =
                recruitmentMode
                    == GameplayGeneralSettings.RecruitmentRenownReputationMode.Reputation
                && !reputationMet
                && characterData.SupportCanCompensateForMissingReputation;
            var experienceCompensationEnabled =
                !experienceMet && characterData.SupportCanCompensateForMissingExperienceLevels;
            var supportAtCompensationLevel =
                (
                    renownCompensationEnabled
                    || reputationCompensationEnabled
                    || experienceCompensationEnabled
                ) && AvatarMeetsRecruitCompensationSupportLevel(characterData);

            return RecruitmentOutcomeRules.EvaluateWithSupportCompensation(
                false,
                recruitmentMode,
                new RecruitmentRequirementStatus(
                    characterData.UseRenownToRecruit,
                    renownMet,
                    renownNearMiss
                ),
                new RecruitmentRequirementStatus(
                    characterData.UseReputationToRecruit,
                    reputationMet,
                    reputationNearMiss
                ),
                new RecruitmentRequirementStatus(
                    characterData.AvatarMustHaveMinimumExperienceLevelsToRecruit,
                    experienceMet,
                    experienceNearMiss
                ),
                new RecruitmentRequirementStatus(
                    characterData.RecruitRequiresMinSupportLevel,
                    supportMet,
                    supportNearMiss
                ),
                characterData.SupportCanCompensateForMissingRenown,
                characterData.SupportCanCompensateForMissingReputation,
                characterData.SupportCanCompensateForMissingExperienceLevels,
                supportAtCompensationLevel
            );
        }

        public bool CanRecruit(CharacterInstance character) =>
            GetRecruitmentAttemptOutcome(character) == RecruitmentAttemptOutcome.Success;

        public OperationResult Recruit(CharacterInstance character)
        {
            if (!CanRecruit(character))
            {
                return OperationResult.Failure(
                    $"Cannot recruit {character.CharacterTemplate.DisplayName}: requirements not met."
                );
            }

            var roster = _brain.gamewideContextBrain.CreateOrRecallGamewidePersistentPlayerRoster();
            if (roster == null)
            {
                return OperationResult.Failure("Could not access player roster.");
            }

            var rosterInstance = _gamewideContextBrain?.GetPersistentPlayerTeamRosterInstance();
            if (rosterInstance == null)
            {
                return OperationResult.Failure("Could not access player roster instance.");
            }

            var targetLevel = Mathf.Max(
                character.CurrentLevel,
                GetCurrentPlayerRosterAverageLevel()
            );
            while (character.CurrentLevel < targetLevel)
            {
                var beforeLevel = character.CurrentLevel;
                LevelUpCharacter(character);
                if (character.CurrentLevel <= beforeLevel)
                {
                    return OperationResult.Failure("Could not normalize recruited unit level.");
                }
            }

            roster.AddCharacter(character.CharacterTemplate);
            rosterInstance.AddRuntimePlacement(character.CharacterTemplate);
            rosterInstance.AddInstance(character); // fires OnRosterModified → SavePlayerRoster → LTM
            _brain.gamewideContextBrain.PersistCharacter(character, updateIndex: true);

            return OperationResult.Successful();
        }

        /// <summary>
        /// Triggers the post-recruit UI/audio sequence for a newly recruited character, then
        /// fires <see cref="Brain.OnHubCharacterRecruitCompleted"/> when the sequence is done.
        /// </summary>
        public void PlayRecruitCompleteSequence(CharacterInstance character)
        {
            var celebration = FindFirstObjectByType<RecruitmentCelebration>();
            if (celebration != null)
            {
                celebration.Activate(character);
            }
            else
            {
                _brain.PublishHubCharacterRecruitCompleted(character); // progress immediately if no celebration component
            }
        }
    }
}
