using System.Collections.Generic;
using Turnroot.Characters.Components.Support;
using Turnroot.Characters.Subclasses;
using Turnroot.Conversations;
using Turnroot.Utilities;

namespace Turnroot.Characters
{
    /// <summary>
    /// Handles support relationships between characters.
    /// </summary>
    public partial class CharacterInstance
    {
        #region Support Relationships
        public SupportRelationshipInstance GetSupportRelationship(CharacterData character)
        {
            if (character == null || _supportRelationships == null)
            {
                return null;
            }

            return _supportRelationships.Find(s =>
                s?.Character != null && s.Character.Matches(character)
            );
        }

        public bool HasSupportConversationAvailable(CharacterData character) =>
            TryGetAvailableSupportConversation(character, out _, out _);

        public bool TryGetAvailableSupportConversation(
            CharacterData character,
            out Conversation conversation,
            out string supportLevel
        )
        {
            conversation = null;
            supportLevel = null;

            if (character == null || _characterTemplate == null)
            {
                return false;
            }

            var relationship = GetSupportRelationship(character);
            if (
                relationship == null
                || relationship.SupportPoints < 100f
                || !CommonAncestors.LeveledLetteredField.IsValid(relationship.CurrentLevel)
                || !CommonAncestors.LeveledLetteredField.IsValid(relationship.MaxLevel)
            )
            {
                return false;
            }

            var nextLevel = new SupportLevels { Value = relationship.CurrentLevel };
            nextLevel.Increase();
            if (
                nextLevel.Value == relationship.CurrentLevel
                || new SupportLevels { Value = relationship.MaxLevel }.CompareTo(nextLevel.Value)
                    < 0
            )
            {
                return false;
            }

            var table = SupportRelationshipTable.Instance;
            if (
                table == null
                || !table.TryGetSupportConversation(
                    _characterTemplate,
                    character,
                    nextLevel.Value,
                    out conversation
                )
            )
            {
                conversation = null;
                return false;
            }

            supportLevel = nextLevel.Value;
            return true;
        }

        public OperationResult AddSupportRelationship(SupportRelationship template)
        {
            bool ok = ValidationHelper.ValidateNotNull(
                "CharacterInstance.AddSupportRelationship",
                out var missing,
                (template, nameof(template)),
                (template?.Character, "template.Character")
            );

            if (!ok)
            {
                return OperationResult.Failure(
                    $"AddSupportRelationship failed: missing {string.Join(", ", missing)}"
                );
            }

            // Validate that the support relationship is not with the same character
            if (template.Character.Matches(_characterTemplate))
            {
                return OperationResult.Failure(
                    $"Cannot add support relationship with the same character ({template.Character.name})"
                );
            }

            // Check if relationship already exists
            if (GetSupportRelationship(template.Character) == null)
            {
                _supportRelationships ??= new List<SupportRelationshipInstance>();
                _supportRelationships.Add(new SupportRelationshipInstance(template));
                NeedsPersist = true;
            }

            return OperationResult.Successful();
        }

        internal OperationResult IncreaseSupport(CharacterData character, float amount)
        {
            bool ok = ValidationHelper.ValidateNotNull(
                "CharacterInstance.IncreaseSupport",
                out var missing,
                (character, nameof(character))
            );

            if (!ok)
            {
                return OperationResult.Failure(
                    $"IncreaseSupport failed: missing {string.Join(", ", missing)}"
                );
            }

            if (float.IsNaN(amount) || float.IsInfinity(amount))
            {
                return OperationResult.Failure("Support amount must be a finite number.");
            }

            if (amount == 0f)
            {
                return OperationResult.Successful();
            }

            _supportRelationships ??= new List<SupportRelationshipInstance>();
            var relationship = GetSupportRelationship(character);
            if (relationship != null)
            {
                var previousPoints = relationship.SupportPoints;
                relationship.Increase(amount);
                if (relationship.SupportPoints != previousPoints)
                {
                    NeedsPersist = true;
                }

                return OperationResult.Successful();
            }

            if (amount < 0f)
            {
                return OperationResult.Failure(
                    $"Cannot decrease support with {character.name} before a relationship exists."
                );
            }

            if (_characterTemplate == null || character.Matches(_characterTemplate))
            {
                return OperationResult.Failure(
                    "Cannot create a support relationship with a missing or identical character."
                );
            }

            var supportTable = SupportRelationshipTable.Instance;
            var pairing = default(SupportRelationshipTable.SupportPairing);
            if (
                supportTable != null
                && !supportTable.TryGetPairing(_characterTemplate, character, out pairing)
            )
            {
                return OperationResult.Failure(
                    $"No support pairing is configured between {_characterTemplate.DisplayName} and {character.DisplayName}."
                );
            }

            $"Support relationship with {character.name} does not exist. Creating new relationship.".LogInfo();
            if (supportTable != null)
            {
                relationship = new SupportRelationshipInstance(pairing, character);
                _supportRelationships.Add(relationship);
            }
            else
            {
                var result = AddSupportRelationship(new SupportRelationship { Character = character });
                if (!result.Success)
                {
                    return result;
                }

                relationship = GetSupportRelationship(character);
            }

            if (relationship == null)
            {
                return OperationResult.Failure(
                    $"Failed to create a support relationship with {character.name}."
                );
            }

            relationship.Increase(amount);
            NeedsPersist = true;
            return OperationResult.Successful();
        }

        public OperationResult RemoveSupportRelationship(CharacterData character)
        {
            bool ok = ValidationHelper.ValidateNotNull(
                "CharacterInstance.RemoveSupportRelationship",
                out var missing,
                (character, nameof(character))
            );

            if (!ok)
            {
                return OperationResult.Failure(
                    $"RemoveSupportRelationship failed: missing {string.Join(", ", missing)}"
                );
            }

            if (_supportRelationships == null)
            {
                return OperationResult.Successful();
            }

            var removed = _supportRelationships.RemoveAll(s =>
                s?.Character != null && s.Character.Matches(character)
            );
            if (removed > 0)
            {
                NeedsPersist = true;
            }

            return OperationResult.Successful();
        }

        #endregion
    }
}
