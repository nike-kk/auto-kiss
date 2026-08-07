// AutoKiss source file: DiagnosticState.cs
// Purpose: Aggregates all runtime information consumed by the debug overlay and periodic diagnostic logging.
// Notes: This model isolates debug presentation from the live runtime objects.

using System;
using UnityEngine;

namespace AutoKiss
{
    // Combines scene, camera, target, compatibility, kiss, and visual state for diagnostic consumers.
    internal sealed class DiagnosticState
    {
        internal DateTime Timestamp;
        internal string SceneName;
        internal bool IsHScene;
        internal bool IsVrScene;
        internal string HControllerIdentity;
        internal Camera Camera;
        internal int CameraCandidateCount;
        internal string CameraCandidateSummary;
        internal string CameraSelectionReason;
        internal FemaleTarget Target;
        internal int TargetCount;
        internal int TargetDisplayIndex;
        internal DiagnosticSample Sample;
        internal Vector3 PlayerMouthOffset;
        internal float ReferenceFov;
        internal KissRuntimeState Kiss;
        internal CompatibilityState Compatibility;
        internal VisualEnhancementState Visual;
    }
}
