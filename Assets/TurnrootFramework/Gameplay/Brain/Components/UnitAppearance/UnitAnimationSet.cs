using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// The idle, walk, and run clips for one weapon type and mount state. Idle and Walk are required.
    /// Run is only needed by the avatar, and other units fall back to Walk.
    /// </summary>
    [CreateAssetMenu(fileName = "UnitAnimationSet", menuName = "Turnroot/Units/Animation Set")]
    public class UnitAnimationSet : ScriptableObject
    {
        [Tooltip("Idle clips. One is picked at random each time the set is applied.")]
        public AnimationClip[] Idle = new AnimationClip[0];

        public AnimationClip Walk;

        [Tooltip("Optional. Units without a run clip use Walk.")]
        public AnimationClip Run;
    }
}
