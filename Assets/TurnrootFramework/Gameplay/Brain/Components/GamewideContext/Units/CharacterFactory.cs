using Turnroot.Characters;
using Turnroot.Gameplay.Brain.Components;
using Turnroot.Utilities;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Handles character instance creation.
    /// Single responsibility: create characters from templates.
    /// </summary>
    public class CharacterFactory
    {
        private readonly CharacterPersistence _persistence;

        public CharacterFactory(LongTermMemory ltm)
        {
            _persistence = new CharacterPersistence(ltm.GetComponent<Brain>());
        }

        public CharacterInstance CreateOrRecall(CharacterData template)
        {
            if (template == null)
            {
                return null;
            }

            if (template.IsUnique)
            {
                var existing = _persistence.RecallCharacter(template);
                if (existing != null)
                {
                    EnsureDefaultClassAndPersist(existing);
                    return existing;
                }

                var newUnique = CharacterInstance.Create(template);
                EnsureDefaultClassAndPersist(newUnique);
                return newUnique;
            }

            var created = CharacterInstance.Create(template);
            EnsureDefaultClassAndPersist(created);
            return created;
        }

        /// <summary>
        /// Creates a non-unique, throwaway instance (e.g. a generic enemy) without saving it to long-term memory.
        /// </summary>
        public CharacterInstance CreateTransient(CharacterData template)
        {
            if (template == null || template.IsUnique)
            {
                return null;
            }

            var instance = CharacterInstance.Create(template);
            if (instance != null && instance.CurrentClass?.ClassData == null)
            {
                var classToApply =
                    template.GetPreferredStartingClass()
                    ?? GameSettings.GameplayGeneralSettings.Instance.GetDefaultStartingClass();
                if (classToApply != null)
                {
                    instance.ChangeClass(
                        classToApply,
                        applyClassChangeBonuses: false,
                        bypassSelectionRules: true
                    );
                }
            }
            return instance;
        }

        private void EnsureDefaultClassAndPersist(CharacterInstance instance)
        {
            if (instance == null)
            {
                return;
            }

            if (instance.CurrentClass != null && instance.CurrentClass.ClassData != null)
            {
                // Class was already assigned (e.g. by InitializeClass during Create).
                // Persist the character so new instances aren't lost across sessions.
                _persistence.SaveCharacter(instance, updateIndex: false);
                return;
            }

            var classToApply =
                instance.CharacterTemplate.GetPreferredStartingClass()
                ?? GameSettings.GameplayGeneralSettings.Instance.GetDefaultStartingClass();

            if (classToApply != null)
            {
                var res = instance.ChangeClass(classToApply, applyClassChangeBonuses: false);
                if (res.Success)
                {
                    _persistence.SaveCharacter(instance, updateIndex: false);
                    // notify brain listeners that the character now has class data
                    try
                    {
                        _persistence.brain?.PublishCharacterClassChanged(instance);
                    }
                    catch { }
                }
                else
                {
                    $"CharacterFactory: Failed to assign default class for {instance.Id}: {res.ErrorMessage}".LogWarning(
                        "CharacterFactory"
                    );
                }
            }
        }
    }
}
