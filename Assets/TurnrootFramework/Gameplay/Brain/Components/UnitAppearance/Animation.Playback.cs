using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    public partial class UnitAppearanceBrain
    {
        public void BlendToWalkAnimation(Animator animator)
        {
            if (TryGetDriver(animator, out var driver))
            {
                driver.BlendToWalk();
                return;
            }

            CrossFadeToState(animator, "Walk");
        }

        public void BlendToRunAnimation(Animator animator)
        {
            if (TryGetDriver(animator, out var driver))
            {
                driver.BlendToRun();
                return;
            }

            CrossFadeToState(animator, "Run");
        }

        public void BlendToIdleAnimation(Animator animator)
        {
            if (TryGetDriver(animator, out var driver))
            {
                driver.BlendToIdle();
                return;
            }

            CrossFadeToState(animator, "Idle");
        }

        private static bool TryGetDriver(Animator animator, out UnitAnimationDriver driver)
        {
            driver = animator != null && animator.gameObject.activeInHierarchy
                ? animator.GetComponent<UnitAnimationDriver>()
                : null;
            return driver != null && driver.IsReady;
        }

        /// <summary>
        /// Animators without a unit driver (such as mounts) crossfade into a state of the same name
        /// on their own controller.
        /// </summary>
        private static void CrossFadeToState(Animator animator, string stateName)
        {
            if (animator == null || !animator.gameObject.activeInHierarchy)
            {
                return;
            }

            var stateHash = Animator.StringToHash(stateName);
            if (animator.HasState(0, stateHash))
            {
                animator.CrossFade(stateHash, ANIMATION_BLEND_DURATION, 0);
            }
        }
    }
}
