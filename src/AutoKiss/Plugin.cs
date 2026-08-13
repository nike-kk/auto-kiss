// AutoKiss source file: Plugin.cs
// Purpose: Defines the BepInEx entry point, public configuration enums, and the complete user-facing configuration surface.
// Notes: User-visible defaults and setting order are centralized here to keep configuration behavior predictable.

using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    // Determines how a game finish action interacts with an automatic kiss.
    internal enum FinishDuringAutoKissBehavior
    {
        AllowFinishAndStopKiss = 0,
        SuppressFinishAndKeepKiss = 1,
        AllowFinishAndKeepKiss = 2,
        RandomPerFinish = 3
    }

    // Selects the component that performs the actual game-side kiss action.
    // Proximity detection and the AutoKiss state machine always remain owned by this plugin.
    internal enum KissEngineProviderPreference
    {
        Auto = 0,
        AutoKiss = 1,
        SensibleH = 2
    }

    // Selects the component that owns neck, gaze, blink, and eye-openness changes.
    internal enum GazeProviderPreference
    {
        Auto = 0,
        AutoKiss = 1,
        SensibleH = 2
    }

    // Selects what to do when the preferred Sonyu position is unavailable in the current context.
    internal enum SonyuPositionFallback
    {
        FirstAvailableSonyu = 0,
        DoNotTransition = 1
    }

    // Selects what to do when the configured initial H position is unavailable at the chosen H point.
    internal enum InitialHPositionFallback
    {
        GameDefault = 0,
        FirstAvailableSameMode = 1
    }

    // User-facing clothing presets use strings so Configuration Manager can display natural labels
    // such as "Half 1" without exposing implementation-oriented enum identifiers.
    internal static class InitialFemaleClothesPresets
    {
        internal const string GameDefault = "Game Default";
        internal const string Dressed = "Dressed";
        internal const string Half1 = "Half 1";
        internal const string Half2 = "Half 2";
        internal const string Undressed = "Undressed";
        internal const string Custom = "Custom";

        internal static readonly string[] Values =
        {
            GameDefault, Dressed, Half1, Half2, Undressed, Custom
        };
    }

    // Represents the four game clothing-state values plus an explicit no-override value.
    internal enum InitialFemaleClothesState
    {
        GameDefault = -1,
        State0 = 0,
        State1 = 1,
        State2 = 2,
        State3 = 3
    }

    // Selects how the optional Aibu-to-Sonyu countdown is presented on the game screen.
    internal enum AibuToSonyuCountdownStyle
    {
        Seconds = 0,
        ProgressBar = 1,
        ProgressBarAndSeconds = 2
    }

    // BepInEx entry point. The component forwards Unity lifecycle events to a single AutoKissSession.
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
#if KKS
        public const string PluginGuid = "com.autokiss.kks";
#else
        public const string PluginGuid = "com.autokiss.kk";
#endif
        public const string PluginName = "AutoKiss Flow";
        public const string PluginVersion = "0.5.0";

        // One session owns all mutable runtime state. Keeping it behind the plugin entry point
        // makes Unity lifecycle cleanup predictable when the plugin or scene is unloaded.
        private AutoKissSession _session;

        internal static ManualLogSource LogSource { get; private set; }
        internal static PluginConfig Settings { get; private set; }

        private void Awake()
        {
            LogSource = Logger;
            Settings = new PluginConfig(Config, Logger);
            _session = new AutoKissSession(Settings, Logger);

#if KKS
            Logger.LogInfo("AutoKiss Flow v0.5.0 loaded for Koikatsu Sunshine.");
#else
            Logger.LogInfo("AutoKiss Flow v0.5.0 loaded for Koikatsu.");
#endif
        }

        private void Update()
        {
            if (_session != null)
            {
                _session.Tick(Time.unscaledDeltaTime);
            }
        }

        private void LateUpdate()
        {
            if (_session != null)
            {
                _session.LateTick(Time.unscaledDeltaTime);
            }
        }

        private void OnGUI()
        {
            if (_session != null)
            {
                _session.DrawOverlay();
            }
        }

        private void OnDestroy()
        {
            if (_session != null)
            {
                _session.Dispose();
                _session = null;
            }
        }
    }

    // Defines the complete public configuration surface. Sections are numbered so that
    // Configuration Manager presents settings in the same order as the runtime workflow.
    internal sealed class PluginConfig
    {
        private const string GeneralSection = "01 - General";
        private const string ModesSection = "02 - Modes";
        private const string HSceneFlowSection = "03 - H scene flow";
        private const string FinishSection = "04 - Finish actions";
        private const string DistanceSection = "05 - Distance";
        private const string DetectionSection = "06 - Detection";
        private const string AibuSection = "07 - Aibu";
        private const string GazeSection = "08 - Gaze and eyes";
        private const string CompatibilitySection = "09 - Compatibility";
        private const string ShortcutsSection = "10 - Shortcuts";
        private const string DebugSection = "11 - Debug";

        private readonly ManualLogSource _log;
        private readonly List<ConfigurationManagerAttributes> _debugAttributes = new List<ConfigurationManagerAttributes>();

        internal readonly ConfigEntry<bool> Enabled;
        internal readonly ConfigEntry<bool> AutoKissEnabled;
        internal readonly ConfigEntry<bool> AlwaysKiss;
        internal readonly ConfigEntry<bool> DebugMode;

        internal readonly ConfigEntry<bool> EnableInAibu;
        internal readonly ConfigEntry<bool> EnableInHoushi;
        internal readonly ConfigEntry<bool> EnableInSonyu;

        internal readonly ConfigEntry<bool> ShowPreHSettingsPanel;
        internal readonly ConfigEntry<bool> OverrideInitialHLocation;
        internal readonly ConfigEntry<string> InitialHLocationCategory;
        internal readonly ConfigEntry<string> InitialHLocationNumber;
        internal readonly ConfigEntry<bool> OverrideInitialHPosition;
        internal readonly ConfigEntry<string> InitialHPosition;
        internal readonly ConfigEntry<InitialHPositionFallback> InitialHPositionFallback;

        internal readonly ConfigEntry<bool> OverrideInitialFemaleClothes;
        internal readonly ConfigEntry<string> InitialFemaleClothesPreset;
        internal readonly ConfigEntry<InitialFemaleClothesState> CustomInitialFemaleTopState;
        internal readonly ConfigEntry<InitialFemaleClothesState> CustomInitialFemaleBottomState;
        internal readonly ConfigEntry<InitialFemaleClothesState> CustomInitialFemaleBraState;
        internal readonly ConfigEntry<InitialFemaleClothesState> CustomInitialFemaleShortsState;
        internal readonly ConfigEntry<InitialFemaleClothesState> CustomInitialFemaleGlovesState;
        internal readonly ConfigEntry<InitialFemaleClothesState> CustomInitialFemalePantyhoseState;
        internal readonly ConfigEntry<InitialFemaleClothesState> CustomInitialFemaleSocksState;
        internal readonly ConfigEntry<InitialFemaleClothesState> CustomInitialFemaleIndoorShoesState;
        internal readonly ConfigEntry<InitialFemaleClothesState> CustomInitialFemaleOutdoorShoesState;

        internal readonly ConfigEntry<bool> AutoTransitionAibuToSonyu;
        internal readonly ConfigEntry<float> AibuToSonyuDelaySeconds;
        internal readonly ConfigEntry<int> SonyuTargetPosition;
        internal readonly ConfigEntry<SonyuPositionFallback> SonyuPositionFallback;
        internal readonly ConfigEntry<bool> ShowAibuToSonyuCountdown;
        internal readonly ConfigEntry<AibuToSonyuCountdownStyle> AibuToSonyuCountdownStyle;

        internal readonly ConfigEntry<bool> UseWorldDistance;
        internal readonly ConfigEntry<float> StartDistance;
        internal readonly ConfigEntry<float> EndDistance;
        internal readonly ConfigEntry<float> ReferenceFov;

        internal readonly ConfigEntry<float> MinimumCameraDepth;
        internal readonly ConfigEntry<float> EnterHoldSeconds;
        internal readonly ConfigEntry<float> ExitGraceSeconds;
        internal readonly ConfigEntry<float> CooldownSeconds;
        internal readonly ConfigEntry<float> ViewportMarginX;
        internal readonly ConfigEntry<float> ViewportMarginY;
        internal readonly ConfigEntry<float> ActiveViewportOverscanX;
        internal readonly ConfigEntry<float> ActiveViewportOverscanY;
        internal readonly ConfigEntry<float> EnterLookAngle;
        internal readonly ConfigEntry<float> EnterFaceAngle;
        internal readonly ConfigEntry<float> ExitLookAngle;
        internal readonly ConfigEntry<float> ExitFaceAngle;
        internal readonly ConfigEntry<bool> ContinueAcrossPositionChanges;

        internal readonly ConfigEntry<FinishDuringAutoKissBehavior> FinishDuringAutoKiss;
        internal readonly ConfigEntry<float> FinishRequestConfirmSeconds;
        internal readonly ConfigEntry<float> FinishReturnStableSeconds;

        internal readonly ConfigEntry<bool> UseAibuKissMode;
        internal readonly ConfigEntry<bool> RestoreAibuContext;
        internal readonly ConfigEntry<bool> RestartAibuItem;
        internal readonly ConfigEntry<bool> BlockExistingMouthAction;
        internal readonly ConfigEntry<float> AibuRestoreDelaySeconds;

        internal readonly ConfigEntry<bool> EnhancementsEnabled;
        internal readonly ConfigEntry<bool> EnableNeckLook;
        internal readonly ConfigEntry<float> NeckTargetYOffset;
        internal readonly ConfigEntry<float> NeckTargetForwardOffset;
        internal readonly ConfigEntry<bool> EnableEyeLook;
        internal readonly ConfigEntry<float> EyeTargetHorizontalRange;
        internal readonly ConfigEntry<float> EyeTargetVerticalRange;
        internal readonly ConfigEntry<float> EyeTargetForwardOffset;
        internal readonly ConfigEntry<bool> ControlEyeOpenness;
        internal readonly ConfigEntry<float> EyeOpenness;
        internal readonly ConfigEntry<float> EnhancementEngageSeconds;

        internal readonly ConfigEntry<KissEngineProviderPreference> KissEngineProvider;
        internal readonly ConfigEntry<GazeProviderPreference> GazeProvider;

        internal readonly ConfigEntry<KeyboardShortcut> ToggleAutoKissKey;
        internal readonly ConfigEntry<KeyboardShortcut> ToggleAlwaysKissKey;
        internal readonly ConfigEntry<KeyboardShortcut> ToggleAibuKissModeKey;
        internal readonly ConfigEntry<KeyboardShortcut> ToggleOverlayKey;
        internal readonly ConfigEntry<KeyboardShortcut> CycleTargetKey;
        internal readonly ConfigEntry<KeyboardShortcut> ManualKissKey;

        internal readonly ConfigEntry<bool> Overlay;
        internal readonly ConfigEntry<bool> LogSamples;
        internal readonly ConfigEntry<float> LogIntervalSeconds;
        internal readonly ConfigEntry<float> ScanIntervalSeconds;
        internal readonly ConfigEntry<float> CameraRescanIntervalSeconds;
        internal readonly ConfigEntry<float> ActionBridgeRescanSeconds;
        internal readonly ConfigEntry<float> CompatibilityScanSeconds;
        internal readonly ConfigEntry<float> MouthOffsetX;
        internal readonly ConfigEntry<float> MouthOffsetY;
        internal readonly ConfigEntry<float> MouthOffsetZ;

        internal PluginConfig(ConfigFile config, ManualLogSource log)
        {
            _log = log;
            SonyuPositionCatalog.InitializeCache(config == null ? null : config.ConfigFilePath, log);
            HPositionCatalog.InitializeCache(config == null ? null : config.ConfigFilePath, log);

            // General switches are evaluated before any scene-specific work.
            Enabled = Bind(config, GeneralSection, "Enabled", true,
                "Master switch for AutoKiss Flow. Turning this off immediately releases any kiss action owned by the plugin.", 1000);
            AutoKissEnabled = Bind(config, GeneralSection, "AutoKissEnabled", true,
                "Enable automatic kissing while the plugin itself remains loaded. AlwaysKiss changes the spatial policy from proximity-triggered behavior to continuous ownership.", 990);
            AlwaysKiss = Bind(config, GeneralSection, "AlwaysKiss", false,
                "Keep automatic kiss ownership active in enabled H modes regardless of camera position, viewport, angles, or distance. Aibu can optionally use the game's dedicated kiss mode via UseAibuKissMode.", 988);
            UseAibuKissMode = Bind(config, GeneralSection, "UseAibuKissMode", true,
                "Use the game's dedicated Aibu kiss mode, including its kiss camera and held native mouth action. Disable this to use the generic AutoKiss trigger path in Aibu.", 985);
            DebugMode = Bind(config, GeneralSection, "DebugMode", false,
                "Expose diagnostic settings and tools. Reopen Configuration Manager after changing this value; a restart may be required by some Configuration Manager versions.", 980);

            // Mode filters apply to both proximity-triggered and continuous automatic kissing.
            EnableInAibu = Bind(config, ModesSection, "EnableInAibu", false,
                "Allow automatic kissing in Aibu mode. Disabled by default. When UseAibuKissMode and AlwaysKiss are both enabled, the dedicated Aibu kiss camera can keep normal H-scene controls unavailable; press F1 to open settings or press the AlwaysKiss shortcut (K by default) to turn AlwaysKiss off.", 900);
            EnableInHoushi = Bind(config, ModesSection, "EnableInHoushi", false,
                "Allow automatic kissing in Houshi modes. Disabled by default.", 890);
            EnableInSonyu = Bind(config, ModesSection, "EnableInSonyu", true,
                "Allow automatic kissing in Sonyu modes.", 880);

            // H-scene flow automation is independent from kiss enablement. Initial location is a
            // preference, while a concrete H position can move the scene through the game's normal
            // ChangeCategory path to the nearest compatible H point. Special/multi-partner contexts
            // are left unchanged.
            ShowPreHSettingsPanel = Bind(config, HSceneFlowSection, "ShowPreHSettingsPanel", true,
                "Show the compact AutoKiss Flow settings panel on the Free H character/map selection screen and make it available from a hover-only icon during non-VR H scenes. The panel edits the same settings as Configuration Manager.", 920);
            OverrideInitialHLocation = Bind(config, HSceneFlowSection, "OverrideInitialHLocation", false,
                "Use InitialHLocationCategory and InitialHLocationNumber together as the preferred starting H point in eligible normal one-to-one H scenes. The type selects the HPointMove location category and the two-digit number selects the zero-based point within that category. A concrete InitialHPosition takes priority when the selected location cannot run it.", 900);
            InitialHLocationCategory = Bind(config, HSceneFlowSection, "InitialHLocationCategory", HPointCategoryCatalog.DefaultUiValue,
                "Preferred semantic H-point category, such as Laying, Standing, or Wall.", 890, false,
                new AcceptableValueList<string>(HPointCategoryCatalog.NamedUiValues));
            InitialHLocationNumber = Bind(config, HSceneFlowSection, "InitialHLocationNumber", HPointCategoryCatalog.DefaultNumberUiValue,
                "Preferred two-digit HPointMove point number (00-29). The number is the zero-based ordinal among H points in InitialHLocationCategory, following the game's native H-point list order.", 880, false,
                new AcceptableValueList<string>(HPointCategoryCatalog.NumberUiValues));

            OverrideInitialHPosition = Bind(config, HSceneFlowSection, "OverrideInitialHPosition", false,
                "Override the game's initial Aibu/Houshi/Sonyu position. Position availability depends on the H point. AutoKiss Flow first tries to move to the nearest compatible H point using the active game's H-point data, then requests the exact position. KKS can additionally fall through to its native MovePointByChangeAnim path. InitialHPositionFallback is used only when the preferred position cannot be resolved/used.", 850);
            InitialHPosition = Bind(config, HSceneFlowSection, "InitialHPosition", HPositionCatalog.GameDefaultKey,
                "Initial H position. Configuration Manager discovers Aibu, Houshi, and Sonyu positions from the installed game and stores a stable mode:id key. The selected position takes priority over the preferred InitialHLocationCategory/InitialHLocationNumber pair when they are incompatible.", 840, false, null,
                delegate(ConfigEntryBase entry) { HPositionSelector.Draw(entry, _log); }, "InitialHPosition");
            InitialHPositionFallback = Bind(config, HSceneFlowSection, "InitialHPositionFallback", AutoKiss.InitialHPositionFallback.GameDefault,
                "Used only when the selected initial position cannot be provided by any compatible H point on the current map. Keep the game's position or use the first available position in the selected mode.", 830);

            OverrideInitialFemaleClothes = Bind(config, HSceneFlowSection, "OverrideInitialFemaleClothes", false,
                "Override the primary female character's initial clothing states for eligible normal one-to-one H scenes. The selected coordinate/card itself is not modified.", 820);
            InitialFemaleClothesPreset = Bind(config, HSceneFlowSection, "InitialFemaleClothesPreset", InitialFemaleClothesPresets.Dressed,
                "Choose Game Default, Dressed (all State 0), Half 1 (all State 1), Half 2 (all State 2), Undressed (all State 3), or Custom. If a requested state is unsupported by an item, the next higher supported state is used; if none is higher, the highest supported state is used.", 810, false,
                new AcceptableValueList<string>(InitialFemaleClothesPresets.Values));
            CustomInitialFemaleTopState = Bind(config, HSceneFlowSection, "CustomInitialFemaleTopState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Top; GameDefault leaves this slot unchanged.", 800);
            CustomInitialFemaleBottomState = Bind(config, HSceneFlowSection, "CustomInitialFemaleBottomState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Bottom; GameDefault leaves this slot unchanged.", 790);
            CustomInitialFemaleBraState = Bind(config, HSceneFlowSection, "CustomInitialFemaleBraState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Bra; GameDefault leaves this slot unchanged.", 780);
            CustomInitialFemaleShortsState = Bind(config, HSceneFlowSection, "CustomInitialFemaleShortsState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Shorts; GameDefault leaves this slot unchanged.", 770);
            CustomInitialFemaleGlovesState = Bind(config, HSceneFlowSection, "CustomInitialFemaleGlovesState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Gloves; GameDefault leaves this slot unchanged.", 760);
            CustomInitialFemalePantyhoseState = Bind(config, HSceneFlowSection, "CustomInitialFemalePantyhoseState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Pantyhose; GameDefault leaves this slot unchanged.", 750);
            CustomInitialFemaleSocksState = Bind(config, HSceneFlowSection, "CustomInitialFemaleSocksState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Socks; GameDefault leaves this slot unchanged.", 740);
            CustomInitialFemaleIndoorShoesState = Bind(config, HSceneFlowSection, "CustomInitialFemaleIndoorShoesState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for indoor shoes; GameDefault leaves this slot unchanged.", 730);
            CustomInitialFemaleOutdoorShoesState = Bind(config, HSceneFlowSection, "CustomInitialFemaleOutdoorShoesState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for outdoor shoes; GameDefault leaves this slot unchanged.", 720);

            AutoTransitionAibuToSonyu = Bind(config, HSceneFlowSection, "AutoTransitionAibuToSonyu", false,
                "When the final initial H mode is Aibu, change to Sonyu once after the configured delay. Leaving Aibu before the timer expires cancels the transition for that H scene.", 690);
            AibuToSonyuDelaySeconds = Bind(config, HSceneFlowSection, "AibuToSonyuDelaySeconds", 10.0f,
                "Seconds to remain in the initial Aibu mode before AutoTransitionAibuToSonyu requests Sonyu. The timer pauses while a settings UI has input priority.", 680, false, new AcceptableValueRange<float>(0.0f, 300.0f));
            SonyuTargetPosition = Bind(config, HSceneFlowSection, "SonyuTargetPositionId", SonyuPositionCatalog.MissionaryAutoId,
                "Preferred Sonyu position for the delayed Aibu-to-Sonyu transition. AutoKiss Flow first tries to move to the nearest compatible H point before requesting the exact Sonyu position; KKS can additionally use its native MovePointByChangeAnim path. SonyuPositionFallback remains the final fallback.", 670, false, null,
                delegate(ConfigEntryBase entry) { SonyuPositionSelector.Draw(entry, _log); }, "SonyuTargetPosition");
            SonyuPositionFallback = Bind(config, HSceneFlowSection, "SonyuPositionFallback", AutoKiss.SonyuPositionFallback.FirstAvailableSonyu,
                "Used only when no compatible H point on the current map can provide the preferred Sonyu position. Choose the first available Sonyu position or cancel the transition.", 660);
            ShowAibuToSonyuCountdown = Bind(config, HSceneFlowSection, "ShowAibuToSonyuCountdown", true,
                "Show an on-screen countdown while the Aibu-to-Sonyu timer is active. Enabled by default so automatic transitions are visible and predictable.", 650);
            AibuToSonyuCountdownStyle = Bind(config, HSceneFlowSection, "AibuToSonyuCountdownStyle", AutoKiss.AibuToSonyuCountdownStyle.ProgressBarAndSeconds,
                "Choose whether the Aibu-to-Sonyu countdown shows seconds, a progress bar, or both.", 640);

            // Distance settings define the physical/optical envelope. Optical distance is the
            // default because camera mods commonly change FOV without moving the Camera transform.
            UseWorldDistance = Bind(config, DistanceSection, "UseWorldDistance", false,
                "Include world-space distance in proximity decisions. When enabled, entry and continuation use the smaller of world and optical distance.", 800);
            StartDistance = Bind(config, DistanceSection, "StartDistance", 0.20f,
                "Maximum trigger distance that may begin a kiss, in metres.", 790, false, new AcceptableValueRange<float>(0.01f, 3.00f));
            EndDistance = Bind(config, DistanceSection, "EndDistance", 0.40f,
                "Distance threshold for ending a kiss, in metres. Normally keep this above StartDistance.", 780, false, new AcceptableValueRange<float>(0.01f, 5.00f));
            ReferenceFov = Bind(config, DistanceSection, "ReferenceFov", 60.0f,
                "Reference vertical field of view used to calculate optical distance.", 770, false, new AcceptableValueRange<float>(1.0f, 179.0f));

            // Detection settings add temporal, viewport, and angular guards around raw distance.
            MinimumCameraDepth = Bind(config, DetectionSection, "MinimumCameraDepth", 0.08f,
                "Require the mouth target to remain this far in front of the active camera.", 700, false, new AcceptableValueRange<float>(0.0f, 2.0f));
            EnterHoldSeconds = Bind(config, DetectionSection, "EnterHoldSeconds", 0.25f,
                "Time for which every entry condition must remain true before the first kiss begins.", 690, false, new AcceptableValueRange<float>(0.0f, 5.0f));
            ExitGraceSeconds = Bind(config, DetectionSection, "ExitGraceSeconds", 0.15f,
                "Time for which an exit condition must remain true before the kiss ends.", 680, false, new AcceptableValueRange<float>(0.0f, 5.0f));
            CooldownSeconds = Bind(config, DetectionSection, "CooldownSeconds", 0.35f,
                "Cleanup delay after a stop before normal entry detection resumes.", 670, false, new AcceptableValueRange<float>(0.0f, 10.0f));
            ContinueAcrossPositionChanges = Bind(config, DetectionSection, "ContinueAcrossPositionChanges", true,
                "Keep or immediately restore AutoKiss after a position change when the mouth still satisfies the start envelope.", 660);
            ViewportMarginX = Bind(config, DetectionSection, "ViewportMarginX", 0.15f,
                "Horizontal fraction excluded from each edge of the entry area.", 650, false, new AcceptableValueRange<float>(0.0f, 0.49f));
            ViewportMarginY = Bind(config, DetectionSection, "ViewportMarginY", 0.08f,
                "Vertical fraction excluded from each edge of the entry area.", 640, false, new AcceptableValueRange<float>(0.0f, 0.49f));
            ActiveViewportOverscanX = Bind(config, DetectionSection, "ActiveViewportOverscanX", 0.20f,
                "While kissing, allow the mouth this fraction beyond the left or right edge.", 630, false, new AcceptableValueRange<float>(0.0f, 2.0f));
            ActiveViewportOverscanY = Bind(config, DetectionSection, "ActiveViewportOverscanY", 0.25f,
                "While kissing, allow the mouth this fraction beyond the top or bottom edge.", 620, false, new AcceptableValueRange<float>(0.0f, 2.0f));
            EnterLookAngle = Bind(config, DetectionSection, "EnterLookAngle", 25.0f,
                "Maximum angle between camera forward and the mouth at entry.", 610, false, new AcceptableValueRange<float>(0.0f, 180.0f));
            EnterFaceAngle = Bind(config, DetectionSection, "EnterFaceAngle", 55.0f,
                "Maximum front-of-face angle at entry.", 600, false, new AcceptableValueRange<float>(0.0f, 180.0f));
            ExitLookAngle = Bind(config, DetectionSection, "ExitLookAngle", 45.0f,
                "Look-angle limit while a plugin-started kiss remains active.", 590, false, new AcceptableValueRange<float>(0.0f, 180.0f));
            ExitFaceAngle = Bind(config, DetectionSection, "ExitFaceAngle", 85.0f,
                "Front-of-face angle limit while a plugin-started kiss remains active.", 580, false, new AcceptableValueRange<float>(0.0f, 180.0f));

            // Finish policy is separate from proximity so users can choose how game finish
            // transitions interact with a currently active automatic kiss.
            FinishDuringAutoKiss = Bind(config, FinishSection, "FinishDuringAutoKiss",
                FinishDuringAutoKissBehavior.AllowFinishAndStopKiss,
                "Choose how OLoop, sameW, sameS, inside, outside, and orgW interact with AutoKiss. RandomPerFinish selects one of the other three policies for each finish sequence.", 500);
            FinishRequestConfirmSeconds = Bind(config, FinishSection, "FinishRequestConfirmSeconds", 1.00f,
                "Cancel an unconfirmed finish edge after this time when no finish animation or Houshi rePlay follows.", 490, false, new AcceptableValueRange<float>(0.0f, 10.0f));
            FinishReturnStableSeconds = Bind(config, FinishSection, "FinishReturnStableSeconds", 0.20f,
                "Time for which the normal post-finish animation must be stable before AutoKiss is unblocked.", 480, false, new AcceptableValueRange<float>(0.0f, 5.0f));

            // Aibu recovery is conservative: only a captured item from the same context is restored.
            RestoreAibuContext = Bind(config, AibuSection, "RestoreAibuContext", true,
                "Capture the previous Aibu item and restore it after an AutoKiss action ends.", 400);
            RestartAibuItem = Bind(config, AibuSection, "RestartAibuItem", true,
                "Restart the captured Aibu item when the relevant HandCtrl method is available.", 390);
            BlockExistingMouthAction = Bind(config, AibuSection, "BlockExistingMouthAction", true,
                "Do not start AutoKiss while another mouth action is already selected.", 380);
            AibuRestoreDelaySeconds = Bind(config, AibuSection, "RestoreDelaySeconds", 0.12f,
                "Delay after vanilla kiss cleanup before restoring the previous Aibu item.", 370, false, new AcceptableValueRange<float>(0.0f, 5.0f));

            // Visual enhancements never include tongue or mouth-shape animation. They operate only
            // when CompatibilityManager grants AutoKiss ownership of the gaze domain.
            EnhancementsEnabled = Bind(config, GazeSection, "Enabled", true,
                "Enable AutoKiss neck, gaze, blink, and eye-openness adjustments when AutoKiss owns gaze control.", 300);
            EnableNeckLook = Bind(config, GazeSection, "EnableNeckLook", true,
                "Aim the female neck look controller toward a target near the active camera.", 290);
            NeckTargetYOffset = Bind(config, GazeSection, "NeckTargetYOffset", 0.15f,
                "Vertical offset of the neck target from the camera, in metres.", 280, false, new AcceptableValueRange<float>(-2.0f, 2.0f));
            NeckTargetForwardOffset = Bind(config, GazeSection, "NeckTargetForwardOffset", -0.35f,
                "Forward-axis offset of the neck target from the camera, in metres.", 270, false, new AcceptableValueRange<float>(-3.0f, 3.0f));
            EnableEyeLook = Bind(config, GazeSection, "EnableEyeLook", true,
                "Aim the female eye look controller near the active camera.", 260);
            EyeTargetHorizontalRange = Bind(config, GazeSection, "EyeTargetHorizontalRange", 0.035f,
                "Horizontal movement range of the eye target, in metres.", 250, false, new AcceptableValueRange<float>(0.0f, 1.0f));
            EyeTargetVerticalRange = Bind(config, GazeSection, "EyeTargetVerticalRange", 0.020f,
                "Vertical movement range of the eye target, in metres.", 240, false, new AcceptableValueRange<float>(0.0f, 1.0f));
            EyeTargetForwardOffset = Bind(config, GazeSection, "EyeTargetForwardOffset", 0.0f,
                "Forward-axis offset of the eye target from the camera, in metres.", 230, false, new AcceptableValueRange<float>(-2.0f, 2.0f));
            ControlEyeOpenness = Bind(config, GazeSection, "ControlEyeOpenness", true,
                "Disable blinking and cap eye and eyebrow openness while AutoKiss owns gaze control.", 220);
            EyeOpenness = Bind(config, GazeSection, "EyeOpenness", 0.35f,
                "Maximum eye and eyebrow openness while kissing, from 0 to 1.", 210, false, new AcceptableValueRange<float>(0.0f, 1.0f));
            EnhancementEngageSeconds = Bind(config, GazeSection, "EngageSeconds", 0.30f,
                "Time used to blend gaze and eye controls in after a kiss begins.", 200, false, new AcceptableValueRange<float>(0.0f, 5.0f));

            // Provider settings control ownership, not proximity policy. Auto keeps the built-in
            // engine primary and allows SensibleH only as a runtime fallback.
            KissEngineProvider = Bind(config, CompatibilitySection, "KissEngineProvider",
                KissEngineProviderPreference.Auto,
                "Select the game-side kiss engine. Auto tries the built-in AutoKiss engine first and permits SensibleH only as a runtime fallback. Explicit providers fall back safely when unavailable.", 100);
            GazeProvider = Bind(config, CompatibilitySection, "GazeProvider", GazeProviderPreference.Auto,
                "Auto yields gaze ownership to operational SensibleH when its EyeNeck control is enabled; otherwise AutoKiss owns gaze. Explicit providers fall back safely when unavailable.", 90);

            // AlwaysKiss has an escape key by default because dedicated Aibu kiss mode can own
            // the normal H-scene cursor until the continuous kiss policy is disabled.
            ToggleAutoKissKey = Bind(config, ShortcutsSection, "ToggleAutoKissKey",
                new KeyboardShortcut(KeyCode.None), "Toggle automatic kissing at runtime, including AlwaysKiss mode.", 60);
            ToggleAlwaysKissKey = Bind(config, ShortcutsSection, "ToggleAlwaysKissKey",
                new KeyboardShortcut(KeyCode.K), "Toggle AlwaysKiss. Turning it off also releases the current AutoKiss-owned kiss so normal H-scene controls can recover.", 50);
            ToggleAibuKissModeKey = Bind(config, ShortcutsSection, "ToggleAibuKissModeKey",
                new KeyboardShortcut(KeyCode.None), "Toggle use of the game's dedicated Aibu kiss mode. Not assigned by default.", 40);
            // Debug-only shortcuts live with the other diagnostic settings so section 10 never
            // changes shape when Debug Mode is toggled.
            ToggleOverlayKey = Bind(config, DebugSection, "ToggleOverlayKey",
                new KeyboardShortcut(KeyCode.None), "Toggle the diagnostic overlay. Available only in Debug Mode.", 130, true);
            CycleTargetKey = Bind(config, DebugSection, "CycleTargetKey",
                new KeyboardShortcut(KeyCode.None), "Cycle the selected female target when more than one is present. Available only in Debug Mode.", 120, true);
            ManualKissKey = Bind(config, DebugSection, "ManualKissKey",
                new KeyboardShortcut(KeyCode.None), "Manually start or stop the kiss engine for testing. Available only in Debug Mode.", 110, true);

            // Debug entries are hidden from Configuration Manager unless DebugMode is enabled.
            Overlay = Bind(config, DebugSection, "Overlay", true,
                "Show the diagnostic overlay. Debug Mode must also be enabled.", 100, true);
            LogSamples = Bind(config, DebugSection, "LogSamples", true,
                "Write periodic diagnostic summaries to the BepInEx log.", 90, true);
            LogIntervalSeconds = Bind(config, DebugSection, "LogIntervalSeconds", 1.0f,
                "Interval for periodic diagnostic log entries.", 80, true, new AcceptableValueRange<float>(0.1f, 60.0f));
            ScanIntervalSeconds = Bind(config, DebugSection, "SceneScanIntervalSeconds", 0.75f,
                "Interval for validating the cached H-scene context. Full target discovery runs only when required.", 70, true, new AcceptableValueRange<float>(0.1f, 10.0f));
            CameraRescanIntervalSeconds = Bind(config, DebugSection, "CameraRescanIntervalSeconds", 0.35f,
                "Interval for checking whether the cached gameplay camera needs re-resolution.", 60, true, new AcceptableValueRange<float>(0.1f, 10.0f));
            ActionBridgeRescanSeconds = Bind(config, DebugSection, "ActionBridgeRescanSeconds", 0.50f,
                "Interval for validating the cached HandCtrl/HFlag context. Full discovery runs only after invalidation.", 50, true, new AcceptableValueRange<float>(0.1f, 10.0f));
            CompatibilityScanSeconds = Bind(config, DebugSection, "CompatibilityScanSeconds", 0.75f,
                "Interval for reading optional-plugin runtime state. Reflection discovery is cached.", 40, true, new AcceptableValueRange<float>(0.1f, 10.0f));
            MouthOffsetX = Bind(config, DebugSection, "PlayerMouthOffsetX", 0.00f,
                "Virtual player-mouth horizontal offset from the active camera, in metres.", 30, true, new AcceptableValueRange<float>(-2.0f, 2.0f));
            MouthOffsetY = Bind(config, DebugSection, "PlayerMouthOffsetY", -0.10f,
                "Virtual player-mouth vertical offset from the active camera, in metres.", 20, true, new AcceptableValueRange<float>(-2.0f, 2.0f));
            MouthOffsetZ = Bind(config, DebugSection, "PlayerMouthOffsetZ", 0.02f,
                "Virtual player-mouth forward offset from the active camera, in metres.", 10, true, new AcceptableValueRange<float>(-2.0f, 2.0f));

            DebugMode.SettingChanged += OnDebugModeChanged;
        }

        internal Vector3 PlayerMouthOffset
        {
            get { return new Vector3(MouthOffsetX.Value, MouthOffsetY.Value, MouthOffsetZ.Value); }
        }

        private ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            int order,
            bool debugOnly = false,
            AcceptableValueBase acceptableValues = null,
            Action<ConfigEntryBase> customDrawer = null,
            string displayName = null)
        {
            ConfigurationManagerAttributes attributes = new ConfigurationManagerAttributes
            {
                Order = order,
                Browsable = !debugOnly || (DebugMode != null && DebugMode.Value),
                DispName = String.IsNullOrEmpty(displayName) ? key : displayName,
                CustomDrawer = customDrawer
            };

            if (debugOnly)
            {
                _debugAttributes.Add(attributes);
            }

            return config.Bind(section, key, defaultValue,
                new ConfigDescription(description, acceptableValues, attributes));
        }

        private void OnDebugModeChanged(object sender, EventArgs eventArgs)
        {
            bool visible = DebugMode.Value;
            for (int i = 0; i < _debugAttributes.Count; i++)
            {
                _debugAttributes[i].Browsable = visible;
            }

            TryRefreshConfigurationManager();
            if (_log != null)
            {
                _log.LogInfo("AutoKiss Flow Debug Mode: " + (visible ? "enabled" : "disabled") +
                    ". Reopen Configuration Manager if diagnostic entries do not refresh immediately.");
            }
        }

        // Configuration Manager is optional. This best-effort reflection call avoids a hard
        // dependency while allowing debug-only entries to appear or disappear after a toggle.
        private static void TryRefreshConfigurationManager()
        {
            try
            {
                Type managerType = ReflectionAccess.FindLoadedType("ConfigurationManager.ConfigurationManager");
                if (managerType == null)
                {
                    managerType = ReflectionAccess.FindLoadedType("ConfigurationManager.ConfigurationManagerPlugin");
                }
                if (managerType == null)
                {
                    return;
                }

                UnityEngine.Object[] managers = Resources.FindObjectsOfTypeAll(managerType);
                if (managers == null || managers.Length == 0)
                {
                    return;
                }

                string[] methodNames = { "BuildSettingList", "Refresh", "ReloadSettings" };
                for (int i = 0; i < methodNames.Length; i++)
                {
                    MethodInfo method = managerType.GetMethod(methodNames[i],
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null, Type.EmptyTypes, null);
                    if (method != null)
                    {
                        method.Invoke(managers[0], null);
                        return;
                    }
                }
            }
            catch
            {
                // Configuration Manager integration is optional; settings still take effect.
            }
        }
    }

    // Optional metadata consumed by BepInEx.ConfigurationManager without adding a reference
    // to that plugin. The type name and public members intentionally follow its convention.
    internal sealed class ConfigurationManagerAttributes
    {
        public bool? Browsable;
        public string Category;
        public object DefaultValue;
        public bool? HideDefaultButton;
        public bool? HideSettingName;
        public string Description;
        public string DispName;
        public int? Order;
        public bool? ReadOnly;
        public Action<ConfigEntryBase> CustomDrawer;
    }
}
