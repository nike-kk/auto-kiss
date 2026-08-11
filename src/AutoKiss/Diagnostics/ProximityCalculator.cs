// AutoKiss source file: ProximityCalculator.cs
// Purpose: Calculates optical and world-space proximity metrics from the active camera and selected female mouth target.
// Notes: Optical distance is FOV-aware; world distance is optional and configured separately.

using UnityEngine;

namespace AutoKiss
{
    // Calculates optical/world distance, viewport position, approach direction, and related diagnostics.
    internal sealed class ProximityCalculator
    {
        // Reuse one mutable sample object instead of allocating frame-data on every Update. The
        // session consumes the sample synchronously and never retains historical sample objects.
        private readonly DiagnosticSample _sample = new DiagnosticSample();
        private float _previousDistance;
        private Vector3 _previousCameraPosition;
        private float _previousFov;
        private bool _hasPreviousSample;
        private string _recentZoomMode = "stable";
        private float _zoomModeHoldSeconds;

        internal DiagnosticSample Calculate(
            Camera camera,
            FemaleTarget target,
            Vector3 playerMouthOffset,
            float referenceFov,
            float deltaTime)
        {
            DiagnosticSample sample = _sample;
            ResetSample(sample);
            if (!RuntimeUtil.IsAliveAndActive(camera) || target == null || !target.IsValid)
            {
                Reset();
                return sample;
            }

            Vector3 targetMouth = target.MouthPosition;
            Vector3 targetHead = target.HeadPosition;
            Vector3 playerMouth = camera.transform.TransformPoint(playerMouthOffset);
            Vector3 cameraToMouth = targetMouth - camera.transform.position;
            float cameraDepth = Vector3.Dot(cameraToMouth, camera.transform.forward);
            Vector3 viewport = camera.WorldToViewportPoint(targetMouth);
            float worldDistance = Vector3.Distance(playerMouth, targetMouth);

            float currentFov = Mathf.Clamp(camera.fieldOfView, 1f, 179f);
            float reference = Mathf.Clamp(referenceFov, 1f, 179f);
            float opticalDistance = cameraDepth *
                Mathf.Tan(currentFov * Mathf.Deg2Rad * 0.5f) /
                Mathf.Tan(reference * Mathf.Deg2Rad * 0.5f);

            float lookAngle = cameraToMouth.sqrMagnitude < 0.000001f
                ? 0f
                : Vector3.Angle(camera.transform.forward, cameraToMouth);

            Vector3 headToMouth = targetMouth - targetHead;
            Vector3 faceForward = Vector3.ProjectOnPlane(headToMouth, target.HeadTransform.up);
            if (faceForward.sqrMagnitude < 0.000025f)
            {
                faceForward = target.HeadTransform.forward;
            }
            float faceAngle = Vector3.Angle(faceForward, playerMouth - targetMouth);

            float approachSpeed = 0f;
            float cameraMoveSpeed = 0f;
            float fovRate = 0f;
            string trend = "stable";

            if (_hasPreviousSample && deltaTime > 0.0001f)
            {
                approachSpeed = (_previousDistance - opticalDistance) / deltaTime;
                cameraMoveSpeed = Vector3.Distance(_previousCameraPosition, camera.transform.position) / deltaTime;
                fovRate = (currentFov - _previousFov) / deltaTime;

                if (approachSpeed > 0.01f)
                {
                    trend = "approaching";
                }
                else if (approachSpeed < -0.01f)
                {
                    trend = "receding";
                }

                bool transformChanged = cameraMoveSpeed > 0.002f;
                bool fovChanged = Mathf.Abs(fovRate) > 0.05f;
                if (transformChanged || fovChanged)
                {
                    _recentZoomMode = transformChanged && fovChanged
                        ? "mixed transform+FOV"
                        : (transformChanged ? "transform movement" : "FOV-only");
                    _zoomModeHoldSeconds = 1.5f;
                }
            }

            if (_zoomModeHoldSeconds > 0f)
            {
                _zoomModeHoldSeconds -= Mathf.Max(0f, deltaTime);
            }
            else
            {
                _recentZoomMode = "stable";
            }

            _previousDistance = opticalDistance;
            _previousCameraPosition = camera.transform.position;
            _previousFov = currentFov;
            _hasPreviousSample = true;

            sample.IsValid = true;
            sample.CameraPosition = camera.transform.position;
            sample.PlayerMouthPosition = playerMouth;
            sample.TargetMouthPosition = targetMouth;
            sample.TargetHeadPosition = targetHead;
            sample.MouthViewport = viewport;
            sample.WorldDistance = worldDistance;
            sample.OpticalDistance = opticalDistance;
            sample.CameraDepth = cameraDepth;
            sample.LookAngle = lookAngle;
            sample.FaceAngle = faceAngle;
            sample.ApproachSpeed = approachSpeed;
            sample.CameraMoveSpeed = cameraMoveSpeed;
            sample.FovRate = fovRate;
            sample.IsInViewport = viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
            sample.Trend = trend;
            sample.RecentZoomMode = _recentZoomMode;
            return sample;
        }

        internal void Reset()
        {
            ResetSample(_sample);
            _hasPreviousSample = false;
            _previousDistance = 0f;
            _previousCameraPosition = Vector3.zero;
            _previousFov = 0f;
            _recentZoomMode = "stable";
            _zoomModeHoldSeconds = 0f;
        }

        private static void ResetSample(DiagnosticSample sample)
        {
            sample.IsValid = false;
            sample.CameraPosition = Vector3.zero;
            sample.PlayerMouthPosition = Vector3.zero;
            sample.TargetMouthPosition = Vector3.zero;
            sample.TargetHeadPosition = Vector3.zero;
            sample.MouthViewport = Vector3.zero;
            sample.WorldDistance = 0f;
            sample.OpticalDistance = 0f;
            sample.CameraDepth = 0f;
            sample.LookAngle = 0f;
            sample.FaceAngle = 0f;
            sample.ApproachSpeed = 0f;
            sample.CameraMoveSpeed = 0f;
            sample.FovRate = 0f;
            sample.IsInViewport = false;
            sample.Trend = "n/a";
            sample.RecentZoomMode = "n/a";
        }
    }
}
