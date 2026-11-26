// AutoKiss source file: StandardKissBridge.cs
// Purpose: Translates AutoKiss state-machine decisions into game-native kiss actions.
// Notes: This is the boundary between AutoKiss policy/state and mutable game H-scene objects.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AutoKiss
{
    // Adapts the AutoKiss state machine to the game native kiss path.
    internal sealed class StandardKissBridge : IDisposable
    {
        private sealed class CapturedAibuContext
        {
            internal string ContextIdentity = "";
            internal int ActionUseItem = -1;
            internal object UseItem;
            internal string UseItemIdentity = "-";
            internal string ModeName = "-";
            internal string AnimationName = "-";
            internal bool HadActiveItem;

            internal string Summary
            {
                get
                {
                    return HadActiveItem
                        ? "actionUseItem=" + ActionUseItem + " item=" + UseItemIdentity
                        : "no active caress item";
                }
            }
        }

        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private readonly Harmony _harmony;

        private object _handCtrl;
        private object _hFlag;
        private Type _handCtrlType;
        private Type _hFlagType;
        private MethodInfo _isKissActionMethod;
        private MethodInfo _kissActionMethod;
        private MethodInfo _dragActionMethod;
        private MethodInfo _onCollisionMethod;
        private MethodInfo _addKissMethod;
        private MethodInfo _dragStartMethod;
        private MethodInfo _animatorRestartMethod;
        private string _isKissMethodIdentity = "";
        private string _kissActionMethodIdentity = "";
        private string _dragActionMethodIdentity = "";
        private string _onCollisionMethodIdentity = "";
        private string _addKissMethodIdentity = "";
        private object _mouthClickValue;
        private object _mouthTouchValue;
        private object _noneClickValue;
        private object _noneFinishValue;
        private object _originalClickValue;
        private string _boundContextIdentity = "";
        private string _patchedIsKissIdentity = "";
        private string _patchedKissActionIdentity = "";
        private string _patchedDragActionIdentity = "";
        private string _patchedOnCollisionIdentity = "";
        private string _patchedAddKissIdentity = "";
        private bool _disposed;
        private bool _aibuProviderPatchAttempted;
        private bool _actionActive;
        private bool _actionIsAutomatic;
        private bool _nativeAibuAction;
        private int _contextRevision;
        private string _lastStatus = "not resolved";
        private bool _finishInterruptPending;
        private string _finishInterruptReason = "-";
        private string _lastSuppressedFinish = "-";
        private float _suppressedFinishStatusSeconds;
        private float _keepKissFinishResumeGraceSeconds;
        private readonly System.Random _finishPolicyRandom = new System.Random();
        private bool _randomFinishBehaviorLatched;
        private FinishDuringAutoKissBehavior _latchedFinishBehavior = FinishDuringAutoKissBehavior.AllowFinishAndStopKiss;
        private string _latchedFinishBehaviorSource = "-";

        private CapturedAibuContext _aibuContext;
        private bool _recoveryPending;
        private float _recoveryDelaySeconds;
        private string _recoveryStatus = "idle";
        // Tracks the lifecycle of a game finish action without relying on sticky HFlag.finish values.
        private enum FinishGatePhase
        {
            Idle,
            Requested,
            Playing,
            Returning
        }

        private object _hSceneProc;
        private object _activeHProc;
        private Animator _finishAnimator;
        private float _finishAnimatorRetrySeconds;
        private readonly HashSet<string> _patchedSetPlayIdentities = new HashSet<string>();

        private FinishGatePhase _finishGatePhase = FinishGatePhase.Idle;
        private string _finishGateName = "none";
        private string _finishSignal = "-";
        private string _lastRawFinishName = "none";
        private string _lastClickName = "none";
        private string _lastSetPlayName = "-";
        private string _lastAnimStateName = "-";
        private bool _finishSawPreFinish;
        private float _finishPhaseSeconds;
        private float _finishReturnStableSeconds;
        private int _lastReplay;
        private bool _animatorSettled;
        private string _animatorSettleStatus = "unresolved";

        internal StandardKissBridge(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
            _harmony = new Harmony(Plugin.PluginGuid + ".autokiss");
        }

        internal bool IsReady
        {
            get
            {
                return !_disposed &&
                       _handCtrl != null &&
                       _hFlag != null &&
                       _mouthClickValue != null &&
                       _noneClickValue != null &&
                       _isKissActionMethod != null &&
                       _addKissMethod != null &&
                       String.Equals(_patchedIsKissIdentity, _isKissMethodIdentity, StringComparison.Ordinal) &&
                       String.Equals(_patchedAddKissIdentity, _addKissMethodIdentity, StringComparison.Ordinal);
            }
        }

        internal bool ActionActive
        {
            get { return _actionActive; }
        }

        internal bool ActionIsAutomatic
        {
            get { return _actionActive && _actionIsAutomatic; }
        }

        internal bool NativeAibuActionActive
        {
            get { return _actionActive && _actionIsAutomatic && _nativeAibuAction; }
        }

        internal bool NativeAibuModeEnabled
        {
            get { return _config.UseAibuKissMode.Value && IsAibuMode(ModeName); }
        }

        // Background bridge work is required only while an owned action, delayed Aibu restore, or
        // already-observed finish sequence needs continued tracking.
        internal bool NeedsMaintenance
        {
            // Once a finish sequence has been observed, keep advancing its gate even if proximity
            // later becomes invalid. Before that point, idle finish state is sampled on demand only
            // when spatial entry conditions are actually satisfied.
            get
            {
                return _actionActive || _recoveryPending ||
                    _finishGatePhase != FinishGatePhase.Idle || _randomFinishBehaviorLatched;
            }
        }

        // The expensive context discovery scan is needed only when the cached HandCtrl/HFlag pair
        // has disappeared, changed, or has not yet been bound successfully.
        internal bool NeedsRefresh
        {
            get { return !IsReady || !IsBoundContextCurrent(); }
        }

        internal int ContextRevision
        {
            get { return _contextRevision; }
        }

        internal string Status
        {
            get { return _lastStatus; }
        }

        internal bool RecoveryPending
        {
            get { return _recoveryPending; }
        }

        internal string RecoveryStatus
        {
            get { return _recoveryStatus; }
        }

        internal bool ShouldYieldToFinish
        {
            get
            {
                return _actionActive && _actionIsAutomatic &&
                    IsFinishBehavior(FinishDuringAutoKissBehavior.AllowFinishAndStopKiss) &&
                    _finishInterruptPending;
            }
        }

        internal string FinishInterruptionReason
        {
            get { return _finishInterruptReason; }
        }

        internal bool FinishActionOwnsInputWhileKissContinues
        {
            get
            {
                return _actionActive && _actionIsAutomatic &&
                    IsFinishBehavior(FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss) &&
                    _finishGatePhase != FinishGatePhase.Idle;
            }
        }

        internal bool IgnoreAnimationChangeForFinish
        {
            get
            {
                return _actionActive && _actionIsAutomatic &&
                    IsFinishBehavior(FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss) &&
                    (_finishGatePhase != FinishGatePhase.Idle || _keepKissFinishResumeGraceSeconds > 0f);
            }
        }

        internal string FinishPolicyName
        {
            get
            {
                FinishDuringAutoKissBehavior configured = _config.FinishDuringAutoKiss.Value;
                if (configured != FinishDuringAutoKissBehavior.RandomPerFinish)
                {
                    return configured.ToString();
                }

                return _randomFinishBehaviorLatched
                    ? "RandomPerFinish -> " + _latchedFinishBehavior.ToString()
                    : "RandomPerFinish (awaiting finish)";
            }
        }

        private FinishDuringAutoKissBehavior EffectiveFinishBehavior
        {
            get
            {
                FinishDuringAutoKissBehavior configured = _config.FinishDuringAutoKiss.Value;
                if (configured != FinishDuringAutoKissBehavior.RandomPerFinish)
                {
                    return configured;
                }

                return _randomFinishBehaviorLatched
                    ? _latchedFinishBehavior
                    : FinishDuringAutoKissBehavior.RandomPerFinish;
            }
        }

        private bool IsFinishBehavior(FinishDuringAutoKissBehavior behavior)
        {
            return EffectiveFinishBehavior == behavior;
        }

        private FinishDuringAutoKissBehavior ResolveFinishBehaviorForIntent(string name, string signal)
        {
            FinishDuringAutoKissBehavior configured = _config.FinishDuringAutoKiss.Value;
            if (configured != FinishDuringAutoKissBehavior.RandomPerFinish)
            {
                return configured;
            }

            if (!_randomFinishBehaviorLatched)
            {
                _latchedFinishBehavior = (FinishDuringAutoKissBehavior)_finishPolicyRandom.Next(0, 3);
                _randomFinishBehaviorLatched = true;
                _latchedFinishBehaviorSource = (IsUnknownName(name) ? "finish action" : name) +
                    " via " + signal;
                _log.LogInfo("AutoKiss selected random finish policy: " +
                    _latchedFinishBehavior.ToString() + " for " + _latchedFinishBehaviorSource);
            }

            return _latchedFinishBehavior;
        }

        private void ReleaseRandomFinishBehavior(string reason)
        {
            if (!_randomFinishBehaviorLatched)
            {
                return;
            }

            _log.LogInfo("AutoKiss released random finish policy " +
                _latchedFinishBehavior.ToString() + ": " + reason);
            _randomFinishBehaviorLatched = false;
            _latchedFinishBehavior = FinishDuringAutoKissBehavior.AllowFinishAndStopKiss;
            _latchedFinishBehaviorSource = "-";
        }

        internal string FinishGateStatus
        {
            get
            {
                if (_finishGatePhase == FinishGatePhase.Idle)
                {
                    if (_suppressedFinishStatusSeconds > 0f && !String.IsNullOrEmpty(_lastSuppressedFinish))
                    {
                        return "suppressed during AutoKiss: " + _lastSuppressedFinish;
                    }
                    return "none";
                }

                string state = CurrentAnimationStateName;
                string keepSuffix = _actionActive && _actionIsAutomatic &&
                    IsFinishBehavior(FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss)
                    ? "; AutoKiss kept"
                    : "";
                if (_finishGatePhase == FinishGatePhase.Requested)
                {
                    return _finishGateName + " requested " + _finishPhaseSeconds.ToString("0.00") +
                        " s; state=" + state + "; signal=" + _finishSignal + keepSuffix;
                }

                if (_finishGatePhase == FinishGatePhase.Playing)
                {
                    return _finishGateName + " playing " + _finishPhaseSeconds.ToString("0.00") +
                        " s; state=" + state + "; setPlay=" + _lastSetPlayName +
                        "; rePlay=" + _lastReplay;
                }

                float stableRequired = Mathf.Max(0f, _config.FinishReturnStableSeconds.Value);
                return _finishGateName + " returning " + _finishReturnStableSeconds.ToString("0.00") +
                    "/" + stableRequired.ToString("0.00") + " s; state=" + state +
                    "; animator=" + _animatorSettleStatus;
            }
        }

        internal string AibuContextSummary
        {
            get { return _aibuContext == null ? "-" : _aibuContext.Summary; }
        }

        internal int PreviousActionUseItem
        {
            get { return _aibuContext == null ? -1 : _aibuContext.ActionUseItem; }
        }

        internal string ModeName
        {
            get
            {
                object mode = ReflectionAccess.GetMemberValue(_hFlag, "mode");
                return ReflectionAccess.NameOf(mode);
            }
        }

        internal string AnimationName
        {
            get
            {
                object info = ReflectionAccess.GetMemberValue(_hFlag, "nowAnimationInfo", "animationInfo");
                object name = ReflectionAccess.GetMemberValue(info, "nameAnimation", "name", "Name");
                return ReflectionAccess.NameOf(name);
            }
        }

        // Returns the primary female paired with HSceneProc.hand. Koikatsu exposes a second
        // HandCtrl separately as hand1 in multi-female contexts; AutoKiss deliberately owns only
        // the primary hand path, so AlwaysKiss consistently targets lstFemale[0] rather than
        // following camera proximity or an alternate secondary-hand target.
        internal object MainFemaleChaControl
        {
            get
            {
                IList females = ReflectionAccess.GetMemberValue(_hSceneProc, "lstFemale", "females") as IList;
                return females == null || females.Count == 0 ? null : GetIndexedValue(females, 0);
            }
        }

        internal string CurrentAnimationStateName
        {
            get
            {
                return ReflectionAccess.NameOf(
                    ReflectionAccess.GetMemberValue(_hFlag, "nowAnimStateName", "animStateName"));
            }
        }


        internal void Tick(float deltaTime)
        {
            float step = Mathf.Max(0f, deltaTime);
            if (_config.FinishDuringAutoKiss.Value != FinishDuringAutoKissBehavior.RandomPerFinish &&
                _randomFinishBehaviorLatched)
            {
                ReleaseRandomFinishBehavior("configured policy changed");
            }
            _suppressedFinishStatusSeconds = Mathf.Max(0f, _suppressedFinishStatusSeconds - step);
            _keepKissFinishResumeGraceSeconds = Mathf.Max(0f, _keepKissFinishResumeGraceSeconds - step);
            _finishAnimatorRetrySeconds = Mathf.Max(0f, _finishAnimatorRetrySeconds - step);
            UpdateFinishGate(step);

            if (_disposed || !_recoveryPending)
            {
                return;
            }

            _recoveryDelaySeconds -= Mathf.Max(0f, deltaTime);
            if (_recoveryDelaySeconds > 0f)
            {
                _recoveryStatus = "waiting " + _recoveryDelaySeconds.ToString("0.00") + " s before aibu restore";
                return;
            }

            try
            {
                RestoreAibuContext();
            }
            finally
            {
                AibuProviderPatch.SetOwner(null);
            }
        }

        // Rebinds HandCtrl, HFlag, optional provider objects, and Harmony targets after scene or
        // position changes. A valid cached context returns immediately; a full MonoBehaviour scan
        // is reserved for actual context loss/replacement rather than a fixed sub-second timer.
        internal void Refresh()
        {
            if (_disposed)
            {
                return;
            }

            if (IsBoundContextCurrent())
            {
                if (IsReady)
                {
                    _lastStatus = "ready";
                    return;
                }

                // Binding/patch setup may have failed transiently. Retry against the already-known
                // context without paying for another scene-wide discovery scan.
                try
                {
                    BindMembers();
                    PatchMethods();
                    _lastStatus = IsReady ? "ready" : _lastStatus;
                }
                catch (Exception ex)
                {
                    _lastStatus = "action bridge setup retry failed: " + ex.Message;
                }
                return;
            }

            object handCtrl;
            object hFlag;
            object hSceneProc;
            FindActiveContext(out handCtrl, out hFlag, out hSceneProc);
            string identity = BuildContextIdentity(handCtrl, hFlag);

            if (String.Equals(identity, _boundContextIdentity, StringComparison.Ordinal) &&
                handCtrl != null && hFlag != null)
            {
                // The core HandCtrl/HFlag pair is unchanged. Only refresh finish helpers if an
                // HSceneProc reference appeared or changed; ordinary animation changes do not
                // justify rebinding reflection members or re-checking Harmony patches.
                if (!ReferenceEquals(_hSceneProc, hSceneProc))
                {
                    _hSceneProc = hSceneProc;
                    _activeHProc = ResolveActiveHProc();
                    _finishAnimator = ResolveFinishAnimator();
                    _finishAnimatorRetrySeconds = _finishAnimator == null ? 1.0f : 0f;
                    PatchSetPlayMethods();
                }
                _lastStatus = IsReady ? "ready" : _lastStatus;
                return;
            }

            if (_actionActive)
            {
                Stop("H-scene action context changed", false);
            }
            else if (_recoveryPending)
            {
                CancelRecovery("H-scene context changed");
            }

            AibuProviderPatch.SetOwner(null);
            _handCtrl = handCtrl;
            _hFlag = hFlag;
            _hSceneProc = hSceneProc;
            _handCtrlType = handCtrl == null ? null : handCtrl.GetType();
            _hFlagType = hFlag == null ? null : hFlag.GetType();
            _boundContextIdentity = identity;
            _contextRevision++;
            ResetFinishGate();

            try
            {
                BindMembers();
                PatchMethods();
            }
            catch (Exception ex)
            {
                _lastStatus = "action bridge bind/patch failed: " + ex.GetType().Name + ": " + ex.Message;
                _log.LogWarning("AutoKiss action bridge setup failed: " + ex);
            }

            if (_handCtrl == null)
            {
                _lastStatus = "HandCtrl not resolved";
            }
            else if (_hFlag == null)
            {
                _lastStatus = "HFlag not resolved";
            }
            else if (_mouthClickValue == null || _noneClickValue == null)
            {
                _lastStatus = "HFlag.ClickKind mouth/none not resolved";
            }
            else if (_isKissActionMethod == null)
            {
                _lastStatus = "HandCtrl.IsKissAction not resolved";
            }
            else if (_addKissMethod == null)
            {
                _lastStatus = "HFlag.AddKiss not resolved";
            }
            else if (!IsReady)
            {
                _lastStatus = "Harmony patch not ready";
            }
            else
            {
                _lastStatus = "ready";
                _log.LogInfo("AutoKiss action bridge ready: " + identity +
                    " | mode=" + ModeName +
                    " | AibuRestart=" + (_animatorRestartMethod == null ? "unresolved" : MethodLabel(_animatorRestartMethod)) +
                    " | AibuNativeStart=" + (IsAibuNativeStartReady ? "ready" : "unresolved") +
                    " | AibuModePatch=" + (IsAibuContinuationPatchReady ? "ready" : "unresolved") +
                    " | " + AibuReadinessDetails());
            }
        }

        internal bool IsUnsafe(out string reason)
        {
            return IsUnsafe(0f, out reason);
        }

        // Checks game-side safety before start/maintenance. deltaTime is supplied by the idle
        // proximity path so finish tracking can advance without requiring an unconditional bridge
        // poll every frame while the camera is nowhere near the trigger envelope.
        internal bool IsUnsafe(float deltaTime, out string reason)
        {
            reason = "";
            if (!IsReady)
            {
                reason = _lastStatus;
                return true;
            }

            string modeReason;
            if (!IsModeEnabled(ModeName, out modeReason))
            {
                reason = modeReason;
                return true;
            }

            if (_config.UseAibuKissMode.Value && IsAibuMode(ModeName) &&
                (!IsAibuNativeStartReady || !IsAibuContinuationPatchReady))
            {
                reason = "dedicated Aibu kiss mode start/hold patch is not available: " + AibuReadinessDetails();
                return true;
            }

            UpdateFinishGate(Mathf.Max(0f, deltaTime));
            bool keepKissThroughFinish = _actionActive && _actionIsAutomatic &&
                IsFinishBehavior(FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss);
            if (_finishGatePhase != FinishGatePhase.Idle && !keepKissThroughFinish)
            {
                reason = "finish sequence " + _finishGatePhase.ToString().ToLowerInvariant() +
                    ": " + _finishGateName;
                return true;
            }

            object click = ReflectionAccess.GetMemberValue(_hFlag, "click");
            string clickName = ReflectionAccess.NameOf(click).ToLowerInvariant();

            if (!_actionActive)
            {
                if (clickName == "mouth" && _config.BlockExistingMouthAction.Value)
                {
                    reason = "an existing mouth action is already selected";
                    return true;
                }

                if (clickName != "none" && clickName != "0" && clickName != "mouth" && clickName != "-" &&
                    !IsFinishClickName(clickName))
                {
                    int activeIndex;
                    object activeItem;
                    bool replaceableAibu = IsAibuMode(ModeName) &&
                        _config.RestoreAibuContext.Value &&
                        TryGetActiveAibuItem(out activeIndex, out activeItem);
                    if (!replaceableAibu)
                    {
                        reason = "another H action is active: " + clickName;
                        return true;
                    }
                }
            }
            else if (clickName != "mouth" && clickName != "none" && clickName != "0" && clickName != "-" &&
                !IsFinishClickName(clickName))
            {
                reason = "another H action replaced the kiss: " + clickName;
                return true;
            }

            return false;
        }

        // Starts a plugin-owned action through the built-in game bridge.
        internal bool Start(bool automatic, out string reason)
        {
            reason = "";
            if (_actionActive)
            {
                reason = "already active";
                return true;
            }

            CancelRecovery("new kiss start");

            string unsafeReason;
            if (IsUnsafe(out unsafeReason))
            {
                reason = unsafeReason;
                return false;
            }

            _finishInterruptPending = false;
            _finishInterruptReason = "-";
            _keepKissFinishResumeGraceSeconds = 0f;
            if (_finishGatePhase == FinishGatePhase.Idle)
            {
                ReleaseRandomFinishBehavior("new AutoKiss start");
            }
            _actionIsAutomatic = automatic;
            _originalClickValue = ReflectionAccess.GetMemberValue(_hFlag, "click");
            CaptureAibuContext();

            int observedBefore = KissPatchGate.AddKissObservedCount;
            KissPatchGate.ForceKissAction = true;
            AibuProviderPatch.SetOwner(automatic ? _handCtrl : null);

            try
            {
                if (!SetClick(_mouthClickValue))
                {
                    throw new InvalidOperationException("failed to set HFlag.click=mouth");
                }

                bool nativeAibuStarted = false;
                string nativeAibuReason = "";
                if (IsAibuMode(ModeName) && _config.UseAibuKissMode.Value)
                {
                    AibuProviderPatch.SetNativeOwner(automatic ? _handCtrl : null);
                    nativeAibuStarted = TryStartNativeAibuKiss(out nativeAibuReason);
                    if (!nativeAibuStarted)
                    {
                        AibuProviderPatch.SetNativeOwner(null);
                    }
                    if (!nativeAibuStarted && IsAibuNativeStartReady)
                    {
                        throw new InvalidOperationException(nativeAibuReason);
                    }
                }
                if (!nativeAibuStarted)
                {
                    InvokeNoArgs(_addKissMethod, _hFlag);
                }
                bool addKissObserved = KissPatchGate.AddKissObservedCount > observedBefore;

                if (!nativeAibuStarted)
                {
                    InvokeNoArgs(_dragStartMethod, _hFlag);
                }

                _nativeAibuAction = nativeAibuStarted;
                _actionActive = true;
                UpdateAibuContinuationGate();
                _lastStatus = "kiss action active";
                _recoveryStatus = _aibuContext == null ? "not an aibu start" : "captured: " + _aibuContext.Summary;
                reason = nativeAibuStarted
                        ? nativeAibuReason
                        : addKissObserved
                            ? "game AddKiss/DragStart bridge invoked"
                            : "AutoKiss engine invoked without AddKiss observation";
                _log.LogInfo("AutoKiss started kiss action: " + reason +
                    " | mode=" + ModeName +
                    " | animation=" + AnimationName +
                    " | prior=" + AibuContextSummary);
                return true;
            }
            catch (Exception ex)
            {
                _actionActive = false;
                _actionIsAutomatic = false;
                _nativeAibuAction = false;
                KissPatchGate.ForceKissAction = false;
                KissPatchGate.SetAibuContinuation(null, false);
                ClearOwnedMouthClick();
                RestoreOriginalClickIfSafe();
                _aibuContext = null;
                reason = ex.GetType().Name + ": " + ex.Message;
                _lastStatus = "start failed: " + reason;
                _recoveryStatus = "start failed; no recovery scheduled";
                _log.LogWarning("AutoKiss could not start kiss action: " + reason);
                return false;
            }
            finally
            {
                if (!_actionActive)
                {
                    AibuProviderPatch.SetOwner(null);
                }
            }
        }

        // Maintains only the state required by the current finish policy.
        internal bool Maintain(out string reason)
        {
            reason = "";
            if (!_actionActive)
            {
                return true;
            }

            try
            {
                if (ShouldYieldToFinish)
                {
                    reason = "yielding to finish action: " + _finishInterruptReason;
                    return false;
                }

                string unsafeReason;
                if (IsUnsafe(out unsafeReason))
                {
                    reason = unsafeReason;
                    return false;
                }

                KissPatchGate.ForceKissAction = true;
                UpdateAibuContinuationGate();

                if (FinishActionOwnsInputWhileKissContinues)
                {
                    // Let HFlag.click, SetPlay, and the active H procedure remain owned by
                    // the game's finish sequence. IsKissAction stays forced true so the
                    // plugin-owned kiss state remains active,
                    // but mouth/DragStart are not rewritten while Finish owns the input.
                    _lastStatus = "finish action running while AutoKiss remains active";
                    return true;
                }

                // A real native Aibu action has its own drag state and held-input path.
                // Reissuing the generic click/DragStart resets native drag timing each update.
                if (_nativeAibuAction && ShouldUseAibuKissMode && HasNativeAibuKissAction())
                {
                    _lastStatus = "native Aibu hold active";
                    return true;
                }

                if (!SetClick(_mouthClickValue))
                {
                    reason = "lost HFlag.click";
                    return false;
                }

                InvokeNoArgs(_dragStartMethod, _hFlag);
                return true;
            }
            catch (Exception ex)
            {
                reason = "maintain failed: " + ex.GetType().Name + ": " + ex.Message;
                return false;
            }
        }

        // Releases plugin-owned kiss state and optionally schedules conservative Aibu restoration.
        internal void Stop(string reason, bool allowAibuRecovery)
        {
            try
            {
                bool wasActive = _actionActive || KissPatchGate.ForceKissAction;
                bool releaseNative = _nativeAibuAction && _actionIsAutomatic;
                KissPatchGate.ForceKissAction = false;
                KissPatchGate.SetAibuContinuation(null, false);
                _actionActive = false;
                _actionIsAutomatic = false;
                _nativeAibuAction = false;
                _finishInterruptPending = false;
                _keepKissFinishResumeGraceSeconds = 0f;

                if (!wasActive)
                {
                    if (!allowAibuRecovery && _recoveryPending)
                    {
                        CancelRecovery(reason);
                    }
                    return;
                }

                bool isAibu = IsAibuMode(ModeName);
                bool recoveryAllowed = allowAibuRecovery && isAibu &&
                    _config.RestoreAibuContext.Value && _aibuContext != null;

                bool nativeReleased = !releaseNative;
                try
                {
                    ClearOwnedMouthClick();
                    if (releaseNative)
                    {
                        nativeReleased = ReleaseNativeAibuAction();
                    }
                }
                catch (Exception ex)
                {
                    _log.LogWarning("AutoKiss stop cleanup failed: " + ex.Message);
                }
                finally
                {
                    AibuProviderPatch.SetNativeOwner(null);
                }
                recoveryAllowed = recoveryAllowed && nativeReleased;

                if (recoveryAllowed)
                {
                    _recoveryPending = true;
                    _recoveryDelaySeconds = Mathf.Max(0f, _config.AibuRestoreDelaySeconds.Value);
                    _recoveryStatus = "scheduled: " + _aibuContext.Summary;
                }
                else
                {
                    if (nativeReleased)
                    {
                        RestoreOriginalClickIfSafe();
                    }
                    _originalClickValue = null;
                    if (_aibuContext != null)
                    {
                        _recoveryStatus = "aibu recovery skipped: " + reason;
                    }
                    _aibuContext = null;
                    _recoveryPending = false;
                }

                _lastStatus = "stopped: " + reason;
                _log.LogInfo("AutoKiss stopped kiss action: " + reason +
                    " | recovery=" + (recoveryAllowed ? "scheduled" : "not scheduled"));
            }
            finally
            {
                if (!_recoveryPending)
                {
                    AibuProviderPatch.SetOwner(null);
                }
            }
        }

        internal void StopForFinish(string reason)
        {
            try
            {
                bool wasActive = _actionActive || KissPatchGate.ForceKissAction;
                KissPatchGate.ForceKissAction = false;
                KissPatchGate.SetAibuContinuation(null, false);
                _actionActive = false;
                _actionIsAutomatic = false;
                _nativeAibuAction = false;
                _finishInterruptPending = false;
                _keepKissFinishResumeGraceSeconds = 0f;

                try
                {
                    // Only remove a mouth click still owned by AutoKiss. A finish click
                    // such as inside/outside/orgW must be left untouched for the game.
                    ClearOwnedMouthClick();
                }
                catch (Exception ex)
                {
                    _log.LogWarning("AutoKiss finish takeover cleanup failed: " + ex.Message);
                }

                _recoveryPending = false;
                _recoveryDelaySeconds = 0f;
                _aibuContext = null;
                _originalClickValue = null;
                _recoveryStatus = "skipped for finish takeover";
                _lastStatus = "stopped for finish action: " + reason;

                if (wasActive)
                {
                    _log.LogInfo("AutoKiss released AutoKiss for finish action: " + reason);
                }
            }
            finally
            {
                AibuProviderPatch.SetOwner(null);
            }
        }

        internal void CancelRecovery(string reason)
        {
            if (_recoveryPending || _aibuContext != null)
            {
                _recoveryStatus = "cancelled: " + reason;
            }
            _recoveryPending = false;
            _recoveryDelaySeconds = 0f;
            _aibuContext = null;
            _originalClickValue = null;
            if (!_actionActive)
            {
                AibuProviderPatch.SetOwner(null);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Stop("plugin disposed", false);
            CancelRecovery("plugin disposed");
            KissPatchGate.SetAibuContinuation(null, false);
            _disposed = true;
            if (ReferenceEquals(FinishAnimationPatchGate.Observer, this))
            {
                FinishAnimationPatchGate.Observer = null;
            }
            AibuProviderPatch.SetOwner(null);
            try { _harmony.UnpatchSelf(); }
            catch { }
        }

        // Reflection bindings are resolved once per context revision. Missing members degrade the
        // available bridge path instead of creating a hard game-version dependency.
        private void BindMembers()
        {
            _isKissActionMethod = ReflectionAccess.FindMethod(_handCtrlType, "IsKissAction", 0);
            _kissActionMethod = ReflectionAccess.FindMethod(_handCtrlType, "KissAction", 0);
            _dragActionMethod = ReflectionAccess.FindMethod(_handCtrlType, "DragAction", 0);
            _onCollisionMethod = ReflectionAccess.FindMethod(_handCtrlType, "OnCollision", 0);
            _addKissMethod = ReflectionAccess.FindMethod(_hFlagType, "AddKiss", 0);
            _dragStartMethod = ReflectionAccess.FindMethod(_hFlagType, "DragStart", 0);
            _isKissMethodIdentity = MethodIdentity(_isKissActionMethod);
            _kissActionMethodIdentity = MethodIdentity(_kissActionMethod);
            _dragActionMethodIdentity = MethodIdentity(_dragActionMethod);
            _onCollisionMethodIdentity = MethodIdentity(_onCollisionMethod);
            _addKissMethodIdentity = MethodIdentity(_addKissMethod);
            _animatorRestartMethod = FindFirstMethod(_handCtrlType,
                new string[] { "AnimatrotRestrart", "AnimatorRestart", "AnimatorRestrart" },
                new int[] { 1, 0 });

            _activeHProc = ResolveActiveHProc();
            _finishAnimator = ResolveFinishAnimator();

            _mouthClickValue = null;
            _mouthTouchValue = null;
            _noneClickValue = null;
            _noneFinishValue = null;
            Type clickType = ReflectionAccess.GetMemberType(_hFlagType, "click");
            if (clickType != null && clickType.IsEnum)
            {
                _mouthClickValue = ReflectionAccess.FindEnumValue(clickType, "mouth");
                _noneClickValue = ReflectionAccess.FindEnumValue(clickType, "none");
            }

            Type touchType = ReflectionAccess.GetMemberType(_handCtrlType, "selectKindTouch");
            if (touchType != null && touchType.IsEnum)
            {
                _mouthTouchValue = ReflectionAccess.FindEnumValue(touchType, "mouth");
            }

            Type finishType = ReflectionAccess.GetMemberType(_hFlagType, "finish");
            if (finishType != null && finishType.IsEnum)
            {
                _noneFinishValue = ReflectionAccess.FindEnumValue(finishType, "none");
            }
        }

        // Harmony patches are narrowly scoped to kiss-state observation and finish SetPlay calls.

        private void PatchMethods()
        {
            if (!_aibuProviderPatchAttempted)
            {
                _aibuProviderPatchAttempted = true;
                AibuProviderPatch.TryPatch(_harmony, _log);
            }

            if (_isKissActionMethod != null)
            {
                string identity = _isKissMethodIdentity;
                if (!String.Equals(identity, _patchedIsKissIdentity, StringComparison.Ordinal))
                {
                    HarmonyMethod prefix = new HarmonyMethod(typeof(KissPatchGate), "IsKissActionPrefix");
                    _harmony.Patch(_isKissActionMethod, prefix, null, null, null, null);
                    _patchedIsKissIdentity = identity;
                }
            }

            if (_dragActionMethod != null)
            {
                string identity = _dragActionMethodIdentity;
                if (!String.Equals(identity, _patchedDragActionIdentity, StringComparison.Ordinal))
                {
                    try
                    {
                        HarmonyMethod transpiler = new HarmonyMethod(typeof(KissPatchGate), "DragActionTranspiler");
                        transpiler.priority = HarmonyLib.Priority.First;
                        _harmony.Patch(_dragActionMethod, null, null, transpiler, null, null);
                        _patchedDragActionIdentity = identity;
                    }
                    catch (Exception ex)
                    {
                        _patchedDragActionIdentity = "";
                        _log.LogWarning("AutoKiss could not patch Aibu DragAction continuation path: " + ex.Message);
                    }
                }
            }

            if (_kissActionMethod != null)
            {
                string identity = _kissActionMethodIdentity;
                if (!String.Equals(identity, _patchedKissActionIdentity, StringComparison.Ordinal))
                {
                    try
                    {
                        HarmonyMethod transpiler = new HarmonyMethod(typeof(KissPatchGate), "KissActionTranspiler");
                        transpiler.priority = HarmonyLib.Priority.First;
                        _harmony.Patch(_kissActionMethod, null, null, transpiler, null, null);
                        _patchedKissActionIdentity = identity;
                    }
                    catch (Exception ex)
                    {
                        _patchedKissActionIdentity = "";
                        _log.LogWarning("AutoKiss could not patch optional Aibu KissAction fallback path: " + ex.Message);
                    }
                }
            }

            if (_onCollisionMethod != null)
            {
                string identity = _onCollisionMethodIdentity;
                if (!String.Equals(identity, _patchedOnCollisionIdentity, StringComparison.Ordinal))
                {
                    try
                    {
                        HarmonyMethod transpiler = new HarmonyMethod(typeof(KissPatchGate), "OnCollisionTranspiler");
                        _harmony.Patch(_onCollisionMethod, null, null, transpiler, null, null);
                        _patchedOnCollisionIdentity = identity;
                    }
                    catch (Exception ex)
                    {
                        _patchedOnCollisionIdentity = "";
                        _log.LogWarning("AutoKiss could not patch native Aibu mouth-start path: " + ex.Message);
                    }
                }
            }

            if (_addKissMethod != null)
            {
                string identity = _addKissMethodIdentity;
                if (!String.Equals(identity, _patchedAddKissIdentity, StringComparison.Ordinal))
                {
                    HarmonyMethod postfix = new HarmonyMethod(typeof(KissPatchGate), "AddKissPostfix");
                    _harmony.Patch(_addKissMethod, null, postfix, null, null, null);
                    _patchedAddKissIdentity = identity;
                }
            }

            FinishAnimationPatchGate.Observer = this;
            PatchSetPlayMethods();
        }

        internal bool ShouldRunSetPlay(object instance, string nextAnimation)
        {
            if (_disposed || !_actionActive || !_actionIsAutomatic || String.IsNullOrEmpty(nextAnimation) ||
                (!IsPreFinishAnimation(nextAnimation) && !IsFinishAnimation(nextAnimation)))
            {
                return true;
            }

            string signal = "SetPlay(" + nextAnimation + ")";
            FinishDuringAutoKissBehavior behavior = ResolveFinishBehaviorForIntent(nextAnimation, signal);
            if (behavior == FinishDuringAutoKissBehavior.SuppressFinishAndKeepKiss)
            {
                SuppressFinishIntent(nextAnimation, signal);
                return false;
            }

            if (behavior == FinishDuringAutoKissBehavior.AllowFinishAndStopKiss)
            {
                RequestFinishTakeover(nextAnimation, signal);
            }
            else if (behavior == FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss)
            {
                // Mark the Finish input as game-owned before the original method runs.
                // Otherwise the next AutoKiss maintenance tick could restore
                // click=mouth between OLoop and the actual Finish transition.
                if (IsFinishAnimation(nextAnimation))
                {
                    BeginFinishPlaying(nextAnimation, signal);
                }
                else if (_finishGatePhase == FinishGatePhase.Idle)
                {
                    BeginFinishRequested(nextAnimation, signal);
                }
                _lastStatus = "finish SetPlay accepted while AutoKiss remains active: " + nextAnimation;
            }

            // AllowFinishAndKeepKiss deliberately lets the original SetPlay call run
            // without releasing AutoKiss. The tracker temporarily yields HFlag.click
            // ownership to Finish while keeping IsKissAction active.
            return true;
        }

        internal void OnSetPlayObserved(object instance, string nextAnimation)
        {
            if (_disposed || String.IsNullOrEmpty(nextAnimation))
            {
                return;
            }

            _lastSetPlayName = nextAnimation;
            string signal = "SetPlay(" + nextAnimation + ")";

            FinishDuringAutoKissBehavior observedBehavior = EffectiveFinishBehavior;
            if (_actionActive && _actionIsAutomatic &&
                (IsPreFinishAnimation(nextAnimation) || IsFinishAnimation(nextAnimation)))
            {
                observedBehavior = ResolveFinishBehaviorForIntent(nextAnimation, signal);
                if (observedBehavior == FinishDuringAutoKissBehavior.SuppressFinishAndKeepKiss)
                {
                    SuppressFinishIntent(nextAnimation, signal);
                    return;
                }
            }

            if (IsPreFinishAnimation(nextAnimation))
            {
                _finishSawPreFinish = true;
                if (_actionActive && _actionIsAutomatic &&
                    observedBehavior == FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss &&
                    _finishGatePhase == FinishGatePhase.Idle)
                {
                    BeginFinishRequested(nextAnimation, signal);
                }
                return;
            }

            if (IsFinishAnimation(nextAnimation))
            {
                if (_finishGatePhase != FinishGatePhase.Idle || HasUnconsumedFinishSignal())
                {
                    BeginFinishPlaying(nextAnimation, signal);
                }
                return;
            }

            if (_finishGatePhase == FinishGatePhase.Playing ||
                (_finishGatePhase == FinishGatePhase.Requested && _finishSawPreFinish))
            {
                BeginFinishReturning(signal);
            }
        }

        private void PatchSetPlayMethods()
        {
            List<MethodInfo> methods = FindSetPlayMethods();
            for (int i = 0; i < methods.Count; i++)
            {
                MethodInfo method = methods[i];
                string identity = MethodIdentity(method);
                if (String.IsNullOrEmpty(identity) || _patchedSetPlayIdentities.Contains(identity))
                {
                    continue;
                }

                try
                {
                    HarmonyMethod prefix = new HarmonyMethod(typeof(FinishAnimationPatchGate), "SetPlayPrefix");
                    HarmonyMethod postfix = new HarmonyMethod(typeof(FinishAnimationPatchGate), "SetPlayPostfix");
                    _harmony.Patch(method, prefix, postfix, null, null, null);
                    _patchedSetPlayIdentities.Add(identity);
                    _log.LogInfo("AutoKiss patched finish animation event source: " +
                        method.DeclaringType.FullName + "." + MethodLabel(method));
                }
                catch (Exception ex)
                {
                    _log.LogWarning("AutoKiss could not patch finish animation event source " +
                        method.DeclaringType.FullName + "." + MethodLabel(method) + ": " + ex.Message);
                }
            }
        }

        private List<MethodInfo> FindSetPlayMethods()
        {
            List<MethodInfo> result = new List<MethodInfo>();
            HashSet<string> identities = new HashSet<string>();
            IList procedures = ReflectionAccess.GetMemberValue(_hSceneProc, "lstProc", "procedures", "procs") as IList;

            if (procedures != null)
            {
                for (int i = 0; i < procedures.Count; i++)
                {
                    AddSetPlayMethods(result, identities, procedures[i] == null ? null : procedures[i].GetType());
                }
            }

            AddSetPlayMethods(result, identities, _activeHProc == null ? null : _activeHProc.GetType());
            return result;
        }

        private static void AddSetPlayMethods(List<MethodInfo> result, HashSet<string> identities, Type type)
        {
            if (type == null)
            {
                return;
            }

            MethodInfo[] methods;
            try
            {
                methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }
            catch
            {
                return;
            }

            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                if (!String.Equals(method.Name, "SetPlay", StringComparison.Ordinal))
                {
                    continue;
                }

                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length == 0 || parameters[0].ParameterType != typeof(string))
                {
                    continue;
                }

                string identity = MethodIdentity(method);
                if (identities.Add(identity))
                {
                    result.Add(method);
                }
            }
        }

        private object ResolveActiveHProc()
        {
            IList procedures = ReflectionAccess.GetMemberValue(_hSceneProc, "lstProc", "procedures", "procs") as IList;
            string mode = ModeName.ToLowerInvariant();
            object fallback = null;

            if (procedures != null)
            {
                for (int i = 0; i < procedures.Count; i++)
                {
                    object procedure = procedures[i];
                    if (!IsObjectAlive(procedure))
                    {
                        continue;
                    }

                    if (fallback == null)
                    {
                        fallback = procedure;
                    }

                    string typeName = procedure.GetType().Name.ToLowerInvariant();
                    if ((mode == "aibu" && typeName == "haibu") ||
                        (mode.StartsWith("houshi", StringComparison.Ordinal) && typeName.Contains("houshi")) ||
                        (mode.StartsWith("sonyu", StringComparison.Ordinal) && typeName.Contains("sonyu")))
                    {
                        return procedure;
                    }
                }
            }

            return fallback;
        }

        private Animator ResolveFinishAnimator()
        {
            IList females = ReflectionAccess.GetMemberValue(_hSceneProc, "lstFemale", "females") as IList;
            object female = null;
            if (females != null && females.Count > 0)
            {
                int index = ResolveMainFemaleIndex(females.Count);
                female = GetIndexedValue(females, index) ?? GetIndexedValue(females, 0);
            }

            Animator animator = ReflectionAccess.GetMemberValue(female, "animBody", "bodyAnimator") as Animator;
            if (animator != null)
            {
                return animator;
            }

            // Do not fall back to a scene-wide ChaControl search here. ResolveFinishAnimator is
            // consulted by the per-frame finish tracker; a global MonoBehaviour allocation on a
            // missing animator can otherwise create periodic GC stalls. HFlag/SetPlay/rePlay still
            // provide finish signals when the HSceneProc female list does not expose an Animator.
            return null;
        }

        private int ResolveMainFemaleIndex(int count)
        {
            if (count <= 1)
            {
                return 0;
            }

            string mode = ModeName.ToLowerInvariant();
            if (!mode.Contains("3p"))
            {
                return 0;
            }

            object info = ReflectionAccess.GetMemberValue(_hFlag, "nowAnimationInfo", "animationInfo");
            int animationId = ReadIntMember(info, 0, "id", "ID");
            int index = animationId % count;
            return index < 0 ? 0 : index;
        }

        // Capture the exact Aibu item before taking mouth-action ownership. Restoration later checks
        // context identity and object liveness instead of guessing a replacement item.
        private void CaptureAibuContext()
        {
            _aibuContext = null;
            if (!IsAibuMode(ModeName) || !_config.RestoreAibuContext.Value)
            {
                return;
            }

            CapturedAibuContext captured = new CapturedAibuContext();
            captured.ContextIdentity = _boundContextIdentity;
            captured.ModeName = ModeName;
            captured.AnimationName = AnimationName;
            int activeIndex;
            object activeItem;
            if (TryGetActiveAibuItem(out activeIndex, out activeItem))
            {
                captured.ActionUseItem = activeIndex;
                captured.UseItem = activeItem;
                captured.HadActiveItem = true;
            }

            // Be conservative: only the index explicitly selected by HandCtrl is considered
            // active. Picking the first non-null useItems entry can restart an unrelated hand.
            captured.UseItemIdentity = ObjectIdentity(captured.UseItem);
            _aibuContext = captured;
        }

        private void RestoreAibuContext()
        {
            _recoveryPending = false;
            _recoveryDelaySeconds = 0f;

            CapturedAibuContext captured = _aibuContext;
            if (captured == null)
            {
                _recoveryStatus = "nothing to restore";
                return;
            }

            if (!String.Equals(captured.ContextIdentity, _boundContextIdentity, StringComparison.Ordinal) ||
                _handCtrl == null || _hFlag == null)
            {
                _recoveryStatus = "restore cancelled: H-scene context changed";
                _aibuContext = null;
                _originalClickValue = null;
                return;
            }

            string currentMode = ModeName;
            string currentAnimation = AnimationName;
            if (!IsAibuMode(currentMode) ||
                (!IsUnknownName(captured.AnimationName) && !IsUnknownName(currentAnimation) &&
                 !String.Equals(captured.AnimationName, currentAnimation, StringComparison.Ordinal)))
            {
                _recoveryStatus = "restore cancelled: mode/position changed";
                _aibuContext = null;
                _originalClickValue = null;
                return;
            }

            try
            {
                string currentClick = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_hFlag, "click")).ToLowerInvariant();
                if (currentClick != "none" && currentClick != "0" && currentClick != "mouth" && currentClick != "-")
                {
                    _recoveryStatus = "restore skipped: another H action is active (" + currentClick + ")";
                    _aibuContext = null;
                    _originalClickValue = null;
                    return;
                }

                if (!captured.HadActiveItem)
                {
                    RestoreOriginalClickIfSafe();
                    _recoveryStatus = "restored aibu idle state";
                    _aibuContext = null;
                    _originalClickValue = null;
                    return;
                }

                object useItems = ReflectionAccess.GetMemberValue(_handCtrl, "useItems");
                object currentItem = GetIndexedValue(useItems, captured.ActionUseItem);
                if (!IsObjectAlive(captured.UseItem) || !ReferenceEquals(currentItem, captured.UseItem))
                {
                    _recoveryStatus = "restore skipped: previous caress item no longer exists";
                    _aibuContext = null;
                    _originalClickValue = null;
                    return;
                }

                if (!ReflectionAccess.SetMemberValue(_handCtrl, captured.ActionUseItem, "actionUseItem"))
                {
                    _recoveryStatus = "partial restore: could not restore actionUseItem";
                    _aibuContext = null;
                    _originalClickValue = null;
                    return;
                }

                RestoreOriginalClickIfSafe();

                bool restarted = false;
                if (_config.RestartAibuItem.Value && _animatorRestartMethod != null)
                {
                    restarted = InvokeIndexOrNoArgs(_animatorRestartMethod, _handCtrl, captured.ActionUseItem);
                }

                _recoveryStatus = restarted
                    ? "restored and restarted " + captured.Summary
                    : "restored " + captured.Summary + (_animatorRestartMethod == null ? " (restart method unavailable)" : " (restart call failed)");
                _log.LogInfo("AutoKiss aibu recovery: " + _recoveryStatus);
            }
            catch (Exception ex)
            {
                _recoveryStatus = "restore failed: " + ex.GetType().Name + ": " + ex.Message;
                _log.LogWarning("AutoKiss aibu recovery failed: " + ex);
            }
            finally
            {
                _aibuContext = null;
                _originalClickValue = null;
            }
        }

        private void RestoreOriginalClickIfSafe()
        {
            if (_hFlag == null)
            {
                return;
            }

            object restore = _originalClickValue ?? _noneClickValue;
            string current = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_hFlag, "click")).ToLowerInvariant();
            if (current == "mouth" || current == "none" || current == "0" || current == "-")
            {
                SetClick(restore);
            }
        }

        private void ClearOwnedMouthClick()
        {
            if (_hFlag == null)
            {
                return;
            }

            string current = ReflectionAccess.NameOf(
                ReflectionAccess.GetMemberValue(_hFlag, "click")).ToLowerInvariant();
            if (current == "mouth")
            {
                SetClick(_noneClickValue);
            }
        }

        private bool SetClick(object value)
        {
            if (_hFlag == null || value == null)
            {
                return false;
            }

            return ReflectionAccess.SetMemberValue(_hFlag, value, "click");
        }

        private static void InvokeNoArgs(MethodInfo method, object target)
        {
            if (method == null)
            {
                return;
            }

            method.Invoke(method.IsStatic ? null : target, null);
        }

        private static bool InvokeIndexOrNoArgs(MethodInfo method, object target, int index)
        {
            if (method == null)
            {
                return false;
            }

            ParameterInfo[] parameters = method.GetParameters();
            object[] args;
            if (parameters.Length == 0)
            {
                args = null;
            }
            else if (parameters.Length == 1)
            {
                Type parameterType = parameters[0].ParameterType;
                object value;
                try
                {
                    value = parameterType.IsEnum
                        ? Enum.ToObject(parameterType, index)
                        : Convert.ChangeType(index, parameterType);
                }
                catch
                {
                    return false;
                }
                args = new object[] { value };
            }
            else
            {
                return false;
            }

            try
            {
                method.Invoke(method.IsStatic ? null : target, args);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private bool IsBoundContextCurrent()
        {
            if (_disposed || !IsObjectAlive(_handCtrl) || !IsObjectAlive(_hFlag))
            {
                return false;
            }

            Component handComponent = _handCtrl as Component;
            if (handComponent != null && !RuntimeUtil.IsAliveAndActive(handComponent))
            {
                return false;
            }

            object currentFlag = ReflectionAccess.GetMemberValue(_handCtrl, "flags", "flag", "hFlag");
            if (!IsHFlag(currentFlag) || !ReferenceEquals(currentFlag, _hFlag))
            {
                return false;
            }

            Component procComponent = _hSceneProc as Component;
            if (procComponent != null && !RuntimeUtil.IsAliveAndActive(procComponent))
            {
                return false;
            }

            return true;
        }

        // Resolve all bridge context objects in one MonoBehaviour pass. Older code performed
        // separate full-array scans for HandCtrl, HFlag, and HSceneProc on every refresh.
        private static void FindActiveContext(out object handCtrl, out object hFlag, out object hSceneProc)
        {
            handCtrl = null;
            hFlag = null;
            hSceneProc = null;

            MonoBehaviour[] behaviours;
            try { behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>(); }
            catch { return; }

            object handFallback = null;
            object directHFlag = null;
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (!RuntimeUtil.IsAliveAndActive(behaviour))
                {
                    continue;
                }

                string typeName;
                try { typeName = behaviour.GetType().Name; }
                catch { continue; }

                if (String.Equals(typeName, "HSceneProc", StringComparison.Ordinal) && hSceneProc == null)
                {
                    hSceneProc = behaviour;
                    continue;
                }

                if (String.Equals(typeName, "HFlag", StringComparison.Ordinal) && directHFlag == null)
                {
                    directHFlag = behaviour;
                    continue;
                }

                if (!String.Equals(typeName, "HandCtrl", StringComparison.Ordinal))
                {
                    continue;
                }

                if (handFallback == null)
                {
                    handFallback = behaviour;
                }

                object flags = ReflectionAccess.GetMemberValue(behaviour, "flags", "flag", "hFlag");
                if (handCtrl == null && IsHFlag(flags))
                {
                    handCtrl = behaviour;
                    hFlag = flags;
                }
            }

            // Multi-female H scenes can expose both hand and hand1. Prefer HSceneProc.hand
            // explicitly so the game-side kiss action and AlwaysKiss's logical primary female
            // remain on the same main-partner path. Fall back to the discovered HandCtrl only
            // when the HSceneProc field is unavailable on a game/version variant.
            if (hSceneProc != null)
            {
                object primaryHand = ReflectionAccess.GetMemberValue(hSceneProc, "hand", "handCtrl");
                if (primaryHand != null && String.Equals(primaryHand.GetType().Name, "HandCtrl", StringComparison.Ordinal))
                {
                    object primaryFlag = ReflectionAccess.GetMemberValue(primaryHand, "flags", "flag", "hFlag");
                    if (IsHFlag(primaryFlag))
                    {
                        handCtrl = primaryHand;
                        hFlag = primaryFlag;
                    }
                }
            }

            if (handCtrl == null)
            {
                handCtrl = handFallback;
            }

            if (hFlag == null && handCtrl != null)
            {
                object fromHand = ReflectionAccess.GetMemberValue(handCtrl, "flags", "flag", "hFlag");
                if (IsHFlag(fromHand))
                {
                    hFlag = fromHand;
                }
            }

            if (hFlag == null)
            {
                hFlag = directHFlag;
            }
        }

        private static bool IsHFlag(object value)
        {
            return IsObjectAlive(value) &&
                String.Equals(value.GetType().Name, "HFlag", StringComparison.Ordinal);
        }

        private static MethodInfo FindFirstMethod(Type type, string[] names, int[] parameterCounts)
        {
            if (type == null)
            {
                return null;
            }

            for (int n = 0; n < names.Length; n++)
            {
                for (int p = 0; p < parameterCounts.Length; p++)
                {
                    MethodInfo method = ReflectionAccess.FindMethod(type, names[n], parameterCounts[p]);
                    if (method != null)
                    {
                        return method;
                    }
                }
            }
            return null;
        }


        private bool TryGetActiveAibuItem(out int index, out object item)
        {
            index = ReadIntMember(_handCtrl, -1, "actionUseItem");
            item = null;
            if (index < 0)
            {
                return false;
            }

            object useItems = ReflectionAccess.GetMemberValue(_handCtrl, "useItems");
            item = GetIndexedValue(useItems, index);
            return IsObjectAlive(item);
        }

        private static int ReadIntMember(object target, int fallback, params string[] names)
        {
            object value = ReflectionAccess.GetMemberValue(target, names);
            if (value == null)
            {
                return fallback;
            }

            try { return Convert.ToInt32(value); }
            catch { return fallback; }
        }

        private static object GetIndexedValue(object collection, int index)
        {
            if (collection == null || index < 0)
            {
                return null;
            }

            Array array = collection as Array;
            if (array != null)
            {
                try { return index < array.Length ? array.GetValue(index) : null; }
                catch { return null; }
            }

            IList list = collection as IList;
            if (list != null)
            {
                try { return index < list.Count ? list[index] : null; }
                catch { return null; }
            }

            return null;
        }

        private static bool IsObjectAlive(object value)
        {
            if (value == null)
            {
                return false;
            }

            UnityEngine.Object unityObject = value as UnityEngine.Object;
            if (!ReferenceEquals(unityObject, null))
            {
                // Unity overloads ==/!= so a destroyed native object compares equal to null even
                // though the managed wrapper still exists. ReferenceEquals distinguishes the wrapper.
                try { return unityObject != null; }
                catch { return false; }
            }

            return true;
        }

        private static string BuildContextIdentity(object handCtrl, object hFlag)
        {
            string hand = ObjectIdentity(handCtrl);
            string flag = ObjectIdentity(hFlag);
            return hand + " | " + flag;
        }

        private static string ObjectIdentity(object value)
        {
            if (value == null)
            {
                return "-";
            }

            UnityEngine.Object unityObject = value as UnityEngine.Object;
            if (unityObject != null)
            {
                try { return value.GetType().FullName + "#" + unityObject.GetInstanceID(); }
                catch { }
            }

            return value.GetType().FullName + "#" + value.GetHashCode();
        }

        private static string MethodIdentity(MethodInfo method)
        {
            if (method == null)
            {
                return "";
            }

            try { return method.Module.ModuleVersionId + ":" + method.MetadataToken; }
            catch { return method.DeclaringType.FullName + "." + method.Name; }
        }

        private static string MethodLabel(MethodInfo method)
        {
            if (method == null)
            {
                return "-";
            }
            return method.Name + "(" + method.GetParameters().Length + ")";
        }


        private bool TryStartNativeAibuKiss(out string reason)
        {
            reason = "";
            if (!IsAibuMode(ModeName))
            {
                reason = "not native Aibu";
                return false;
            }
            if (!IsAibuNativeStartReady)
            {
                reason = "native Aibu start path unavailable";
                return false;
            }
            if (!ReflectionAccess.SetMemberValue(_handCtrl, _mouthTouchValue, "selectKindTouch"))
            {
                reason = "failed to select native Aibu mouth target";
                return false;
            }

            try
            {
                KissPatchGate.BeginNativeAibuStart(_handCtrl);
                InvokeNoArgs(_onCollisionMethod, _handCtrl);
            }
            finally
            {
                KissPatchGate.EndNativeAibuStart();
            }

            if (!HasNativeAibuKissAction())
            {
                reason = "native Aibu mouth action was not accepted by the game";
                return false;
            }

            reason = "native HandCtrl.OnCollision mouth action started";
            return true;
        }

        private bool ReleaseNativeAibuAction()
        {
            if (!IsBoundContextCurrent() || !IsAibuMode(ModeName) || _dragActionMethod == null)
            {
                _log.LogInfo("AutoKiss native release: skipped (context changed or unavailable).");
                return false;
            }
            if (!HasNativeAibuKissAction())
            {
                bool completed = IsNativeAibuReleaseComplete();
                _log.LogInfo(completed ? "AutoKiss native release: already completed by game." :
                    "AutoKiss native release: unconfirmed (drag state remains active or unavailable).");
                return completed;
            }
            object rawKiss = ReflectionAccess.GetMemberValue(_handCtrl, "isKiss");
            string action = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_handCtrl, "action"));
            string ctrl = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_handCtrl, "ctrl"));
            if (!(rawKiss is bool && (bool)rawKiss) ||
                !String.Equals(action, "action", StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(ctrl, "drag", StringComparison.OrdinalIgnoreCase) ||
                !IsAibuContinuationPatchReady)
            {
                _log.LogWarning("AutoKiss native release: skipped (native drag ownership unconfirmed).");
                return false;
            }
            string click = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_hFlag, "click")).ToLowerInvariant();
            if (Input.GetMouseButton(0) || (click != "none" && click != "0" && click != "mouth" && click != "-"))
            {
                _log.LogInfo("AutoKiss native release: deferred to existing game input.");
                return false;
            }
            // The normal native release branch restores camera and action state. Only this
            // explicit call ignores a provider's simulated hold; physical input is preserved.
            try
            {
                KissPatchGate.BeginNativeAibuRelease(_handCtrl);
                InvokeNoArgs(_dragActionMethod, _handCtrl);
            }
            finally
            {
                KissPatchGate.EndNativeAibuRelease();
            }
            bool released = IsNativeAibuReleaseComplete();
            if (released)
            {
                _log.LogInfo("AutoKiss native release: completed.");
            }
            else
            {
                _log.LogWarning("AutoKiss native release: unconfirmed; captured context will not be restored.");
            }
            return released;
        }

        private bool IsNativeAibuReleaseComplete()
        {
            object rawDrag = ReflectionAccess.GetMemberValue(_hFlag, "drag");
            return !HasNativeAibuKissAction() && rawDrag is bool && !(bool)rawDrag;
        }

        private bool HasNativeAibuKissAction()
        {
            object rawKiss = ReflectionAccess.GetMemberValue(_handCtrl, "isKiss");
            bool nativeKiss = rawKiss is bool && (bool)rawKiss;
            object rawAction = ReflectionAccess.GetMemberValue(_handCtrl, "action");
            bool actionOwned = String.Equals(ReflectionAccess.NameOf(rawAction), "action", StringComparison.OrdinalIgnoreCase);
            return nativeKiss || actionOwned;
        }

        private string AibuReadinessDetails()
        {
            return "OnCollision=" + MethodLabel(_onCollisionMethod) +
                ", mouthEnum=" + (_mouthTouchValue != null ? "ready" : "missing") +
                ", startPatched=" + (_onCollisionMethod != null && String.Equals(_patchedOnCollisionIdentity, _onCollisionMethodIdentity, StringComparison.Ordinal)) +
                ", startCalls=" + KissPatchGate.OnCollisionMouseDownReplacementCount +
                ", DragAction=" + MethodLabel(_dragActionMethod) +
                ", holdPatched=" + (_dragActionMethod != null && String.Equals(_patchedDragActionIdentity, _dragActionMethodIdentity, StringComparison.Ordinal)) +
                ", holdCalls=" + KissPatchGate.DragActionHeldInputCount;
        }

        private bool IsAibuNativeStartReady
        {
            get
            {
                return _onCollisionMethod != null && _mouthTouchValue != null &&
                    KissPatchGate.OnCollisionMouseDownReplacementCount > 0 &&
                    String.Equals(_patchedOnCollisionIdentity, _onCollisionMethodIdentity, StringComparison.Ordinal);
            }
        }

        private bool IsAibuContinuationPatchReady
        {
            get
            {
                // Native mouth actions use ctrl=drag in KK/KKS. DragAction is therefore the
                // required hold path; KissAction remains patched only as a compatibility fallback.
                return _dragActionMethod != null && KissPatchGate.DragActionHeldInputCount > 0 &&
                    String.Equals(_patchedDragActionIdentity, _dragActionMethodIdentity, StringComparison.Ordinal);
            }
        }

        private bool ShouldUseAibuKissMode
        {
            get
            {
                return _actionActive && _actionIsAutomatic && _config.UseAibuKissMode.Value &&
                    _nativeAibuAction && IsAibuMode(ModeName) && IsAibuContinuationPatchReady &&
                    !FinishActionOwnsInputWhileKissContinues;
            }
        }

        private void UpdateAibuContinuationGate()
        {
            KissPatchGate.SetAibuContinuation(_handCtrl, ShouldUseAibuKissMode);
        }

        private bool IsModeEnabled(string modeName, out string reason)
        {
            reason = "";
            if (String.IsNullOrEmpty(modeName) || modeName == "-")
            {
                reason = "H mode not resolved";
                return false;
            }

            string lower = modeName.ToLowerInvariant();
            if (lower == "aibu")
            {
                if (_config.EnableInAibu.Value)
                {
                    return true;
                }

                reason = "Aibu mode disabled by setting";
                return false;
            }

            if (lower.StartsWith("houshi", StringComparison.Ordinal))
            {
                if (_config.EnableInHoushi.Value)
                {
                    return true;
                }

                reason = "Houshi mode disabled by setting";
                return false;
            }

            if (lower.StartsWith("sonyu", StringComparison.Ordinal))
            {
                if (_config.EnableInSonyu.Value)
                {
                    return true;
                }

                reason = "Sonyu mode disabled by setting";
                return false;
            }

            reason = "unsupported H mode: " + modeName;
            return false;
        }

        private static bool IsAibuMode(string modeName)
        {
            return !String.IsNullOrEmpty(modeName) &&
                String.Equals(modeName, "aibu", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsUnknownName(string value)
        {
            return String.IsNullOrEmpty(value) || value == "-" || value == "<unreadable>";
        }


        // The finish gate is animation-driven. HFlag.finish is treated as an edge signal because
        // game values may remain sticky after the visible finish sequence has ended.
        private void UpdateFinishGate(float deltaTime)
        {
            float step = Mathf.Max(0f, deltaTime);
            if (_hFlag == null)
            {
                return;
            }

            if (!IsObjectAlive(_activeHProc))
            {
                _activeHProc = ResolveActiveHProc();
            }
            if (_finishAnimator == null && _finishAnimatorRetrySeconds <= 0f)
            {
                _finishAnimator = ResolveFinishAnimator();
                _finishAnimatorRetrySeconds = _finishAnimator == null ? 1.0f : 0f;
            }

            string rawFinish = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_hFlag, "finish"));
            string clickName = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_hFlag, "click")).ToLowerInvariant();
            string stateName = CurrentAnimationStateName;
            int replay = ReadReplayValue();

            bool rawEdge = !IsNoneLike(rawFinish) &&
                (IsNoneLike(_lastRawFinishName) ||
                 !String.Equals(rawFinish, _lastRawFinishName, StringComparison.OrdinalIgnoreCase));
            bool clickEdge = IsFinishClickName(clickName) &&
                !String.Equals(clickName, _lastClickName, StringComparison.OrdinalIgnoreCase);
            bool preFinish = IsPreFinishAnimation(stateName);
            bool finishAnimation = IsFinishAnimation(stateName);
            bool replayActive = IsHoushiMode(ModeName) && replay != 0;
            bool finishIntent = rawEdge || clickEdge || preFinish || finishAnimation || replayActive;

            if (!finishIntent && _finishGatePhase == FinishGatePhase.Idle &&
                _config.FinishDuringAutoKiss.Value == FinishDuringAutoKissBehavior.RandomPerFinish &&
                _randomFinishBehaviorLatched &&
                _latchedFinishBehavior == FinishDuringAutoKissBehavior.SuppressFinishAndKeepKiss)
            {
                ReleaseRandomFinishBehavior("suppressed finish intent returned to neutral");
            }

            if (_actionActive && _actionIsAutomatic && finishIntent)
            {
                string intentName;
                string intentSignal;
                if (replayActive)
                {
                    intentName = IsNoneLike(rawFinish) ? "Houshi finish" : rawFinish;
                    intentSignal = "Houshi.rePlay=" + replay;
                }
                else if (finishAnimation)
                {
                    intentName = stateName;
                    intentSignal = "finish animation state";
                }
                else if (preFinish)
                {
                    intentName = stateName;
                    intentSignal = "pre-finish animation state";
                }
                else if (rawEdge)
                {
                    intentName = rawFinish;
                    intentSignal = "HFlag.finish edge";
                }
                else
                {
                    intentName = clickName;
                    intentSignal = "HFlag.click edge";
                }

                FinishDuringAutoKissBehavior behavior = ResolveFinishBehaviorForIntent(intentName, intentSignal);
                if (behavior == FinishDuringAutoKissBehavior.SuppressFinishAndKeepKiss)
                {
                    SuppressFinishIntent(intentName, intentSignal);
                    rawFinish = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_hFlag, "finish"));
                    clickName = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_hFlag, "click")).ToLowerInvariant();
                    replay = ReadReplayValue();
                    _lastRawFinishName = rawFinish;
                    _lastClickName = clickName;
                    _lastAnimStateName = stateName;
                    _lastReplay = replay;
                    return;
                }

                if (behavior == FinishDuringAutoKissBehavior.AllowFinishAndStopKiss)
                {
                    RequestFinishTakeover(intentName, intentSignal);
                }
                else if (behavior == FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss)
                {
                    _lastStatus = "finish intent accepted while AutoKiss remains active: " +
                        (IsUnknownName(intentName) ? "finish action" : intentName) + " via " + intentSignal;
                }
            }

            if (_finishGatePhase == FinishGatePhase.Idle)
            {
                if (replayActive)
                {
                    BeginFinishPlaying(rawFinish, "Houshi.rePlay=" + replay);
                }
                else if (finishAnimation && _actionActive && _actionIsAutomatic &&
                    IsFinishBehavior(FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss))
                {
                    BeginFinishPlaying(stateName, "finish animation state");
                }
                else if (rawEdge)
                {
                    BeginFinishRequested(rawFinish, "HFlag.finish edge");
                }
                else if (clickEdge)
                {
                    BeginFinishRequested(clickName, "HFlag.click edge");
                }
                else if (preFinish && _actionActive && _actionIsAutomatic &&
                    IsFinishBehavior(FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss))
                {
                    BeginFinishRequested(stateName, "pre-finish animation state");
                }
                else if (_finishInterruptPending && preFinish)
                {
                    BeginFinishRequested(stateName, "OLoop takeover");
                }
            }
            else if ((_finishGatePhase == FinishGatePhase.Returning ||
                      _finishGatePhase == FinishGatePhase.Requested) && rawEdge)
            {
                BeginFinishRequested(rawFinish, "new HFlag.finish edge");
            }
            else if (_finishGatePhase == FinishGatePhase.Returning && clickEdge)
            {
                BeginFinishRequested(clickName, "new HFlag.click edge");
            }

            if (_finishGatePhase == FinishGatePhase.Requested)
            {
                _finishPhaseSeconds += step;
                if (preFinish)
                {
                    _finishSawPreFinish = true;
                }

                if (finishAnimation)
                {
                    BeginFinishPlaying(stateName, "nowAnimStateName");
                }
                else if (replayActive)
                {
                    BeginFinishPlaying(rawFinish, "Houshi.rePlay=" + replay);
                }
                else if (_finishSawPreFinish && !preFinish && IsReturnAnimation(stateName))
                {
                    BeginFinishReturning("pre-finish animation ended");
                }
                else if (!preFinish &&
                    _finishPhaseSeconds >= Mathf.Max(0f, _config.FinishRequestConfirmSeconds.Value))
                {
                    CancelFinishRequest("no finish animation or Houshi rePlay observed");
                }
            }
            else if (_finishGatePhase == FinishGatePhase.Playing)
            {
                _finishPhaseSeconds += step;
                if (!finishAnimation && !replayActive && !preFinish && IsReturnAnimation(stateName))
                {
                    BeginFinishReturning("normal animation observed");
                }
            }
            else if (_finishGatePhase == FinishGatePhase.Returning)
            {
                _finishPhaseSeconds += step;
                if (finishAnimation || replayActive)
                {
                    BeginFinishPlaying(finishAnimation ? stateName : rawFinish,
                        finishAnimation ? "finish animation resumed" : "Houshi.rePlay=" + replay);
                }
                else if (preFinish)
                {
                    BeginFinishRequested(stateName, "pre-finish animation resumed");
                }
                else
                {
                    _animatorSettled = IsReturnStateSettled(stateName, out _animatorSettleStatus);
                    if (_animatorSettled && IsReturnAnimation(stateName))
                    {
                        _finishReturnStableSeconds += step;
                    }
                    else
                    {
                        _finishReturnStableSeconds = 0f;
                    }

                    float stableRequired = Mathf.Max(0f, _config.FinishReturnStableSeconds.Value);
                    if (_finishReturnStableSeconds >= stableRequired)
                    {
                        EndFinishGate();
                    }
                }
            }

            _lastRawFinishName = rawFinish;
            _lastClickName = clickName;
            _lastAnimStateName = stateName;
            _lastReplay = replay;
        }

        // AllowFinishAndStopKiss hands control back to the game before the finish transition so
        // AutoKiss maintenance cannot overwrite the user's finish input.
        private void RequestFinishTakeover(string name, string signal)
        {
            if (!_actionActive || !_actionIsAutomatic ||
                !IsFinishBehavior(FinishDuringAutoKissBehavior.AllowFinishAndStopKiss))
            {
                return;
            }

            _finishInterruptPending = true;
            _finishInterruptReason = (IsUnknownName(name) ? "finish action" : name) + " via " + signal;

            // Release the two pieces of state owned by AutoKiss before the game's
            // finish transition executes. The controller performs full cleanup on
            // the next update, but this immediate release prevents IsKissAction()
            // and HFlag.click=mouth from swallowing the finish command.
            KissPatchGate.ForceKissAction = false;
            ClearOwnedMouthClick();

            if (_finishGatePhase == FinishGatePhase.Idle)
            {
                if (IsPreFinishAnimation(name))
                {
                    BeginFinishRequested(name, signal);
                }
                else if (IsFinishAnimation(name))
                {
                    BeginFinishPlaying(name, signal);
                }
            }

            _lastStatus = "yielding AutoKiss to finish action: " + _finishInterruptReason;
        }

        // Suppression clears observable finish intent where possible, but deliberately avoids
        // unloading or reconfiguring external plugins.
        private void SuppressFinishIntent(string name, string signal)
        {
            if (!_actionActive || !_actionIsAutomatic ||
                !IsFinishBehavior(FinishDuringAutoKissBehavior.SuppressFinishAndKeepKiss))
            {
                return;
            }

            bool finishCleared = ClearFinishRequest();
            string clickName = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_hFlag, "click")).ToLowerInvariant();
            if (IsFinishClickName(clickName))
            {
                SetClick(_mouthClickValue);
            }

            if (_activeHProc != null && ReadReplayValue() != 0)
            {
                ReflectionAccess.SetMemberValue(_activeHProc, 0, "rePlay", "replay");
            }

            KissPatchGate.ForceKissAction = true;
            _finishInterruptPending = false;
            _finishInterruptReason = "-";
            ClearFinishGateForSuppression();
            string summary = (IsUnknownName(name) ? "finish action" : name) +
                " via " + signal + (finishCleared ? " (request cleared)" : "");
            bool newSuppression = !String.Equals(summary, _lastSuppressedFinish, StringComparison.Ordinal);
            _lastSuppressedFinish = summary;
            _suppressedFinishStatusSeconds = 2.0f;
            _lastStatus = "finish action suppressed while AutoKiss remained active: " + _lastSuppressedFinish;
            if (newSuppression)
            {
                _log.LogInfo("AutoKiss suppressed finish action during AutoKiss: " + _lastSuppressedFinish);
            }
        }

        private bool ClearFinishRequest()
        {
            object current = ReflectionAccess.GetMemberValue(_hFlag, "finish");
            if (current == null || IsNoneLike(ReflectionAccess.NameOf(current)))
            {
                return true;
            }

            object none = _noneFinishValue;
            Type finishType = current.GetType();
            if (none == null && finishType.IsEnum)
            {
                none = ReflectionAccess.FindEnumValue(finishType, "none");
                _noneFinishValue = none;
            }

            return none != null && ReflectionAccess.SetMemberValue(_hFlag, none, "finish");
        }

        private void ClearFinishGateForSuppression()
        {
            _finishGatePhase = FinishGatePhase.Idle;
            _finishGateName = "none";
            _finishSignal = "-";
            _finishPhaseSeconds = 0f;
            _finishReturnStableSeconds = 0f;
            _finishSawPreFinish = false;
            _animatorSettled = false;
            _animatorSettleStatus = "suppressed";
        }

        private void BeginFinishRequested(string name, string signal)
        {
            _finishGateName = IsNoneLike(name) ? "finish" : name;
            _finishSignal = signal;
            _finishGatePhase = FinishGatePhase.Requested;
            _finishPhaseSeconds = 0f;
            _finishReturnStableSeconds = 0f;
            _finishSawPreFinish = IsPreFinishAnimation(CurrentAnimationStateName);
            _animatorSettled = false;
            _animatorSettleStatus = "waiting";
            _log.LogInfo("AutoKiss finish sequence requested: " + _finishGateName + " via " + signal);
        }

        private void BeginFinishPlaying(string name, string signal)
        {
            if (_finishGatePhase != FinishGatePhase.Playing)
            {
                _finishPhaseSeconds = 0f;
            }
            if (!IsNoneLike(name) && !IsUnknownName(name))
            {
                _finishGateName = name;
            }
            _finishSignal = signal;
            _finishGatePhase = FinishGatePhase.Playing;
            _finishReturnStableSeconds = 0f;
            _animatorSettled = false;
            _animatorSettleStatus = "finish active";
            _log.LogInfo("AutoKiss finish animation playing: " + _finishGateName + " via " + signal);
        }

        private void BeginFinishReturning(string signal)
        {
            if (_finishGatePhase != FinishGatePhase.Returning)
            {
                _finishPhaseSeconds = 0f;
                _finishReturnStableSeconds = 0f;
            }
            _finishSignal = signal;
            _finishGatePhase = FinishGatePhase.Returning;
            _animatorSettled = false;
            _animatorSettleStatus = "waiting";
            _log.LogInfo("AutoKiss finish sequence returning to normal: " + _finishGateName + " via " + signal);
        }


        private void CancelFinishRequest(string reason)
        {
            string cancelledName = _finishGateName;
            BeginKeepKissResumeGrace();
            _finishGatePhase = FinishGatePhase.Idle;
            _finishGateName = "none";
            _finishSignal = "-";
            _finishPhaseSeconds = 0f;
            _finishReturnStableSeconds = 0f;
            _finishSawPreFinish = false;
            _animatorSettled = false;
            _animatorSettleStatus = "idle";
            _finishAnimatorRetrySeconds = 0f;
            ReleaseRandomFinishBehavior("finish request cancelled");
            _log.LogInfo("AutoKiss finish request cancelled: " + cancelledName + "; " + reason);
        }

        private void EndFinishGate()
        {
            string endedName = _finishGateName;
            BeginKeepKissResumeGrace();
            _finishGatePhase = FinishGatePhase.Idle;
            _finishGateName = "none";
            _finishSignal = "-";
            _finishPhaseSeconds = 0f;
            _finishReturnStableSeconds = 0f;
            _finishSawPreFinish = false;
            _animatorSettled = false;
            _animatorSettleStatus = "idle";
            ReleaseRandomFinishBehavior("finish sequence ended");
            _log.LogInfo("AutoKiss finish sequence ended after normal animation settled: " + endedName);
        }

        private void BeginKeepKissResumeGrace()
        {
            if (_actionActive && _actionIsAutomatic &&
                IsFinishBehavior(FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss))
            {
                // The finish animation has returned, but the controller may still see a
                // different animation name for one or two frames. Keep AutoKiss alive
                // long enough to adopt the settled post-finish state before normal
                // position/animation-change checks resume.
                _keepKissFinishResumeGraceSeconds = Mathf.Max(
                    _keepKissFinishResumeGraceSeconds, 0.25f);
            }
        }

        private void ResetFinishGate()
        {
            _finishGatePhase = FinishGatePhase.Idle;
            _finishGateName = "none";
            _finishSignal = "-";
            _lastRawFinishName = "none";
            _lastClickName = "none";
            _lastSetPlayName = "-";
            _lastAnimStateName = "-";
            _finishSawPreFinish = false;
            _finishPhaseSeconds = 0f;
            _finishReturnStableSeconds = 0f;
            _lastReplay = 0;
            _animatorSettled = false;
            _animatorSettleStatus = "idle";
            _finishAnimatorRetrySeconds = 0f;
            _finishInterruptPending = false;
            _finishInterruptReason = "-";
            _lastSuppressedFinish = "-";
            _suppressedFinishStatusSeconds = 0f;
            _keepKissFinishResumeGraceSeconds = 0f;
            ReleaseRandomFinishBehavior("finish tracker reset");
        }

        private bool HasUnconsumedFinishSignal()
        {
            string rawFinish = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_hFlag, "finish"));
            string clickName = ReflectionAccess.NameOf(ReflectionAccess.GetMemberValue(_hFlag, "click")).ToLowerInvariant();
            bool rawEdge = !IsNoneLike(rawFinish) &&
                (IsNoneLike(_lastRawFinishName) ||
                 !String.Equals(rawFinish, _lastRawFinishName, StringComparison.OrdinalIgnoreCase));
            bool clickEdge = IsFinishClickName(clickName) &&
                !String.Equals(clickName, _lastClickName, StringComparison.OrdinalIgnoreCase);
            return rawEdge || clickEdge || ReadReplayValue() != 0 ||
                IsPreFinishAnimation(CurrentAnimationStateName);
        }

        private int ReadReplayValue()
        {
            if (!IsHoushiMode(ModeName) || _activeHProc == null)
            {
                return 0;
            }
            return ReadIntMember(_activeHProc, 0, "rePlay", "replay");
        }

        private bool IsReturnStateSettled(string stateName, out string status)
        {
            if (_finishAnimator == null)
            {
                _finishAnimator = ResolveFinishAnimator();
            }

            if (_finishAnimator == null)
            {
                status = "state-only";
                return String.Equals(stateName, _lastAnimStateName, StringComparison.Ordinal);
            }

            try
            {
                if (_finishAnimator.IsInTransition(0))
                {
                    status = "transitioning";
                    return false;
                }

                AnimatorStateInfo info = _finishAnimator.GetCurrentAnimatorStateInfo(0);
                bool exact = !IsUnknownName(stateName) &&
                    (info.IsName(stateName) ||
                     info.IsName("Base Layer." + stateName) ||
                     info.shortNameHash == Animator.StringToHash(stateName));
                if (exact)
                {
                    status = "settled";
                    return true;
                }

                bool stableFallback = String.Equals(stateName, _lastAnimStateName, StringComparison.Ordinal);
                status = stableFallback ? "settled (name fallback)" : "state mismatch";
                return stableFallback;
            }
            catch (Exception ex)
            {
                status = "state-only (" + ex.GetType().Name + ")";
                return String.Equals(stateName, _lastAnimStateName, StringComparison.Ordinal);
            }
        }

        private static bool IsPreFinishAnimation(string value)
        {
            return !IsUnknownName(value) &&
                value.IndexOf("OLoop", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsFinishAnimation(string value)
        {
            if (IsUnknownName(value))
            {
                return false;
            }

            return value.IndexOf("Start", StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("Orgasm", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsReturnAnimation(string value)
        {
            return !IsUnknownName(value) &&
                !IsPreFinishAnimation(value) &&
                !IsFinishAnimation(value);
        }

        private static bool IsFinishClickName(string value)
        {
            if (String.IsNullOrEmpty(value))
            {
                return false;
            }

            string lower = value.ToLowerInvariant();
            return lower == "inside" || lower == "outside" || lower == "orgw";
        }

        private static bool IsHoushiMode(string modeName)
        {
            return !String.IsNullOrEmpty(modeName) &&
                modeName.StartsWith("houshi", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsNoneLike(string value)
        {
            if (String.IsNullOrEmpty(value) || value == "-")
            {
                return true;
            }

            string lower = value.ToLowerInvariant();
            return lower == "none" || lower == "0";
        }
    }
}
