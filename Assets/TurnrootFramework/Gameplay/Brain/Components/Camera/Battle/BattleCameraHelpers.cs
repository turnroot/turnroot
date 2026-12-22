using System.Collections;
using System.Linq;
using Turnroot.Characters.Components;
using Turnroot.Gameplay.Combat;
using Turnroot.Gameplay.Maps;
using Turnroot.Gameplay.PlayerSettings;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Brain.Segments
{
    /// <summary>
    /// Partial class containing battle camera helper methods for positioning, rotation, and smooth panning.
    /// </summary>
    public partial class CameraBrain : BrainComponent
    {
        [HideInInspector]
        public int CurrentAngle;
        private Coroutine _rotationCoroutine;
        private const float AnimatedRotationDuration = 0.3f;
        public float duration;

        #region Camera Positioning and Rotation
        public void ComputeTargetPosition(Vector2Int gridPosition)
        {
            Vector3 targetWorldPos = mapGrid.GetTerrainAdjustedWorldPosition(gridPosition);
            // The battle cursor and grid are drawn flat at Y = 0, so aim at the ground plane.
            targetWorldPos.y = 0f;

            // Compute desired camera position so that the target world position appears at the camera's center.
            // We try to preserve the camera's Y (height) and compute the correct scalar along the camera forward
            // vector so that the line from camera to target is colinear with the camera forward direction.
            var cam = _battleMapCamera.transform;
            Vector3 f = cam.forward;
            Vector3 camPos = cam.position;
            const float eps = 1e-4f;
            float k;

            // Prefer solving using the Y component so we can keep camera height unchanged.
            if (Mathf.Abs(f.y) > eps)
            {
                // k is chosen so that (targetWorldPos - (targetWorldPos - k*f)).y == camPos.y
                // i.e., targetWorldPos.y - k*f.y == camPos.y => k = (targetWorldPos.y - camPos.y) / f.y
                k = (targetWorldPos.y - camPos.y) / f.y;
            }
            else if (Mathf.Abs(f.x) > eps)
            {
                // Fallback to X component if forward is nearly horizontal in Y.
                k = (targetWorldPos.x - camPos.x) / f.x;
            }
            else if (Mathf.Abs(f.z) > eps)
            {
                // Last fallback to Z component.
                k = (targetWorldPos.z - camPos.z) / f.z;
            }
            else
            {
                // Degenerate forward vector; fall back to previous origin-based approach.
                var originWorldPos = mapGrid.GetTerrainAdjustedWorldPosition(Vector2Int.zero);
                Vector3 cameraToOrigin = camPos - originWorldPos;
                k = Vector3.Dot(cameraToOrigin, f);
                if (Mathf.Abs(k) < 0.001f)
                {
                    k = cameraToOrigin.magnitude;
                }
            }

            Vector3 newPos = targetWorldPos - (f * k);

            // Preserve camera height when possible (prevents camera dropping through terrain).
            newPos.y = camPos.y;

            _targetCameraPosition = newPos;
        }

        // factor multiplies the normal pan speed (1 = default, 0.5 = half speed, 2 = double speed)
        private float _panSpeedOverride = 1f;

        // last grid position the battle cursor was reported at, used to detect single-tile steps
        private Vector2Int? _lastCursorGridPos;

        public void MoveCameraToPosition(Vector2Int gridPosition, float panSpeedFactor = 1f)
        {
            ComputeTargetPosition(gridPosition);
            _shouldMove = true;
            _panSpeedOverride = panSpeedFactor;
        }

        public OperationResult RotateBattleCamera(float rotateInput)
        {
            var validation = OperationResultGuards.RequireNotNull(
                _battleMapCamera,
                nameof(_battleMapCamera)
            );
            if (!validation.Success)
            {
                return validation;
            }

            // Yaw would fight an in-flight tilt/height transition, so ignore it until that finishes.
            if (IsTiltHeightAnimating)
            {
                return OperationResult.Successful();
            }

            // Get the current map grid point we're looking at
            var currentGridPoint = SetBattleGridCameraNeutralCenter();

            // Rotate by 45 degrees around Y axis; positive input = clockwise, negative = counterclockwise
            float angle = rotateInput > 0 ? 90f : -90f;

            // If animated camera movement is enabled, rotate over time; otherwise rotate immediately
            if (gameplayPlayerSettings != null && gameplayPlayerSettings.AnimatedCameraMovement)
            {
                duration = UiSettings?.CameraRotationDuration ?? AnimatedRotationDuration;
                switch (gameplayPlayerSettings.SpeedSetting)
                {
                    case GameplayPlayerSettings.GameSpeed.Fast:
                        duration *= 0.75f;
                        break;
                    case GameplayPlayerSettings.GameSpeed.VeryFast:
                        duration *= 0.5f;
                        break;
                }

                // If a rotation is already in progress, ignore additional rotate inputs to keep
                // camera rotations aligned to 90° steps and prevent desync.
                if (_rotationCoroutine != null)
                {
                    return OperationResult.Successful();
                }

                _rotationCoroutine = StartCoroutine(
                    RotateCameraRoutine(angle, duration, currentGridPoint)
                );
            }
            else
            {
                _battleMapCamera.transform.Rotate(0f, angle, 0f, Space.World);
                CurrentAngle = (CurrentAngle + (rotateInput > 0 ? 90 : -90) + 360) % 360;
                // Find new target position from current grid point and transform immediately
                ComputeTargetPosition(currentGridPoint);
                _battleMapCamera.transform.position = _targetCameraPosition;
            }
            return OperationResult.Successful();
        }

        private IEnumerator RotateCameraRoutine(
            float angle,
            float duration,
            Vector2Int currentGridPoint
        )
        {
            var startRot = _battleMapCamera.transform.rotation;
            var endRot = Quaternion.Euler(0f, angle, 0f) * startRot;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                var newRot = Quaternion.Slerp(startRot, endRot, t);
                _battleMapCamera.transform.rotation = newRot;

                // Recompute target position for the intermediate rotation to keep the same focus point
                ComputeTargetPosition(currentGridPoint);
                _battleMapCamera.transform.position = _targetCameraPosition;

                yield return null;
            }

            // Ensure final rotation and position are exact
            _battleMapCamera.transform.rotation = endRot;
            ComputeTargetPosition(currentGridPoint);
            _battleMapCamera.transform.position = _targetCameraPosition;

            // Update logical current angle (wrap into 0..359)
            var deltaAngle = (int)angle;
            CurrentAngle = (CurrentAngle + deltaAngle) % 360;
            if (CurrentAngle < 0)
            {
                CurrentAngle += 360;
            }

            // Clear current rotation coroutine handle. Any rotation inputs during animation are ignored.
            _rotationCoroutine = null;
        }

        private void HandleBattleMapCameraPan()
        {
            if (_battleMapCamera == null || mapGrid == null)
            {
                return;
            }

            Vector3 currentPos = _battleMapCamera.transform.position;

            if (
                Vector3.Distance(currentPos, _targetCameraPosition)
                > UiSettings.CameraPanStopDistance
            )
            {
                float baseSpeed = UiSettings?.CameraPanSpeed ?? 0.3f;
                // apply override factor if one was provided
                baseSpeed *= _panSpeedOverride;
                float smoothTime = 1.005f - baseSpeed;
                switch (gameSpeed)
                {
                    case GameplayPlayerSettings.GameSpeed.Fast:
                        smoothTime *= 0.75f;
                        break;
                    case GameplayPlayerSettings.GameSpeed.VeryFast:
                        smoothTime *= 0.5f;
                        break;
                }

                if (gameplayPlayerSettings.AnimatedCameraMovement == false)
                {
                    smoothTime = .0001f;
                }

                Vector3 newPos = Vector3.SmoothDamp(
                    currentPos,
                    _targetCameraPosition,
                    ref _currentVelocity,
                    smoothTime
                );

                _battleMapCamera.transform.position = newPos;
            }
            else
            {
                // reached or nearly reached target; reset override
                _panSpeedOverride = 1f;

                // stop moving once we've arrived to avoid drifting small distances
                _shouldMove = false;
            }
        }

        #endregion

        #region Battle Camera Setup

        public void SetBattleMapCamera(Camera cam)
        {
            _battleMapCamera = cam;
            if (cam != null)
            {
                _targetCameraPosition = cam.transform.position;
            }
        }

        public OperationResult InitializeBattleMapCamera(BattleGameObject battleObject)
        {
            if (battleObject == null)
            {
                return OperationResult.Failure(
                    "Cannot initialize BattleMapCamera because BattleObject is null"
                );
            }

            var battleObjectCameras = battleObject.GetComponentsInChildren<Camera>();
            foreach (var cam in battleObjectCameras)
            {
                if (cam == null)
                {
                    continue;
                }

                if (cam.CompareTag("BattleMapCamera"))
                {
                    SetBattleMapCamera(cam);
                    return OperationResult.Successful();
                }
            }
            return OperationResult.Failure(
                "No camera with tag 'BattleMapCamera' found in BattleObject"
            );
        }

        public Vector2Int SetBattleGridCameraNeutralCenter()
        {
            // Prefer the battle context map grid, but fall back to the pre-battle preparation map if available.
            var mapGridToUse = mapGrid ?? Brain?.battleBrain.PreparationObject?.MapGrid;
            if (mapGridToUse == null)
            {
                return Vector2Int.zero;
            }

            if (_battleMapCamera == null)
            {
                if (BattleObject != null)
                {
                    InitializeBattleMapCamera(BattleObject);
                }
                else
                {
                    "BattleObject is null; cannot initialize BattleMapCamera neutral center".LogWarning();
                }

                if (_battleMapCamera == null)
                {
                    return Vector2Int.zero;
                }
            }

            // Initialize target position to current camera position
            _targetCameraPosition = _battleMapCamera.transform.position;

            Vector3 cameraCenter = _battleMapCamera.transform.position;
            Ray ray = new Ray(cameraCenter, _battleMapCamera.transform.forward);

            Vector3 targetPoint = Physics.Raycast(
                ray,
                out RaycastHit hit,
                200f,
                BattleObject.GroundLayerMask
            )
                ? hit.point
                : cameraCenter;

            var allGridPoints = mapGridToUse.GetAllGridPoints();
            if (allGridPoints == null || allGridPoints.Count == 0)
            {
                return Vector2Int.zero;
            }

            MapGridPoint closestPoint = null;
            float closestDistance = float.MaxValue;

            foreach (var gridPoint in allGridPoints)
            {
                Vector3 gridWorldPos = mapGridToUse.GetTerrainAdjustedWorldPosition(
                    gridPoint.CoordinatesInt
                );
                float distance = Vector3.Distance(targetPoint, gridWorldPos);

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestPoint = gridPoint;
                }
            }

            return closestPoint == null ? Vector2Int.zero : closestPoint.CoordinatesInt;
        }

        #endregion

        #region Battle and Cursor Event Handling

        private void HandleBattleStarted()
        {
            _lastCursorGridPos = null;

            var battleObject = Brain?.battleBrain.BattleObject;
            if (battleObject == null)
            {
                return;
            }

            // Ensure map grid reference
            mapGrid = battleObject.MapGrid ?? Brain?.battleBrain.PreparationObject?.MapGrid;

            // Ensure camera is initialized
            InitializeBattleMapCamera(battleObject);

            if (_battleMapCamera == null || mapGrid == null)
            {
                return;
            }

            ResetBattleCameraTilt();

            var prep = Brain.battleBrain.PreparationObject;
            var placements = prep?.placements;
            if (placements == null || placements.Count == 0)
            {
                "CameraBrain: No placements available at battle start - skipping cursor initialization".LogWarning();
                var center = SetBattleGridCameraNeutralCenter();
                // Don't try to move cursor if we have no valid positions - let it initialize naturally
                ComputeTargetPosition(center);
                if (_battleMapCamera != null)
                {
                    _battleMapCamera.transform.position = _targetCameraPosition;
                }
                _shouldMove = true;
                return;
            }

            Vector2Int targetPos = Vector2Int.zero;
            bool found = false;
            foreach (var kvp in placements)
            {
                var spawnPosition = kvp.Key;
                var characterData = kvp.Value;
                if (characterData == null)
                {
                    continue;
                }
                if (characterData.Which == CharacterWhich.AVATAR)
                {
                    targetPos = spawnPosition;
                    found = true;
                    break;
                }
            }
            if (!found && placements.Count > 0)
            {
                targetPos = placements.Keys.First();
            }

            Brain.PublishCursorMoveRequested(targetPos);
            ComputeTargetPosition(targetPos);
            if (_battleMapCamera != null)
            {
                _battleMapCamera.transform.position = _targetCameraPosition;
            }
            _shouldMove = true;
        }

        private void HandleCursorMoved(Vector2Int gridPos)
        {
            var previousGridPos = _lastCursorGridPos;
            _lastCursorGridPos = gridPos;

            if (!_isBattleState || mapGrid == null || _battleMapCamera == null)
            {
                return;
            }

            Vector3 cursorWorldPos = mapGrid.GetTerrainAdjustedWorldPosition(gridPos);
            Vector3 cursorFlatPos = new Vector3(cursorWorldPos.x, 0f, cursorWorldPos.z);
            Vector3 cursorVisualPos = cursorFlatPos + (UiSettings?.BattleCursorOffset ?? Vector3.zero);
            Vector3 cursorViewportPos = _battleMapCamera.WorldToViewportPoint(cursorVisualPos);

            bool offscreen =
                cursorViewportPos.z < 0f
                || cursorViewportPos.x < 0f
                || cursorViewportPos.x > 1f
                || cursorViewportPos.y < 0f
                || cursorViewportPos.y > 1f;

            float deadzone = gameplayPlayerSettings?.BattleCursorDeadzone ?? 0.25f;
            bool inOuterQuarter =
                cursorViewportPos.x < deadzone
                || cursorViewportPos.x > 1f - deadzone
                || cursorViewportPos.y < deadzone
                || cursorViewportPos.y > 1f - deadzone;

            if (!offscreen && !inOuterQuarter)
            {
                return;
            }

            bool isSingleTileStep =
                previousGridPos.HasValue
                && Mathf.Max(
                    Mathf.Abs(gridPos.x - previousGridPos.Value.x),
                    Mathf.Abs(gridPos.y - previousGridPos.Value.y)
                ) == 1;

            if (!isSingleTileStep)
            {
                // Teleports can't be tracked one tile at a time, so recenter smoothly.
                MoveCameraToPosition(gridPos);
                return;
            }

            // Shift the camera by exactly the cursor's world step so it stays at the same screen position, with no smoothing.
            Vector3 step = cursorWorldPos - mapGrid.GetTerrainAdjustedWorldPosition(previousGridPos.Value);
            step.y = 0f;
            _battleMapCamera.transform.position += step;
            _targetCameraPosition += step;
        }
        #endregion
    }

}
