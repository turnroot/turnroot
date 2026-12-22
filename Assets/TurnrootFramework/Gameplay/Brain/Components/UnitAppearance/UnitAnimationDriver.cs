using Turnroot.GameSettings;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Drives one humanoid unit through the shared humanoid base controller. Each unit gets its own
    /// override controller, so the resolved set's clips fill the Idle, Walk, and Run slots. The Moving
    /// and Running parameters choose the state.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class UnitAnimationDriver : MonoBehaviour
    {
        public const float DefaultBlendDuration = 0.2f;

        // The base controller's placeholder clips carry these names. Overrides are keyed by them.
        private const string IdleSlot = "Idle";
        private const string WalkSlot = "Walk";
        private const string RunSlot = "Run";

        private const string MovingParameter = "Moving";
        private const string RunningParameter = "Running";

        private Animator _animator;
        private AnimatorOverrideController _overrides;
        private AnimationClip[] _baseClips;

        public bool IsReady => _overrides != null;

        /// <summary>Assigns this unit's override controller. Returns false when no base controller or Humanoid avatar is available.</summary>
        public AnimatorOverrideController Initialize(Animator animator)
        {
            var baseController = GameplayGeneralSettings.Instance?.UnitHumanoidController;
            if (baseController == null)
            {
                "UnitAnimationDriver: no UnitHumanoidController is assigned in GameplayGeneralSettings.".LogWarning();
                return null;
            }

            TryGetComponent(out animator);
            if (animator == null)
            {
                "UnitAnimationDriver: no Animator component found on this unit or its children.".LogError();
                return null;
            }

            if (animator.avatar == null || !animator.avatar.isHuman)
            {
                return null;
            }

            _animator = animator;
            _baseClips = baseController.animationClips;
            _overrides = new AnimatorOverrideController(baseController);
            animator.runtimeAnimatorController = _overrides;
            return _overrides;
        }

        /// <summary>
        /// Fills the Idle, Walk, and Run slots from the set. A missing run clip falls back to walk.
        /// A slot the set leaves empty reverts to the base placeholder, so nothing from a previous set lingers.
        /// </summary>
        public void ApplySet(UnitAnimationSet set)
        {
            if (!IsReady || set == null)
            {
                return;
            }

            if (set.Walk == null)
            {
                $"UnitAnimationDriver: set '{set.name}' has no Walk clip.".LogWarning();
            }

            Override(IdleSlot, PickIdle(set));
            Override(WalkSlot, set.Walk);
            Override(RunSlot, set.Run != null ? set.Run : set.Walk);
        }

        public void BlendToWalk() => SetStateFlags(moving: true, running: false);

        public void BlendToRun() => SetStateFlags(moving: true, running: true);

        public void BlendToIdle() => SetStateFlags(moving: false, running: false);

        private void SetStateFlags(bool moving, bool running)
        {
            if (!IsReady)
            {
                return;
            }

            _animator.SetBool(MovingParameter, moving);
            _animator.SetBool(RunningParameter, running);
        }

        private void Override(string slot, AnimationClip clip)
        {
            if (_baseClips == null)
            {
                return;
            }

            foreach (var original in _baseClips)
            {
                if (original != null && original.name == slot)
                {
                    // A null clip removes the override, so the slot falls back to the base placeholder
                    // and a clip from a previous set can't linger.
                    _overrides[original] = clip;
                    return;
                }
            }
        }

        private static AnimationClip PickIdle(UnitAnimationSet set)
        {
            var clips = set.Idle;
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            var clip = clips[Random.Range(0, clips.Length)];
            return clip != null ? clip : clips[0];
        }
    }
}
