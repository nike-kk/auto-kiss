// AutoKiss source file: DiagnosticSample.cs
// Purpose: Stores one calculated proximity sample, including distance, viewport, angle, and camera-motion measurements.
// Notes: One mutable sample instance is reused by the calculator and consumed synchronously by the controller/debug UI.

using UnityEngine;

namespace AutoKiss
{
    // Represents one frame of proximity measurements calculated from the active camera and target.
    // The object is a transport model only; it does not make kiss-state decisions.
    internal sealed class DiagnosticSample
    {
        internal static readonly DiagnosticSample Empty = new DiagnosticSample();

        internal bool IsValid;
        internal Vector3 CameraPosition;
        internal Vector3 PlayerMouthPosition;
        internal Vector3 TargetMouthPosition;
        internal Vector3 TargetHeadPosition;
        internal Vector3 MouthViewport;
        internal float WorldDistance;
        internal float OpticalDistance;
        internal float CameraDepth;
        internal float LookAngle;
        internal float FaceAngle;
        internal float ApproachSpeed;
        internal float CameraMoveSpeed;
        internal float FovRate;
        internal bool IsInViewport;
        internal string Trend = "n/a";
        internal string RecentZoomMode = "n/a";
    }
}
