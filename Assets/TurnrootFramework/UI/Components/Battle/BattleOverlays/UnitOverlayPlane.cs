using TMPro;
using Turnroot.Characters;
using Turnroot.Characters.CharacterClass;
using Turnroot.Gameplay.Maps;
using Turnroot.GameSettings;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;

namespace Turnroot.UI.Components.Battle.BattleOverlays
{
    public class UnitOverlayPlane : MonoBehaviour
    {
        public GameObject prefab;
        private GameObject planeInstance;
        public Transform targetRoot;
        public Vector3 offset;
        public Material material;
        public PlayableDirector appear;
        public PlayableDirector disappear;
        public PlayableDirector idle;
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
                planeInstance = Instantiate(prefab, transform);
                planeInstance.SetActive(false);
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

        // Static overlays render on their own object, so the material goes there instead of a plane instance.
        protected void ApplyMaterialToPlane()
        {
            if (material == null)
            {
                return;
            }
            var planeRoot = isStatic ? gameObject : planeInstance;
            if (planeRoot == null)
            {
                return;
            }
            foreach (var renderer in planeRoot.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = material;
            }
        }

        // Static overlays stay active so coroutines on them keep working. Only their renderers toggle.
        private void SetStaticRenderersEnabled(bool enabled)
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
                SetStaticRenderersEnabled(true);
                return;
            }
            if (IsVisible)
            {
                return;
            }
            IsVisible = true;
            _isHiding = false;
            disappear.Stop();
            planeInstance.SetActive(true);
            appear.Play();
        }

        public void Disappear()
        {
            if (isStatic)
            {
                IsVisible = false;
                SetStaticRenderersEnabled(false);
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
                planeInstance.SetActive(false);
            }
        }
    }
}
