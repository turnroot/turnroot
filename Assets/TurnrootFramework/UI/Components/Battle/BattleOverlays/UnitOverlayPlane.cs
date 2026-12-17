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
        public GameObject plane;
        public Transform targetRoot;
        public Transform offset;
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
                plane.SetActive(false);
            }
        }

        public void Appear()
        {
            plane.SetActive(true);
            appear.Play();
        }

        public void Disappear()
        {
            idle.Stop();
            disappear.Play();
            disappear.stopped += OnDisappearStopped;
        }

        private void OnAppearStopped(PlayableDirector obj) => idle.Play();

        private void OnDisappearStopped(PlayableDirector obj) => plane.SetActive(false);
    }
}
