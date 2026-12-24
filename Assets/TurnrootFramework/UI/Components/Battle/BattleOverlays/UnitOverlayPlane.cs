using UnityEngine;
using UnityEngine.Playables;

namespace Turnroot.UI.Components.Battle.BattleOverlays
{
    public class UnitOverlayPlane : MonoBehaviour
    {
        [HideInInspector]
        public Transform targetRoot;

        [HideInInspector]
        public Vector3 offset;

        [HideInInspector]
        public Material material;
        public PlayableDirector appear;
        public PlayableDirector disappear;
        public PlayableDirector idle;

        [HideInInspector]
        public bool isStatic;

        private protected void Awake()
        {
            isStatic = appear == null && disappear == null && idle == null;
            if (!isStatic)
            {
                appear.playOnAwake = false;
                disappear.playOnAwake = false;
                idle.playOnAwake = false;
                appear.stopped += OnAppearStopped;
                disappear.stopped += OnDisappearStopped;
                SetRenderersEnabled(false);
            }
        }

        public void AttachToTargetRoot()
        {
            if (targetRoot != null)
            {
                transform.SetParent(targetRoot, false);
                transform.SetLocalPositionAndRotation(offset, Quaternion.identity);
            }
        }

        public bool IsVisible { get; private set; }
        private bool _isHiding;

        // The overlay stays active so coroutines and playables keep running. Only its renderers toggle.
        private void SetRenderersEnabled(bool enabled)
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = enabled;
            }
        }

        public void Appear()
        {
            if (isStatic)
            {
                IsVisible = true;
                SetRenderersEnabled(true);
                return;
            }
            if (IsVisible)
            {
                return;
            }
            IsVisible = true;
            _isHiding = false;
            disappear.Stop();
            SetRenderersEnabled(true);
            appear.Play();
        }

        public void Disappear()
        {
            if (isStatic)
            {
                IsVisible = false;
                SetRenderersEnabled(false);
                return;
            }
            if (!IsVisible)
            {
                return;
            }
            IsVisible = false;
            _isHiding = true;
            idle.Stop();
            disappear.Play();
        }

        private void OnAppearStopped(PlayableDirector obj)
        {
            if (IsVisible)
            {
                idle.Play();
            }
        }

        private void OnDisappearStopped(PlayableDirector obj)
        {
            if (_isHiding)
            {
                SetRenderersEnabled(false);
            }
        }

        protected void FollowTargetRoot(bool rotateY180 = false)
        {
            if (targetRoot == null)
            {
                return;
            }
            if (rotateY180)
            {
                transform.SetPositionAndRotation(
                    targetRoot.position + offset,
                    Quaternion.Euler(0f, 180f, 0f)
                );
                return;
            }
            else
            {
                transform.SetPositionAndRotation(targetRoot.position + offset, Quaternion.identity);
            }
        }
    }
}
