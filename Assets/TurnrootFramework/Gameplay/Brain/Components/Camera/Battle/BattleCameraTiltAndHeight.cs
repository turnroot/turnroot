using System.Collections;
using Turnroot.Gameplay.PlayerSettings;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Brain.Segments
{
    public partial class CameraBrain : BrainComponent
    {
        private static readonly float[] PitchOptions = { 90f, 75f, 55f };
        private static readonly float[] HeightOptions = { 16f, 12f, 9f, 6f };
        private const int DefaultPitchIndex = 1;
        private const int DefaultHeightIndex = 1;
        private const float TiltHeightDuration = 0.5f;

        private int _pitchIndex = DefaultPitchIndex;
        private int _heightIndex = DefaultHeightIndex;
        private float _currentPitch = PitchOptions[DefaultPitchIndex];
        private float _currentHeight = HeightOptions[DefaultHeightIndex];
        private Coroutine _tiltHeightCoroutine;

        private bool IsTiltHeightAnimating => _tiltHeightCoroutine != null;

        private void ResetBattleCameraTilt()
        {
            StopTiltHeightAnimation();

            _pitchIndex = DefaultPitchIndex;
            _heightIndex = DefaultHeightIndex;
            _currentPitch = PitchOptions[_pitchIndex];
            _currentHeight = HeightOptions[_heightIndex];

            var camTransform = _battleMapCamera.transform;
            camTransform.rotation = Quaternion.Euler(_currentPitch, camTransform.eulerAngles.y, 0f);
            var position = camTransform.position;
            position.y = _currentHeight;
            camTransform.position = position;
        }

        public OperationResult CycleBattleCameraPitch(int direction)
        {
            var validation = OperationResultGuards.RequireNotNull(
                _battleMapCamera,
                nameof(_battleMapCamera)
            );
            if (!validation.Success)
            {
                return validation;
            }

            _pitchIndex = Wrap(_pitchIndex + direction, PitchOptions.Length);
            StartTiltHeightTransition();
            return OperationResult.Successful();
        }

        public OperationResult CycleBattleCameraHeight(int direction)
        {
            var validation = OperationResultGuards.RequireNotNull(
                _battleMapCamera,
                nameof(_battleMapCamera)
            );
            if (!validation.Success)
            {
                return validation;
            }

            _heightIndex = Wrap(_heightIndex + direction, HeightOptions.Length);
            StartTiltHeightTransition();
            return OperationResult.Successful();
        }

        private void StartTiltHeightTransition()
        {
            StopTiltHeightAnimation();

            var animated =
                gameplayPlayerSettings != null && gameplayPlayerSettings.AnimatedCameraMovement;
            if (!animated)
            {
                _currentPitch = PitchOptions[_pitchIndex];
                _currentHeight = HeightOptions[_heightIndex];
                ApplyTiltAndHeight(FocusWorldPoint());
                return;
            }

            _tiltHeightCoroutine = StartCoroutine(TiltHeightRoutine(FocusWorldPoint()));
        }

        private IEnumerator TiltHeightRoutine(Vector3 focus)
        {
            var startPitch = _currentPitch;
            var startHeight = _currentHeight;
            var endPitch = PitchOptions[_pitchIndex];
            var endHeight = HeightOptions[_heightIndex];

            var elapsed = 0f;
            while (elapsed < TiltHeightDuration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / TiltHeightDuration));
                _currentPitch = Mathf.Lerp(startPitch, endPitch, t);
                _currentHeight = Mathf.Lerp(startHeight, endHeight, t);
                ApplyTiltAndHeight(focus);
                yield return null;
            }

            _currentPitch = endPitch;
            _currentHeight = endHeight;
            ApplyTiltAndHeight(focus);
            _tiltHeightCoroutine = null;
        }

        private void StopTiltHeightAnimation()
        {
            if (_tiltHeightCoroutine != null)
            {
                StopCoroutine(_tiltHeightCoroutine);
                _tiltHeightCoroutine = null;
            }
        }

        private Vector3 FocusWorldPoint()
        {
            var gridPos = _lastCursorGridPos ?? SetBattleGridCameraNeutralCenter();
            var world = mapGrid.GetTerrainAdjustedWorldPosition(gridPos);
            return new Vector3(world.x, 0f, world.z);
        }

        private void ApplyTiltAndHeight(Vector3 focus)
        {
            var camTransform = _battleMapCamera.transform;
            var rotation = Quaternion.Euler(_currentPitch, camTransform.eulerAngles.y, 0f);
            var distance = _currentHeight / Mathf.Sin(_currentPitch * Mathf.Deg2Rad);

            camTransform.rotation = rotation;
            camTransform.position = focus - (rotation * Vector3.forward * distance);
            _targetCameraPosition = camTransform.position;
            _currentVelocity = Vector3.zero;
        }

        private static int Wrap(int index, int length) => ((index % length) + length) % length;
    }
}
