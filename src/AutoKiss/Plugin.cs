// AutoKiss source file: Plugin.cs
// Purpose: Defines the BepInEx entry point, public configuration enums, and the complete user-facing configuration surface.
// Notes: User-visible defaults and setting order are centralized here to keep configuration behavior predictable.

using System;
#if !SETUP
using System.IO;
#endif
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
#if !SETUP
    // Determines how a game finish action interacts with an automatic kiss.
    internal enum FinishDuringAutoKissBehavior
    {
        AllowFinishAndStopKiss = 0,
        SuppressFinishAndKeepKiss = 1,
        AllowFinishAndKeepKiss = 2,
        RandomPerFinish = 3
    }
#endif

#if SETUP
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

#endif
    // BepInEx entry point. The component forwards Unity lifecycle events to its product-specific session.
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
#if KKS
    [BepInProcess("KoikatsuSunshine")]
#else
    [BepInProcess("Koikatu")]
    [BepInProcess("Koikatsu Party")]
#endif
    public sealed class Plugin : BaseUnityPlugin
    {
#if SETUP
#if KKS
        public const string PluginGuid = "com.autohsetup.kks";
#else
        public const string PluginGuid = "com.autohsetup.kk";
#endif
        public const string PluginName = "AutoHSetup";
#else
#if KKS
        public const string PluginGuid = "com.autokiss.kks.standalone";
#else
        public const string PluginGuid = "com.autokiss.kk.standalone";
#endif
        public const string PluginName = "AutoKiss";
#endif
        public const string PluginVersion = "0.6.0";

        // One session owns all mutable runtime state. Keeping it behind the plugin entry point
        // makes Unity lifecycle cleanup predictable when the plugin or scene is unloaded.
#if SETUP
        private HSceneSetupSession _session;
#else
        private AutoKissSession _session;
#endif

        internal static ManualLogSource LogSource { get; private set; }
        internal static PluginConfig Settings { get; private set; }

        private void Start()
        {
            // Start runs after the loader has initialized its other plugins. This lets us
            // recognize the documented VR mod auto-launch without relying on Awake order.
            if (IsVrLaunch())
            {
                Logger.LogInfo(PluginName + " skipped: VR launch.");
                return;
            }
            LogSource = Logger;
            Settings = new PluginConfig(Config, Logger);

#if KKS
            Logger.LogInfo(PluginName + " v" + PluginVersion + " loaded for Koikatsu Sunshine.");
#else
            Logger.LogInfo(PluginName + " v" + PluginVersion + " loaded for Koikatsu.");
#endif
            CreateSession();
        }

        private void OnEnable()
        {
            CreateSession();
        }

        private void CreateSession()
        {
            if (_session == null && Settings != null)
            {
#if SETUP
                _session = new HSceneSetupSession(Settings, Logger);
#else
                _session = new AutoKissSession(Settings, Logger);
#endif
            }
        }

        private static bool IsVrLaunch()
        {
            foreach (string argument in Environment.GetCommandLineArgs())
            {
                if (String.Equals(argument, "--vr", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
#if KKS
            const string vrGuid = "kks.vr.game";
#else
            const string vrGuid = "kk.vr.game";
#endif
            PluginInfo vrPlugin;
            if (!Chainloader.PluginInfos.TryGetValue(vrGuid, out vrPlugin) || vrPlugin.Instance == null)
            {
                return false;
            }
            // KK/KKS_VR uses this property for its automatic launch when SteamVR is running.
            Type detector = ReflectionAccess.FindLoadedType("VRGIN.Helpers.SteamVRDetector");
            object running = ReflectionAccess.GetStaticMemberValue(detector, "IsRunning");
            return running is bool && (bool)running;
        }

        private void OnDisable()
        {
            DisposeSession();
        }

        private void Update()
        {
            if (_session != null)
            {
                _session.Tick(Time.unscaledDeltaTime);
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
            DisposeSession();
            if (Settings != null)
            {
                Settings = null;
            }
            LogSource = null;
        }

        private void DisposeSession()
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
#if !SETUP
        private const string ModesSection = "02 - Modes";
#endif

#if SETUP
        private const string HSceneSetupSection = "02 - H scene setup";
#endif
#if !SETUP
        private const string FinishSection = "03 - Finish actions";
        private const string DistanceSection = "04 - Distance";
        private const string DetectionSection = "05 - Detection";
        private const string AibuSection = "07 - Aibu";
#endif
#if SETUP
        private const string ShortcutsSection = "03 - Shortcuts";
#else
        private const string ShortcutsSection = "06 - Shortcuts";
        private const string DebugSection = "08 - Debug";
#endif

#if SETUP
        private readonly ManualLogSource _log;
#else
        private ConfigFile _legacyConfig;
#endif

        internal readonly ConfigEntry<bool> Enabled;
#if !SETUP
        internal readonly ConfigEntry<bool> AutoKissEnabled;
        internal readonly ConfigEntry<bool> AlwaysKiss;
#endif
#if !SETUP
        internal readonly ConfigEntry<bool> DebugMode;
#endif

#if !SETUP
        internal readonly ConfigEntry<bool> EnableInAibu;
        internal readonly ConfigEntry<bool> EnableInHoushi;
        internal readonly ConfigEntry<bool> EnableInSonyu;

#endif
        internal readonly ConfigEntry<bool> OpenPanelOnFreeH;
        internal readonly ConfigEntry<bool> ShowPanelIcon;
#if SETUP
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

#endif
#if !SETUP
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

#endif
        internal readonly ConfigEntry<KeyboardShortcut> TogglePanelKey;
#if !SETUP
        internal readonly ConfigEntry<KeyboardShortcut> ToggleAutoKissKey;
        internal readonly ConfigEntry<KeyboardShortcut> ToggleAlwaysKissKey;
        internal readonly ConfigEntry<KeyboardShortcut> ToggleAibuKissModeKey;
        internal readonly ConfigEntry<KeyboardShortcut> ToggleOverlayKey;
        internal readonly ConfigEntry<KeyboardShortcut> CycleTargetKey;
        internal readonly ConfigEntry<KeyboardShortcut> ManualKissKey;

        internal readonly ConfigEntry<bool> Overlay;
#endif
#if !SETUP
        internal readonly ConfigEntry<bool> LogSamples;
        internal readonly ConfigEntry<float> LogIntervalSeconds;
        internal readonly ConfigEntry<float> ScanIntervalSeconds;
        internal readonly ConfigEntry<float> CameraRescanIntervalSeconds;
        internal readonly ConfigEntry<float> ActionBridgeRescanSeconds;
        internal readonly ConfigEntry<float> CompatibilityScanSeconds;
        internal readonly ConfigEntry<float> MouthOffsetX;
        internal readonly ConfigEntry<float> MouthOffsetY;
        internal readonly ConfigEntry<float> MouthOffsetZ;

#endif
        internal PluginConfig(ConfigFile config, ManualLogSource log)
        {
#if SETUP
            _log = log;
            SonyuPositionCatalog.InitializeCache(config == null ? null : config.ConfigFilePath, log);
            HPositionCatalog.InitializeCache(config == null ? null : config.ConfigFilePath, log);
#else
            _legacyConfig = ReadLegacyConfig(config, log);
            if (_legacyConfig != null) config.SaveOnConfigSet = false;
#endif

            // General switches are evaluated before any scene-specific work.
            Enabled = Bind(config, GeneralSection, "Enabled", true,
                "Master switch for " + Plugin.PluginName + ".", 1000);
#if !SETUP
            AutoKissEnabled = Bind(config, GeneralSection, "AutoKissEnabled", true,
                "Enable automatic kissing while the plugin itself remains loaded. AlwaysKiss changes the spatial policy from proximity-triggered behavior to continuous ownership.", 990);
            AlwaysKiss = Bind(config, GeneralSection, "AlwaysKiss", false,
                "Keep automatic kiss ownership active in enabled H modes regardless of camera position, viewport, angles, or distance. Aibu can optionally use the game's dedicated kiss mode via UseAibuKissMode.", 988);
            UseAibuKissMode = Bind(config, GeneralSection, "UseAibuKissMode", true,
                "Use the game's dedicated Aibu kiss mode, including its kiss camera and held native mouth action. Disable this to use the generic AutoKiss trigger path in Aibu.", 985, advanced: true);
#endif

            OpenPanelOnFreeH = Bind(config, GeneralSection, "OpenPanelOnFreeH", true,
#if SETUP
                "Open the settings panel when entering Free H. The panel is unavailable during H gameplay.", 970);
#else
                "Open the settings panel when entering Free H. H gameplay starts with the panel closed.", 970);
#endif
            ShowPanelIcon = Bind(config, GeneralSection, "ShowPanelIcon", true,
                "Show the settings panel icon. When hidden, the panel can still be opened by its configured shortcut.", 960);

#if !SETUP
            DebugMode = Bind(config, GeneralSection, "DebugMode", false,
                "Enable diagnostic tools. Debug settings are available under Advanced settings.", 950);
#endif

#if !SETUP
            // Mode filters apply to both proximity-triggered and continuous automatic kissing.
            EnableInAibu = Bind(config, ModesSection, "EnableInAibu", true,
                "Allow automatic kissing in Aibu mode. Enabled by default. When UseAibuKissMode and AlwaysKiss are both enabled, the dedicated Aibu kiss camera can keep normal H-scene controls unavailable; press F1 to open settings or press the AlwaysKiss shortcut (K by default) to turn AlwaysKiss off.", 900);
            EnableInHoushi = Bind(config, ModesSection, "EnableInHoushi", false,
                "Allow automatic kissing in Houshi modes. Disabled by default.", 890);
            EnableInSonyu = Bind(config, ModesSection, "EnableInSonyu", true,
                "Allow automatic kissing in Sonyu modes.", 880);
#endif

#if SETUP
            // Initial location is a
            // preference, while a concrete H position can move the scene through the game's normal
            // ChangeCategory path to the nearest compatible H point. Special/multi-partner contexts
            // are left unchanged.
            OverrideInitialHLocation = Bind(config, HSceneSetupSection, "OverrideInitialHLocation", true,
                "Use InitialHLocationCategory and InitialHLocationNumber together as the preferred starting H point in eligible normal one-to-one H scenes. The type selects the HPointMove location category and the two-digit number selects the zero-based point within that category. A concrete InitialHPosition takes priority when the selected location cannot run it.", 900);
            InitialHLocationCategory = Bind(config, HSceneSetupSection, "InitialHLocationCategory", HPointCategoryCatalog.DefaultUiValue,
                "Preferred semantic H-point category, such as Laying, Standing, or Wall.", 890,
                new AcceptableValueList<string>(HPointCategoryCatalog.NamedUiValues));
            InitialHLocationNumber = Bind(config, HSceneSetupSection, "InitialHLocationNumber", HPointCategoryCatalog.DefaultNumberUiValue,
                "Preferred two-digit HPointMove point number (00-29). The number is the zero-based ordinal among H points in InitialHLocationCategory, following the game's native H-point list order.", 880,
                new AcceptableValueList<string>(HPointCategoryCatalog.NumberUiValues));

            OverrideInitialHPosition = Bind(config, HSceneSetupSection, "OverrideInitialHPosition", false,
                "Override the game's initial Aibu/Houshi/Sonyu position. Position availability depends on the H point. AutoHSetup first tries to move to the nearest compatible H point using the active game's H-point data, then requests the exact position. KKS can additionally fall through to its native MovePointByChangeAnim path. InitialHPositionFallback is used only when the preferred position cannot be resolved/used.", 850);
            InitialHPosition = Bind(config, HSceneSetupSection, "InitialHPosition", HPositionCatalog.GameDefaultKey,
                "Initial H position. Configuration Manager discovers Aibu, Houshi, and Sonyu positions from the installed game and stores a stable mode:id key. The selected position takes priority over the preferred InitialHLocationCategory/InitialHLocationNumber pair when they are incompatible.", 840, null,
                delegate(ConfigEntryBase entry) { HPositionSelector.Draw(entry, _log); }, "InitialHPosition");
            InitialHPositionFallback = Bind(config, HSceneSetupSection, "InitialHPositionFallback", AutoKiss.InitialHPositionFallback.GameDefault,
                "Used only when the selected initial position cannot be provided by any compatible H point on the current map. Keep the game's position or use the first available position in the selected mode.", 830);

            OverrideInitialFemaleClothes = Bind(config, HSceneSetupSection, "OverrideInitialFemaleClothes", true,
                "Override the primary female character's initial clothing states for eligible normal one-to-one H scenes. The selected coordinate/card itself is not modified.", 820);
            InitialFemaleClothesPreset = Bind(config, HSceneSetupSection, "InitialFemaleClothesPreset", InitialFemaleClothesPresets.Half1,
                "Choose Game Default, Dressed (all State 0), Half 1 (all State 1), Half 2 (all State 2), Undressed (all State 3), or Custom. If a requested state is unsupported by an item, the next higher supported state is used; if none is higher, the highest supported state is used.", 810,
                new AcceptableValueList<string>(InitialFemaleClothesPresets.Values));
            CustomInitialFemaleTopState = Bind(config, HSceneSetupSection, "CustomInitialFemaleTopState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Top; GameDefault leaves this slot unchanged.", 800);
            CustomInitialFemaleBottomState = Bind(config, HSceneSetupSection, "CustomInitialFemaleBottomState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Bottom; GameDefault leaves this slot unchanged.", 790);
            CustomInitialFemaleBraState = Bind(config, HSceneSetupSection, "CustomInitialFemaleBraState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Bra; GameDefault leaves this slot unchanged.", 780);
            CustomInitialFemaleShortsState = Bind(config, HSceneSetupSection, "CustomInitialFemaleShortsState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Shorts; GameDefault leaves this slot unchanged.", 770);
            CustomInitialFemaleGlovesState = Bind(config, HSceneSetupSection, "CustomInitialFemaleGlovesState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Gloves; GameDefault leaves this slot unchanged.", 760);
            CustomInitialFemalePantyhoseState = Bind(config, HSceneSetupSection, "CustomInitialFemalePantyhoseState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Pantyhose; GameDefault leaves this slot unchanged.", 750);
            CustomInitialFemaleSocksState = Bind(config, HSceneSetupSection, "CustomInitialFemaleSocksState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for Socks; GameDefault leaves this slot unchanged.", 740);
            CustomInitialFemaleIndoorShoesState = Bind(config, HSceneSetupSection, "CustomInitialFemaleIndoorShoesState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for indoor shoes; GameDefault leaves this slot unchanged.", 730);
            CustomInitialFemaleOutdoorShoesState = Bind(config, HSceneSetupSection, "CustomInitialFemaleOutdoorShoesState", AutoKiss.InitialFemaleClothesState.GameDefault,
                "Used only when InitialFemaleClothesPreset is Custom. Clothing state for outdoor shoes; GameDefault leaves this slot unchanged.", 720);

            AutoTransitionAibuToSonyu = Bind(config, HSceneSetupSection, "AutoTransitionAibuToSonyu", true,
                "When the final initial H mode is Aibu, change to Sonyu once after the configured delay. Leaving Aibu before the timer expires cancels the transition for that H scene.", 690, displayName: "Auto transition: Aibu (Tease) -> Sonyu (Insert)");
            AibuToSonyuDelaySeconds = Bind(config, HSceneSetupSection, "AibuToSonyuDelaySeconds", 10.0f,
                "Seconds to remain in the initial Aibu mode before AutoTransitionAibuToSonyu requests Sonyu. The timer pauses while a settings UI has input priority.", 680, new AcceptableValueRange<float>(0.0f, 300.0f), displayName: "Aibu (Tease) to Sonyu (Insert) delay");
            SonyuTargetPosition = Bind(config, HSceneSetupSection, "SonyuTargetPositionId", SonyuPositionCatalog.MissionaryAutoId,
                "Preferred Sonyu position for the delayed Aibu-to-Sonyu transition. AutoHSetup first tries to move to the nearest compatible H point before requesting the exact Sonyu position; KKS can additionally use its native MovePointByChangeAnim path. SonyuPositionFallback remains the final fallback.", 670, null,
                delegate(ConfigEntryBase entry) { SonyuPositionSelector.Draw(entry, _log); }, "Sonyu (Insert) target position");
            SonyuPositionFallback = Bind(config, HSceneSetupSection, "SonyuPositionFallback", AutoKiss.SonyuPositionFallback.FirstAvailableSonyu,
                "Used only when no compatible H point on the current map can provide the preferred Sonyu position. Choose the first available Sonyu position or cancel the transition.", 660, displayName: "Sonyu (Insert) position fallback");
            ShowAibuToSonyuCountdown = Bind(config, HSceneSetupSection, "ShowAibuToSonyuCountdown", true,
                "Show an on-screen countdown while the Aibu-to-Sonyu timer is active. Enabled by default so automatic transitions are visible and predictable.", 650, displayName: "Show Aibu (Tease) to Sonyu (Insert) countdown");
            AibuToSonyuCountdownStyle = Bind(config, HSceneSetupSection, "AibuToSonyuCountdownStyle", AutoKiss.AibuToSonyuCountdownStyle.ProgressBarAndSeconds,
                "Choose whether the Aibu-to-Sonyu countdown shows seconds, a progress bar, or both.", 640, displayName: "Aibu (Tease) to Sonyu (Insert) countdown style");

#endif
#if !SETUP
            // Finish policy is separate from proximity so users can choose how game finish
            // transitions interact with a currently active automatic kiss.
            FinishDuringAutoKiss = Bind(config, FinishSection, "FinishDuringAutoKiss",
                FinishDuringAutoKissBehavior.AllowFinishAndStopKiss,
                "Choose how OLoop, sameW, sameS, inside, outside, and orgW interact with AutoKiss. RandomPerFinish selects one of the other three policies for each finish sequence.", 850);
            FinishRequestConfirmSeconds = Bind(config, FinishSection, "FinishRequestConfirmSeconds", 1.00f,
                "Cancel an unconfirmed finish edge after this time when no finish animation or Houshi rePlay follows.", 840, new AcceptableValueRange<float>(0.0f, 10.0f));
            FinishReturnStableSeconds = Bind(config, FinishSection, "FinishReturnStableSeconds", 0.20f,
                "Time for which the normal post-finish animation must be stable before AutoKiss is unblocked.", 830, new AcceptableValueRange<float>(0.0f, 5.0f));

            // Distance settings define the physical/optical envelope. Optical distance is the
            // default because camera mods commonly change FOV without moving the Camera transform.
            UseWorldDistance = Bind(config, DistanceSection, "UseWorldDistance", false,
                "Include world-space distance in proximity decisions. When enabled, entry and continuation use the smaller of world and optical distance.", 800);
            StartDistance = Bind(config, DistanceSection, "StartDistance", 0.20f,
                "Maximum trigger distance that may begin a kiss, in metres.", 790, new AcceptableValueRange<float>(0.01f, 3.00f));
            EndDistance = Bind(config, DistanceSection, "EndDistance", 0.40f,
                "Distance threshold for ending a kiss, in metres. Normally keep this above StartDistance.", 780, new AcceptableValueRange<float>(0.01f, 5.00f));
            ReferenceFov = Bind(config, DistanceSection, "ReferenceFov", 60.0f,
                "Reference vertical field of view used to calculate optical distance.", 770, new AcceptableValueRange<float>(1.0f, 179.0f));

            // Detection settings add temporal, viewport, and angular guards around raw distance.
            MinimumCameraDepth = Bind(config, DetectionSection, "MinimumCameraDepth", 0.08f,
                "Require the mouth target to remain this far in front of the active camera.", 700, new AcceptableValueRange<float>(0.0f, 2.0f));
            EnterHoldSeconds = Bind(config, DetectionSection, "EnterHoldSeconds", 0.25f,
                "Time for which every entry condition must remain true before the first kiss begins.", 690, new AcceptableValueRange<float>(0.0f, 5.0f));
            ExitGraceSeconds = Bind(config, DetectionSection, "ExitGraceSeconds", 0.15f,
                "Time for which an exit condition must remain true before the kiss ends.", 680, new AcceptableValueRange<float>(0.0f, 5.0f));
            CooldownSeconds = Bind(config, DetectionSection, "CooldownSeconds", 0.35f,
                "Cleanup delay after a stop before normal entry detection resumes.", 670, new AcceptableValueRange<float>(0.0f, 10.0f));
            ContinueAcrossPositionChanges = Bind(config, DetectionSection, "ContinueAcrossPositionChanges", true,
                "Keep or immediately restore AutoKiss after a position change when the mouth still satisfies the start envelope.", 660);
            ViewportMarginX = Bind(config, DetectionSection, "ViewportMarginX", 0.15f,
                "Horizontal fraction excluded from each edge of the entry area.", 650, new AcceptableValueRange<float>(0.0f, 0.49f));
            ViewportMarginY = Bind(config, DetectionSection, "ViewportMarginY", 0.08f,
                "Vertical fraction excluded from each edge of the entry area.", 640, new AcceptableValueRange<float>(0.0f, 0.49f));
            ActiveViewportOverscanX = Bind(config, DetectionSection, "ActiveViewportOverscanX", 0.20f,
                "While kissing, allow the mouth this fraction beyond the left or right edge.", 630, new AcceptableValueRange<float>(0.0f, 2.0f));
            ActiveViewportOverscanY = Bind(config, DetectionSection, "ActiveViewportOverscanY", 0.25f,
                "While kissing, allow the mouth this fraction beyond the top or bottom edge.", 620, new AcceptableValueRange<float>(0.0f, 2.0f));
            EnterLookAngle = Bind(config, DetectionSection, "EnterLookAngle", 25.0f,
                "Maximum angle between camera forward and the mouth at entry.", 610, new AcceptableValueRange<float>(0.0f, 180.0f));
            EnterFaceAngle = Bind(config, DetectionSection, "EnterFaceAngle", 55.0f,
                "Maximum front-of-face angle at entry.", 600, new AcceptableValueRange<float>(0.0f, 180.0f));
            ExitLookAngle = Bind(config, DetectionSection, "ExitLookAngle", 45.0f,
                "Look-angle limit while a plugin-started kiss remains active.", 590, new AcceptableValueRange<float>(0.0f, 180.0f));
            ExitFaceAngle = Bind(config, DetectionSection, "ExitFaceAngle", 85.0f,
                "Front-of-face angle limit while a plugin-started kiss remains active.", 580, new AcceptableValueRange<float>(0.0f, 180.0f));

#endif
            // AlwaysKiss has an escape key by default because dedicated Aibu kiss mode can own
            // the normal H-scene cursor until the continuous kiss policy is disabled.
            TogglePanelKey = Bind(config, ShortcutsSection, "TogglePanelKey",
                new KeyboardShortcut(KeyCode.None), "Open or close the in-game settings panel. Takes priority over other shortcuts on supported screens.", 70);
#if !SETUP
            ToggleAutoKissKey = Bind(config, ShortcutsSection, "ToggleAutoKissKey",
                new KeyboardShortcut(KeyCode.None), "Toggle automatic kissing at runtime, including AlwaysKiss mode.", 60);
            ToggleAlwaysKissKey = Bind(config, ShortcutsSection, "ToggleAlwaysKissKey",
                new KeyboardShortcut(KeyCode.K), "Toggle AlwaysKiss. Turning it off also releases the current AutoKiss-owned kiss so normal H-scene controls can recover.", 50);
            ToggleAibuKissModeKey = Bind(config, ShortcutsSection, "ToggleAibuKissModeKey",
                new KeyboardShortcut(KeyCode.None), "Toggle use of the game's dedicated Aibu kiss mode. Not assigned by default.", 40, advanced: true);

            // Aibu recovery is conservative: only a captured item from the same context is restored.
            RestoreAibuContext = Bind(config, AibuSection, "RestoreAibuContext", true,
                "Capture the previous Aibu item and restore it after an AutoKiss action ends.", 30, advanced: true);
            RestartAibuItem = Bind(config, AibuSection, "RestartAibuItem", true,
                "Restart the captured Aibu item when the relevant HandCtrl method is available.", 29, advanced: true);
            BlockExistingMouthAction = Bind(config, AibuSection, "BlockExistingMouthAction", true,
                "Do not start AutoKiss while another mouth action is already selected.", 28, advanced: true);
            AibuRestoreDelaySeconds = Bind(config, AibuSection, "RestoreDelaySeconds", 0.12f,
                "Delay after vanilla kiss cleanup before restoring the previous Aibu item.", 27, new AcceptableValueRange<float>(0.0f, 5.0f), advanced: true);

            // Debug-only shortcuts live with the other diagnostic settings so the shortcuts section never
            // changes shape when Debug Mode is toggled.
            ToggleOverlayKey = Bind(config, DebugSection, "ToggleOverlayKey",
                new KeyboardShortcut(KeyCode.None), "Toggle the diagnostic overlay. Available only in Debug Mode.", 130, advanced: true);
            CycleTargetKey = Bind(config, DebugSection, "CycleTargetKey",
                new KeyboardShortcut(KeyCode.None), "Cycle the selected female target when more than one is present. Available only in Debug Mode.", 120, advanced: true);
            ManualKissKey = Bind(config, DebugSection, "ManualKissKey",
                new KeyboardShortcut(KeyCode.None), "Manually start or stop the kiss engine for testing. Available only in Debug Mode.", 110, advanced: true);

            // Diagnostic settings are always available under Advanced settings.
            Overlay = Bind(config, DebugSection, "Overlay", true,
                "Show the diagnostic overlay. Debug Mode must also be enabled.", 100, advanced: true);
            LogSamples = Bind(config, DebugSection, "LogSamples", true,
                "Write diagnostic summaries to the BepInEx log.", 90, advanced: true);
            LogIntervalSeconds = Bind(config, DebugSection, "LogIntervalSeconds", 1.0f,
                "Interval for periodic diagnostic log entries.", 80, new AcceptableValueRange<float>(0.1f, 60.0f), advanced: true);
            ScanIntervalSeconds = Bind(config, DebugSection, "SceneScanIntervalSeconds", 0.75f,
                "Interval for validating the cached H-scene context.", 70, new AcceptableValueRange<float>(0.1f, 10.0f), advanced: true);
            CameraRescanIntervalSeconds = Bind(config, DebugSection, "CameraRescanIntervalSeconds", 0.35f,
                "Interval for checking whether the cached gameplay camera needs re-resolution.", 60, new AcceptableValueRange<float>(0.1f, 10.0f), advanced: true);
            ActionBridgeRescanSeconds = Bind(config, DebugSection, "ActionBridgeRescanSeconds", 0.50f,
                "Interval for validating the cached HandCtrl/HFlag context. Full discovery runs only after invalidation.", 50, new AcceptableValueRange<float>(0.1f, 10.0f), advanced: true);
            CompatibilityScanSeconds = Bind(config, DebugSection, "CompatibilityScanSeconds", 0.75f,
                "Interval for reading optional-plugin runtime state. Reflection discovery is cached.", 40, new AcceptableValueRange<float>(0.1f, 10.0f), advanced: true);
            MouthOffsetX = Bind(config, DebugSection, "PlayerMouthOffsetX", 0.00f,
                "Virtual player-mouth horizontal offset from the active camera, in metres.", 30, new AcceptableValueRange<float>(-2.0f, 2.0f), advanced: true);
            MouthOffsetY = Bind(config, DebugSection, "PlayerMouthOffsetY", -0.10f,
                "Virtual player-mouth vertical offset from the active camera, in metres.", 20, new AcceptableValueRange<float>(-2.0f, 2.0f), advanced: true);
            MouthOffsetZ = Bind(config, DebugSection, "PlayerMouthOffsetZ", 0.02f,
                "Virtual player-mouth forward offset from the active camera, in metres.", 10, new AcceptableValueRange<float>(-2.0f, 2.0f), advanced: true);

            if (_legacyConfig != null)
            {
                _legacyConfig = null;
                config.SaveOnConfigSet = true;
                config.Save();
                log.LogInfo("Imported retained v0.5.0 AutoKiss settings.");
            }
#endif
        }

#if !SETUP
        private static ConfigFile ReadLegacyConfig(ConfigFile config, ManualLogSource log)
        {
            if (File.Exists(config.ConfigFilePath)) return null;
#if KKS
            const string legacyName = "com.autokiss.kks.cfg";
#else
            const string legacyName = "com.autokiss.kk.cfg";
#endif
            string path = Path.Combine(Path.GetDirectoryName(config.ConfigFilePath), legacyName);
            if (!File.Exists(path)) return null;
            try
            {
                ConfigFile legacy = new ConfigFile(path, false);
                legacy.SaveOnConfigSet = false;
                return legacy;
            }
            catch (Exception ex)
            {
                log.LogWarning("Could not read the v0.5.0 AutoKiss config; using defaults (" + ex.GetType().Name + ").");
                return null;
            }
        }

        private static string LegacySection(string section)
        {
            switch (section)
            {
                case GeneralSection: return "01 - General";
                case ModesSection: return "02 - Modes";
                case FinishSection: return "04 - Finish actions";
                case DistanceSection: return "05 - Distance";
                case DetectionSection: return "06 - Detection";
                case ShortcutsSection: return "10 - Shortcuts";
                case AibuSection: return "07 - Aibu";
                case DebugSection: return "11 - Debug";
                default: throw new ArgumentException("Unknown AutoKiss config section.", "section");
            }
        }

        internal Vector3 PlayerMouthOffset
        {
            get { return new Vector3(MouthOffsetX.Value, MouthOffsetY.Value, MouthOffsetZ.Value); }
        }

#endif
        private ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            int order,
            AcceptableValueBase acceptableValues = null,
            Action<ConfigEntryBase> customDrawer = null,
            string displayName = null,
            bool advanced = false)
        {
            ConfigurationManagerAttributes attributes = new ConfigurationManagerAttributes
            {
                Order = order,
                Category = key == "Enabled" ? String.Empty : section,
                IsAdvanced = advanced,
                Browsable = true,
                DispName = String.IsNullOrEmpty(displayName) ? key : displayName,
                CustomDrawer = customDrawer
            };

            ConfigEntry<T> entry = config.Bind(section, key, defaultValue,
                new ConfigDescription(description, acceptableValues, attributes));
#if !SETUP
            if (_legacyConfig != null && key != "TogglePanelKey")
            {
                string legacySection = LegacySection(section);
                string legacyKey = key;
                if (key == "OpenPanelOnFreeH" || key == "ShowPanelIcon")
                {
                    legacySection = "03 - H scene flow";
                    legacyKey = "ShowPreHSettingsPanel";
                }
                entry.Value = _legacyConfig.Bind(legacySection, legacyKey, defaultValue,
                    new ConfigDescription(description, acceptableValues)).Value;
            }
#endif
            return entry;
        }


    }

    // Optional metadata consumed by BepInEx.ConfigurationManager without adding a reference
    // to that plugin. The type name and public members intentionally follow its convention.
    internal sealed class ConfigurationManagerAttributes
    {
        public bool? Browsable;
        public string Category;
        public bool? IsAdvanced;
        public string DispName;
        public int? Order;
        public Action<ConfigEntryBase> CustomDrawer;
    }
}
