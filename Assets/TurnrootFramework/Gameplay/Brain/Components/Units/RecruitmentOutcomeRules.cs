using System;
using System.Collections.Generic;
using System.Linq;
using Turnroot.Characters;
using Turnroot.CommonAncestors;

namespace Turnroot.Gameplay.Brain
{
    internal readonly struct RecruitmentRequirementStatus
    {
        internal bool IsEnabled { get; }
        internal bool IsMet { get; }
        internal bool IsNearMiss { get; }

        internal RecruitmentRequirementStatus(bool isEnabled, bool isMet, bool isNearMiss)
        {
            IsEnabled = isEnabled;
            IsMet = isMet;
            IsNearMiss = isNearMiss;
        }
    }

    internal static class RecruitmentOutcomeRules
    {
        internal static bool HasValidRecruitmentInputs(bool hasAvatar, bool hasCharacter) =>
            hasAvatar && hasCharacter;

        internal static bool ShouldUseAllyBypass(
            bool willJoinIfAllyIsRecruited,
            bool hasSpecificAlly,
            bool specificAllyIsRecruited
        ) => willJoinIfAllyIsRecruited && hasSpecificAlly && specificAllyIsRecruited;

        internal static int ResolveRenownValue(
            bool hasSavedValue,
            int savedValue,
            int startingValue,
            int configuredMaximum
        )
        {
            var maximum = Math.Clamp(configuredMaximum, 0, 9999);
            return Math.Clamp(hasSavedValue ? savedValue : startingValue, 0, maximum);
        }

        internal static float ResolveReputationValue(
            bool hasSavedValue,
            float savedValue,
            float startingValue
        ) => Math.Clamp(hasSavedValue ? savedValue : startingValue, -10f, 10f);

        internal static int ClampRenownRequirement(int minimumValue) =>
            Math.Clamp(minimumValue, 0, 9999);

        internal static float ClampReputationRequirement(int minimumValue) =>
            Math.Clamp(minimumValue, -10, 10);

        internal static bool MeetsFloatMinimum(
            float currentValue,
            float requiredValue,
            out bool isNearMiss
        )
        {
            isNearMiss = currentValue < requiredValue && currentValue + 0.1f >= requiredValue;
            return currentValue >= requiredValue;
        }

        internal static bool MeetsIntegerMinimum(
            int currentValue,
            int requiredValue,
            out bool isNearMiss
        )
        {
            isNearMiss = currentValue < requiredValue && currentValue + 1 >= requiredValue;
            return currentValue >= requiredValue;
        }

        internal static bool MeetsRankMinimum(
            LeveledLetteredField requiredRank,
            string currentRank,
            out bool isNearMiss
        )
        {
            isNearMiss = false;
            if (
                requiredRank == null
                || !LeveledLetteredField.IsValid(requiredRank.Value)
                || !LeveledLetteredField.IsValid(currentRank)
            )
            {
                return false;
            }

            var comparison = requiredRank.CompareTo(currentRank);
            isNearMiss =
                comparison > 0
                && GetRankValue(requiredRank.Value) - GetRankValue(currentRank) == 1;
            return comparison <= 0;
        }

        internal static bool MeetsExperienceRequirements(
            bool requirementEnabled,
            IEnumerable<ExperienceRank> requiredRanks,
            IEnumerable<ExperienceRankInstance> currentRanks,
            out bool isNearMiss
        )
        {
            isNearMiss = false;
            if (!requirementEnabled)
            {
                return true;
            }

            var status = true;
            foreach (var requiredRank in requiredRanks ?? Enumerable.Empty<ExperienceRank>())
            {
                if (requiredRank == null || requiredRank.Rank == null)
                {
                    status = false;
                    continue;
                }

                var currentRank = currentRanks?.FirstOrDefault(rank =>
                    rank != null && rank.ExperienceTypeId == requiredRank.ExperienceTypeId
                );
                if (currentRank == null || currentRank.Rank == null)
                {
                    status = false;
                    continue;
                }

                if (
                    !MeetsRankMinimum(
                        requiredRank.Rank,
                        currentRank.Rank.Value,
                        out var rankNearMiss
                    )
                )
                {
                    status = false;
                    isNearMiss |= rankNearMiss;
                }
            }

            return status;
        }

        internal static bool MeetsSupportRequirement(
            bool requirementEnabled,
            bool relationshipExists,
            LeveledLetteredField requiredRank,
            string currentRank,
            out bool isNearMiss
        )
        {
            isNearMiss = false;
            if (!requirementEnabled)
            {
                return true;
            }

            if (!relationshipExists)
            {
                return false;
            }

            return MeetsRankMinimum(requiredRank, currentRank, out isNearMiss);
        }

        internal static bool MeetsCompensationSupportLevel(
            bool relationshipExists,
            LeveledLetteredField requiredRank,
            string currentRank
        ) =>
            relationshipExists
            && requiredRank != null
            && LeveledLetteredField.IsValid(requiredRank.Value)
            && LeveledLetteredField.IsValid(currentRank)
            && requiredRank.CompareTo(currentRank) <= 0;

        private static int GetRankValue(string rank) =>
            rank switch
            {
                LeveledLetteredField.S => 5,
                LeveledLetteredField.A => 4,
                LeveledLetteredField.B => 3,
                LeveledLetteredField.C => 2,
                LeveledLetteredField.D => 1,
                LeveledLetteredField.E => 0,
                _ => 0,
            };

        internal static bool ApplySupportCompensation(
            bool requirementMet,
            bool isNearMiss,
            bool supportCompensationEnabled,
            bool supportAtRequiredLevel,
            out bool resultingNearMiss
        )
        {
            if (!requirementMet && supportCompensationEnabled && supportAtRequiredLevel)
            {
                resultingNearMiss = false;
                return true;
            }

            resultingNearMiss = isNearMiss;
            return requirementMet;
        }

        internal static RecruitmentAttemptOutcome Evaluate(
            bool allyAlreadyRecruited,
            GameSettings.GameplayGeneralSettings.RecruitmentRenownReputationMode mode,
            RecruitmentRequirementStatus renown,
            RecruitmentRequirementStatus reputation,
            RecruitmentRequirementStatus experience,
            RecruitmentRequirementStatus support
        )
        {
            if (allyAlreadyRecruited)
            {
                return RecruitmentAttemptOutcome.Success;
            }

            var globalRequirement = mode switch
            {
                GameSettings.GameplayGeneralSettings.RecruitmentRenownReputationMode.Renown =>
                    renown,
                GameSettings.GameplayGeneralSettings.RecruitmentRenownReputationMode.Reputation =>
                    reputation,
                _ => default,
            };

            var requirementsMet =
                (!globalRequirement.IsEnabled || globalRequirement.IsMet)
                && (!experience.IsEnabled || experience.IsMet)
                && (!support.IsEnabled || support.IsMet);
            if (requirementsMet)
            {
                return RecruitmentAttemptOutcome.Success;
            }

            return globalRequirement.IsEnabled && globalRequirement.IsNearMiss
                    || experience.IsEnabled && experience.IsNearMiss
                    || support.IsEnabled && support.IsNearMiss
                ? RecruitmentAttemptOutcome.NearlySucceeded
                : RecruitmentAttemptOutcome.Failure;
        }

        internal static RecruitmentAttemptOutcome EvaluateWithSupportCompensation(
            bool allyAlreadyRecruited,
            GameSettings.GameplayGeneralSettings.RecruitmentRenownReputationMode mode,
            RecruitmentRequirementStatus renown,
            RecruitmentRequirementStatus reputation,
            RecruitmentRequirementStatus experience,
            RecruitmentRequirementStatus support,
            bool compensateMissingRenown,
            bool compensateMissingReputation,
            bool compensateMissingExperience,
            bool supportAtCompensationLevel
        )
        {
            if (mode == GameSettings.GameplayGeneralSettings.RecruitmentRenownReputationMode.Renown)
            {
                renown = ApplySupportCompensation(
                    renown,
                    compensateMissingRenown,
                    supportAtCompensationLevel
                );
            }
            else if (
                mode == GameSettings.GameplayGeneralSettings.RecruitmentRenownReputationMode.Reputation
            )
            {
                reputation = ApplySupportCompensation(
                    reputation,
                    compensateMissingReputation,
                    supportAtCompensationLevel
                );
            }

            experience = ApplySupportCompensation(
                experience,
                compensateMissingExperience,
                supportAtCompensationLevel
            );

            return Evaluate(allyAlreadyRecruited, mode, renown, reputation, experience, support);
        }

        private static RecruitmentRequirementStatus ApplySupportCompensation(
            RecruitmentRequirementStatus requirement,
            bool compensationEnabled,
            bool supportAtCompensationLevel
        )
        {
            var requirementMet = ApplySupportCompensation(
                requirement.IsMet,
                requirement.IsNearMiss,
                compensationEnabled,
                supportAtCompensationLevel,
                out var resultingNearMiss
            );
            return new RecruitmentRequirementStatus(
                requirement.IsEnabled,
                requirementMet,
                resultingNearMiss
            );
        }

        internal static RecruitmentAttemptOutcome Evaluate(
            bool allyAlreadyRecruited,
            GameSettings.GameplayGeneralSettings.RecruitmentRenownReputationMode mode,
            bool renownMet,
            bool renownNearMiss,
            bool reputationMet,
            bool reputationNearMiss,
            bool experienceMet,
            bool experienceNearMiss,
            bool supportMet,
            bool supportNearMiss
        ) =>
            Evaluate(
                allyAlreadyRecruited,
                mode,
                new RecruitmentRequirementStatus(true, renownMet, renownNearMiss),
                new RecruitmentRequirementStatus(true, reputationMet, reputationNearMiss),
                new RecruitmentRequirementStatus(true, experienceMet, experienceNearMiss),
                new RecruitmentRequirementStatus(true, supportMet, supportNearMiss)
            );
    }
}
