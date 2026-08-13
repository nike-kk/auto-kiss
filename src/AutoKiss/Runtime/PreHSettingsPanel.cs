// AutoKiss Flow source file: PreHSettingsPanel.cs
// Purpose: Exposes frequently changed AutoKiss Flow settings on the Free H setup screen and during non-VR H scenes.
// Notes: The panel edits the same BepInEx ConfigEntry values as Configuration Manager; it owns no duplicate state.

using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    internal sealed class PreHSettingsPanel : IDisposable
    {
        private enum PanelSurface
        {
            None = 0,
            FreeH = 1,
            HScene = 2
        }

        private const int WindowId = 19560813;
        private const float WindowWidth = 440f;
        private const float IconSize = 42f;
        private const int PageSize = 8;

        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private Rect _windowRect;
        private PanelSurface _surface;
        private bool _expanded = true;
        private bool _positionExpanded;
        private int _positionPage;
        private bool _sonyuExpanded;
        private int _sonyuPage;
        private string _openDropdown = "";
        private Vector2 _dropdownScroll = Vector2.zero;
        private Vector2 _panelScroll = Vector2.zero;
        private bool _positionInitialized;
        private ConfigEntry<KeyboardShortcut> _shortcutCapture;
        private Texture2D _windowBackground;
        private Texture2D _iconBackground;
        private Texture2D _transparentIconBackground;
        private Texture2D _sectionHeaderBackground;
        private GUIStyle _windowStyle;
        private GUIStyle _iconStyle;
        private GUIStyle _hoverOnlyIconStyle;
        private GUIStyle _sectionHeaderStyle;
        private bool _disposed;

        internal PreHSettingsPanel(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
        }

        internal bool IsCapturingShortcut
        {
            get { return !_disposed && _shortcutCapture != null; }
        }

        internal bool IsPointerBlocking
        {
            get
            {
                if (_disposed)
                {
                    return false;
                }

                PanelSurface surface = GetCurrentSurface();
                UpdateSurface(surface);
                if (surface == PanelSurface.None)
                {
                    return false;
                }

                Vector3 raw = Input.mousePosition;
                Vector2 guiPoint = new Vector2(raw.x, Screen.height - raw.y);
                if (GetIconRect().Contains(guiPoint))
                {
                    // In the H scene the collapsed icon is intentionally hover-only. Merely moving
                    // the pointer over that invisible hotspot must not interrupt an active kiss; only
                    // the click that opens it receives input priority.
                    return surface != PanelSurface.HScene || _expanded || IsAnyMouseButtonDown();
                }
                return _expanded && _positionInitialized && _windowRect.Contains(guiPoint);
            }
        }

        // Best-effort protection for the game's legacy input path. IMGUI also consumes the mouse
        // event in Draw(), but KKS uses a mix of IMGUI/uGUI/legacy input, so clearing a click while
        // the pointer is over this panel reduces click-through without installing broad game patches.
        internal void SuppressUnderlyingLegacyClick()
        {
            if (!IsPointerBlocking)
            {
                return;
            }

            try
            {
                if (IsAnyMouseButtonDown())
                {
                    Input.ResetInputAxes();
                }
            }
            catch
            {
                // Input suppression is best-effort. The panel remains usable if a game/Unity build
                // does not permit ResetInputAxes at this point in the frame.
            }
        }

        internal void Draw()
        {
            if (_disposed)
            {
                return;
            }

            PanelSurface surface = GetCurrentSurface();
            UpdateSurface(surface);
            if (surface == PanelSurface.None)
            {
                return;
            }

            EnsureStyles();
            ProcessShortcutCapture();

            Rect iconRect = GetIconRect();
            string iconText = _expanded ? "AK-" : "AK+";
            GUIStyle iconStyle = surface == PanelSurface.HScene && !_expanded
                ? _hoverOnlyIconStyle
                : _iconStyle;
            if (GUI.Button(iconRect, iconText, iconStyle))
            {
                _expanded = !_expanded;
                CloseTransientControls();
            }

            if (_expanded)
            {
                EnsureWindowPosition();
                ClampWindowToScreen();
                _windowRect = GUI.Window(
                    WindowId,
                    _windowRect,
                    DrawWindow,
                    "AutoKiss Flow - H setup",
                    _windowStyle);
            }

            ConsumePointerEvent();
        }

        private PanelSurface GetCurrentSurface()
        {
            if (_config == null || !_config.ShowPreHSettingsPanel.Value)
            {
                return PanelSurface.None;
            }

            string scene = RuntimeUtil.GetActiveSceneName();
            if (String.Equals(scene, "FreeH", StringComparison.OrdinalIgnoreCase))
            {
                return PanelSurface.FreeH;
            }

            // During KKS H scenes the active scene often becomes the additive map scene (for example
            // ShowerRoom), so active-scene-name matching alone is not reliable. H/HProc remain loaded
            // as the H-scene shell and are cheap to query through RuntimeUtil's cached reflection path.
            if (RuntimeUtil.IsSceneLoaded("H") || RuntimeUtil.IsSceneLoaded("HProc"))
            {
                return PanelSurface.HScene;
            }

            return PanelSurface.None;
        }

        private void UpdateSurface(PanelSurface surface)
        {
            if (_surface == surface)
            {
                return;
            }

            _surface = surface;
            _positionInitialized = false;
            _panelScroll = Vector2.zero;
            CloseTransientControls();

            if (surface == PanelSurface.FreeH)
            {
                _expanded = true;
            }
            else if (surface == PanelSurface.HScene)
            {
                // Free H remains immediately visible, while entering the actual H scene starts with
                // only the invisible top-right hotspot requested for unobtrusive runtime access.
                _expanded = false;
            }
        }

        private void CloseTransientControls()
        {
            _positionExpanded = false;
            _sonyuExpanded = false;
            _openDropdown = "";
            _shortcutCapture = null;
        }

        private static bool IsAnyMouseButtonDown()
        {
            try
            {
                return Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
            }
            catch
            {
                return false;
            }
        }

        private static Rect GetIconRect()
        {
            return new Rect(
                Mathf.Max(8f, Screen.width - IconSize - 14f),
                14f,
                IconSize,
                IconSize);
        }

        private void EnsureWindowPosition()
        {
            if (_positionInitialized)
            {
                return;
            }

            _positionInitialized = true;
            float height = Mathf.Max(220f, Mathf.Min(700f, Screen.height - 86f));
            float x = Mathf.Max(8f, Screen.width - WindowWidth - 18f);
            _windowRect = new Rect(x, 62f, WindowWidth, height);
        }

        private void ClampWindowToScreen()
        {
            float maxX = Mathf.Max(0f, Screen.width - _windowRect.width);
            float maxY = Mathf.Max(0f, Screen.height - 36f);
            _windowRect.x = Mathf.Clamp(_windowRect.x, 0f, maxX);
            _windowRect.y = Mathf.Clamp(_windowRect.y, 0f, maxY);
            _windowRect.height = Mathf.Max(180f, Mathf.Min(_windowRect.height, Screen.height - _windowRect.y - 8f));
        }

        private void EnsureStyles()
        {
            if (_windowStyle == null)
            {
                _windowBackground = CreateSolidTexture(new Color(0.07f, 0.07f, 0.07f, 0.96f));
                _windowStyle = new GUIStyle(GUI.skin.window);
                ApplyBackground(_windowStyle, _windowBackground);
                _windowStyle.padding = new RectOffset(12, 12, 24, 10);
            }

            if (_sectionHeaderStyle == null)
            {
                // Section headers need visible separation from the nearly black panel background.
                _sectionHeaderBackground = CreateSolidTexture(new Color(0.18f, 0.18f, 0.18f, 0.98f));
                _sectionHeaderStyle = new GUIStyle(GUI.skin.box);
                ApplyBackground(_sectionHeaderStyle, _sectionHeaderBackground);
                _sectionHeaderStyle.alignment = TextAnchor.MiddleLeft;
                _sectionHeaderStyle.fontStyle = FontStyle.Bold;
                _sectionHeaderStyle.normal.textColor = Color.white;
                _sectionHeaderStyle.hover.textColor = Color.white;
                _sectionHeaderStyle.active.textColor = Color.white;
                _sectionHeaderStyle.focused.textColor = Color.white;
                _sectionHeaderStyle.onNormal.textColor = Color.white;
                _sectionHeaderStyle.onHover.textColor = Color.white;
                _sectionHeaderStyle.onActive.textColor = Color.white;
                _sectionHeaderStyle.onFocused.textColor = Color.white;
                _sectionHeaderStyle.padding = new RectOffset(8, 8, 4, 4);
                _sectionHeaderStyle.margin = new RectOffset(0, 0, 4, 2);
            }

            if (_iconStyle == null)
            {
                _iconBackground = CreateSolidTexture(new Color(0.06f, 0.06f, 0.06f, 0.97f));
                _transparentIconBackground = CreateSolidTexture(new Color(0f, 0f, 0f, 0f));
                _iconStyle = new GUIStyle(GUI.skin.button);
                ApplyBackground(_iconStyle, _iconBackground);
                _iconStyle.alignment = TextAnchor.MiddleCenter;
                _iconStyle.fontStyle = FontStyle.Bold;
                _iconStyle.fontSize = 13;

                _hoverOnlyIconStyle = new GUIStyle(_iconStyle);
                MakeStateTransparent(_hoverOnlyIconStyle.normal, _transparentIconBackground);
                MakeStateTransparent(_hoverOnlyIconStyle.focused, _transparentIconBackground);
                MakeStateTransparent(_hoverOnlyIconStyle.onNormal, _transparentIconBackground);
                MakeStateTransparent(_hoverOnlyIconStyle.onFocused, _transparentIconBackground);
            }
        }

        private static Texture2D CreateSolidTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        private static void ApplyBackground(GUIStyle style, Texture2D texture)
        {
            style.normal.background = texture;
            style.hover.background = texture;
            style.active.background = texture;
            style.focused.background = texture;
            style.onNormal.background = texture;
            style.onHover.background = texture;
            style.onActive.background = texture;
            style.onFocused.background = texture;
        }

        private static void MakeStateTransparent(GUIStyleState state, Texture2D background)
        {
            state.background = background;
            state.textColor = Color.clear;
        }

        private void ConsumePointerEvent()
        {
            Event current = Event.current;
            if (current == null)
            {
                return;
            }

            EventType type = current.type;
            if (type != EventType.MouseDown && type != EventType.MouseUp &&
                type != EventType.MouseDrag && type != EventType.ScrollWheel)
            {
                return;
            }

            Vector2 point = current.mousePosition;
            bool inside = GetIconRect().Contains(point) ||
                (_expanded && _positionInitialized && _windowRect.Contains(point));
            if (inside)
            {
                current.Use();
            }
        }

        private void DrawWindow(int id)
        {
            _panelScroll = GUILayout.BeginScrollView(_panelScroll, false, true);

            DrawSectionHeader("Kiss");
            DrawBool(_config.AutoKissEnabled, "AutoKiss");
            DrawBool(_config.AlwaysKiss, "Always Kiss");
            DrawFinishBehaviorDropdown();

            DrawSectionHeader("Enable AutoKiss in");
            DrawBool(_config.EnableInAibu, "Aibu (Tease)");
            DrawBool(_config.EnableInHoushi, "Houshi (Serv)");
            DrawBool(_config.EnableInSonyu, "Sonyu (Insert)");

            DrawSectionHeader("Initial H location");
            DrawBool(_config.OverrideInitialHLocation, "Override initial location");
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && _config.OverrideInitialHLocation.Value;
            DrawStringDropdown(
                "Location type",
                _config.InitialHLocationCategory,
                HPointCategoryCatalog.NamedUiValues,
                "location-type");
            DrawStringDropdown(
                "Location number",
                _config.InitialHLocationNumber,
                HPointCategoryCatalog.NumberUiValues,
                "location-number");
            GUI.enabled = previousEnabled;

            DrawSectionHeader("Initial H position");
            DrawBool(_config.OverrideInitialHPosition, "Override initial position");
            previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && _config.OverrideInitialHPosition.Value;
            DrawHPositionSelector();
            GUI.enabled = previousEnabled;

            DrawSectionHeader("Initial clothes");
            DrawBool(_config.OverrideInitialFemaleClothes, "Override initial clothes");
            previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && _config.OverrideInitialFemaleClothes.Value;
            DrawStringDropdown(
                "Clothes preset",
                _config.InitialFemaleClothesPreset,
                InitialFemaleClothesPresets.Values,
                "clothes-preset");
            GUI.enabled = previousEnabled;

            DrawSectionHeader("Aibu -> Sonyu");
            DrawBool(_config.AutoTransitionAibuToSonyu, "Auto transition");
            previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && _config.AutoTransitionAibuToSonyu.Value;
            DrawDelay();
            DrawSonyuSelector();
            DrawBool(_config.ShowAibuToSonyuCountdown, "Show countdown");
            GUI.enabled = previousEnabled;

            DrawSectionHeader("Shortcuts");
            DrawShortcut(
                _config.ToggleAutoKissKey,
                "Toggle AutoKiss",
                new KeyboardShortcut(KeyCode.None));
            DrawShortcut(
                _config.ToggleAlwaysKissKey,
                "Toggle Always Kiss",
                new KeyboardShortcut(KeyCode.K));
            DrawShortcut(
                _config.ToggleAibuKissModeKey,
                "Toggle Aibu kiss mode",
                new KeyboardShortcut(KeyCode.None));
            if (_shortcutCapture != null)
            {
                GUILayout.Label("Press a key (hold Ctrl/Alt/Shift for modifiers). Esc cancels; Backspace/Delete clears the binding.");
            }

            GUILayout.Space(6f);
            GUILayout.Label("Changes are saved to the same AutoKiss Flow settings used by Configuration Manager.");

            GUILayout.EndScrollView();
            GUI.DragWindow(new Rect(0f, 0f, WindowWidth - 4f, 24f));
        }

        private void DrawSectionHeader(string text)
        {
            GUILayout.Label(text, _sectionHeaderStyle, GUILayout.ExpandWidth(true));
        }

        private static void DrawBool(ConfigEntry<bool> entry, string label)
        {
            bool next = GUILayout.Toggle(entry.Value, label);
            if (next != entry.Value)
            {
                entry.Value = next;
            }
        }

        private void DrawShortcut(
            ConfigEntry<KeyboardShortcut> entry,
            string label,
            KeyboardShortcut defaultValue)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(150f));

            bool capturing = System.Object.ReferenceEquals(_shortcutCapture, entry);
            string buttonText = capturing ? "Press key..." : FormatShortcut(entry.Value);
            if (GUILayout.Button(buttonText, GUILayout.ExpandWidth(true)))
            {
                _shortcutCapture = entry;
                _openDropdown = "";
                _positionExpanded = false;
                _sonyuExpanded = false;
            }

            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !ShortcutEquals(entry.Value, defaultValue);
            if (GUILayout.Button("Reset", GUILayout.Width(52f)))
            {
                entry.Value = defaultValue;
                if (capturing)
                {
                    _shortcutCapture = null;
                }
            }
            GUI.enabled = previousEnabled;
            GUILayout.EndHorizontal();
        }

        private static string FormatShortcut(KeyboardShortcut shortcut)
        {
            return shortcut.MainKey == KeyCode.None ? "Not Set" : shortcut.ToString();
        }

        private static bool ShortcutEquals(KeyboardShortcut left, KeyboardShortcut right)
        {
            return left.MainKey == right.MainKey &&
                String.Equals(left.ToString(), right.ToString(), StringComparison.Ordinal);
        }

        private void ProcessShortcutCapture()
        {
            if (_shortcutCapture == null)
            {
                return;
            }

            try
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    _shortcutCapture = null;
                    return;
                }
                if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Delete))
                {
                    _shortcutCapture.Value = new KeyboardShortcut(KeyCode.None);
                    _shortcutCapture = null;
                    return;
                }
                if (!Input.anyKeyDown)
                {
                    return;
                }

                KeyCode mainKey = FindPressedMainKey();
                if (mainKey == KeyCode.None)
                {
                    return;
                }

                List<KeyCode> modifiers = new List<KeyCode>();
                AddHeldModifier(modifiers, KeyCode.LeftControl);
                AddHeldModifier(modifiers, KeyCode.RightControl);
                AddHeldModifier(modifiers, KeyCode.LeftAlt);
                AddHeldModifier(modifiers, KeyCode.RightAlt);
                AddHeldModifier(modifiers, KeyCode.LeftShift);
                AddHeldModifier(modifiers, KeyCode.RightShift);

                _shortcutCapture.Value = new KeyboardShortcut(mainKey, modifiers.ToArray());
                _shortcutCapture = null;
            }
            catch (Exception exception)
            {
                if (_log != null)
                {
                    _log.LogWarning("AutoKiss Flow settings shortcut capture failed: " + exception.Message);
                }
                _shortcutCapture = null;
            }
        }

        private static KeyCode FindPressedMainKey()
        {
            Array values = Enum.GetValues(typeof(KeyCode));
            for (int i = 0; i < values.Length; i++)
            {
                KeyCode key = (KeyCode)values.GetValue(i);
                if (key == KeyCode.None || IsModifierKey(key) ||
                    key.ToString().StartsWith("Mouse", StringComparison.Ordinal))
                {
                    continue;
                }
                if (Input.GetKeyDown(key))
                {
                    return key;
                }
            }
            return KeyCode.None;
        }

        private static bool IsModifierKey(KeyCode key)
        {
            return key == KeyCode.LeftControl || key == KeyCode.RightControl ||
                key == KeyCode.LeftAlt || key == KeyCode.RightAlt ||
                key == KeyCode.LeftShift || key == KeyCode.RightShift;
        }

        private static void AddHeldModifier(List<KeyCode> modifiers, KeyCode key)
        {
            if (Input.GetKey(key))
            {
                modifiers.Add(key);
            }
        }

        private void DrawFinishBehaviorDropdown()
        {
            const string Key = "finish-behavior";
            FinishDuringAutoKissBehavior[] values = new FinishDuringAutoKissBehavior[]
            {
                FinishDuringAutoKissBehavior.AllowFinishAndStopKiss,
                FinishDuringAutoKissBehavior.SuppressFinishAndKeepKiss,
                FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss,
                FinishDuringAutoKissBehavior.RandomPerFinish
            };

            GUILayout.BeginHorizontal();
            GUILayout.Label("Finish during AutoKiss", GUILayout.Width(150f));
            if (GUILayout.Button(FormatFinishBehavior(_config.FinishDuringAutoKiss.Value), GUILayout.ExpandWidth(true)))
            {
                bool opening = !String.Equals(_openDropdown, Key, StringComparison.Ordinal);
                _openDropdown = opening ? Key : "";
                _dropdownScroll = Vector2.zero;
                if (opening)
                {
                    _positionExpanded = false;
                    _sonyuExpanded = false;
                }
            }
            GUILayout.EndHorizontal();

            if (!String.Equals(_openDropdown, Key, StringComparison.Ordinal))
            {
                return;
            }

            GUILayout.BeginVertical(GUI.skin.box);
            for (int i = 0; i < values.Length; i++)
            {
                FinishDuringAutoKissBehavior value = values[i];
                string prefix = value == _config.FinishDuringAutoKiss.Value ? "[x] " : "";
                if (GUILayout.Button(prefix + FormatFinishBehavior(value), GUILayout.ExpandWidth(true)))
                {
                    _config.FinishDuringAutoKiss.Value = value;
                    _openDropdown = "";
                    break;
                }
            }
            GUILayout.EndVertical();
        }

        private static string FormatFinishBehavior(FinishDuringAutoKissBehavior value)
        {
            switch (value)
            {
                case FinishDuringAutoKissBehavior.SuppressFinishAndKeepKiss:
                    return "Suppress finish + keep kiss";
                case FinishDuringAutoKissBehavior.AllowFinishAndKeepKiss:
                    return "Allow finish + keep kiss";
                case FinishDuringAutoKissBehavior.RandomPerFinish:
                    return "Random per finish";
                default:
                    return "Allow finish + stop kiss";
            }
        }

        private void DrawStringDropdown(
            string label,
            ConfigEntry<string> entry,
            string[] values,
            string key)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(128f));
            if (GUILayout.Button(entry.Value ?? "", GUILayout.ExpandWidth(true)))
            {
                bool opening = !String.Equals(_openDropdown, key, StringComparison.Ordinal);
                _openDropdown = opening ? key : "";
                _dropdownScroll = Vector2.zero;
                if (opening)
                {
                    _positionExpanded = false;
                    _sonyuExpanded = false;
                }
            }
            GUILayout.EndHorizontal();

            if (!String.Equals(_openDropdown, key, StringComparison.Ordinal))
            {
                return;
            }

            _dropdownScroll = GUILayout.BeginScrollView(
                _dropdownScroll, GUI.skin.box, GUILayout.Height(150f));
            for (int i = 0; i < values.Length; i++)
            {
                string value = values[i];
                string prefix = String.Equals(value, entry.Value, StringComparison.Ordinal) ? "[x] " : "";
                if (GUILayout.Button(prefix + value, GUILayout.ExpandWidth(true)))
                {
                    entry.Value = value;
                    _openDropdown = "";
                    break;
                }
            }
            GUILayout.EndScrollView();
        }

        private void DrawHPositionSelector()
        {
            HPositionInfo[] positions = HPositionCatalog.Snapshot(_log);
            string current = HPositionCatalog.Describe(_config.InitialHPosition.Value, _log);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Position", GUILayout.Width(128f));
            if (GUILayout.Button((_positionExpanded ? "▲ " : "▼ ") + current, GUILayout.ExpandWidth(true)))
            {
                _positionExpanded = !_positionExpanded;
                _openDropdown = "";
                _sonyuExpanded = false;
                if (_positionExpanded)
                {
                    _positionPage = FindPositionPage(positions, _config.InitialHPosition.Value);
                }
            }
            GUILayout.EndHorizontal();

            // Match Configuration Manager's first-run guidance. The compact panel is often the
            // first place a user sees this selector, so explain the one-time H-scene discovery
            // requirement whenever no concrete catalog entries are available yet.
            if (positions.Length <= 1 && !HPositionCatalog.GameCatalogLoaded)
            {
                bool previousEnabled = GUI.enabled;
                GUI.enabled = true;
                GUILayout.Label("Position catalog is not available yet. Enter an H scene once to discover it; AutoKiss will cache the catalog for future launches.");
                GUI.enabled = previousEnabled;
            }

            if (!_positionExpanded)
            {
                return;
            }

            int pageCount = Math.Max(1, (positions.Length + PageSize - 1) / PageSize);
            _positionPage = Mathf.Clamp(_positionPage, 0, pageCount - 1);
            int start = _positionPage * PageSize;
            int end = Math.Min(positions.Length, start + PageSize);
            GUILayout.BeginVertical(GUI.skin.box);
            for (int i = start; i < end; i++)
            {
                HPositionInfo position = positions[i];
                string prefix = String.Equals(position.Key, _config.InitialHPosition.Value, StringComparison.Ordinal)
                    ? "[x] " : "";
                if (GUILayout.Button(prefix + position.DisplayName, GUILayout.ExpandWidth(true)))
                {
                    _config.InitialHPosition.Value = position.Key;
                    _positionExpanded = false;
                    break;
                }
            }
            DrawPager(ref _positionPage, pageCount);
            GUILayout.EndVertical();
        }

        private void DrawSonyuSelector()
        {
            SonyuPositionInfo[] positions = SonyuPositionCatalog.Snapshot(_log);
            string current = SonyuPositionCatalog.Describe(_config.SonyuTargetPosition.Value, _log);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Sonyu target", GUILayout.Width(128f));
            if (GUILayout.Button((_sonyuExpanded ? "▲ " : "▼ ") + current, GUILayout.ExpandWidth(true)))
            {
                _sonyuExpanded = !_sonyuExpanded;
                _openDropdown = "";
                _positionExpanded = false;
                if (_sonyuExpanded)
                {
                    _sonyuPage = FindSonyuPage(positions, _config.SonyuTargetPosition.Value);
                }
            }
            GUILayout.EndHorizontal();

            if (!_sonyuExpanded)
            {
                return;
            }

            int pageCount = Math.Max(1, (positions.Length + PageSize - 1) / PageSize);
            _sonyuPage = Mathf.Clamp(_sonyuPage, 0, pageCount - 1);
            int start = _sonyuPage * PageSize;
            int end = Math.Min(positions.Length, start + PageSize);
            GUILayout.BeginVertical(GUI.skin.box);
            for (int i = start; i < end; i++)
            {
                SonyuPositionInfo position = positions[i];
                string prefix = position.Id == _config.SonyuTargetPosition.Value ? "[x] " : "";
                if (GUILayout.Button(prefix + position.DisplayName, GUILayout.ExpandWidth(true)))
                {
                    _config.SonyuTargetPosition.Value = position.Id;
                    _sonyuExpanded = false;
                    break;
                }
            }
            DrawPager(ref _sonyuPage, pageCount);
            GUILayout.EndVertical();
        }

        private void DrawDelay()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Transition delay", GUILayout.Width(128f));
            if (GUILayout.Button("-", GUILayout.Width(28f)))
            {
                _config.AibuToSonyuDelaySeconds.Value = Mathf.Max(
                    0f, _config.AibuToSonyuDelaySeconds.Value - 1f);
            }
            GUILayout.Label(_config.AibuToSonyuDelaySeconds.Value.ToString("0.0") + " s",
                GUILayout.Width(72f));
            if (GUILayout.Button("+", GUILayout.Width(28f)))
            {
                _config.AibuToSonyuDelaySeconds.Value = Mathf.Min(
                    300f, _config.AibuToSonyuDelaySeconds.Value + 1f);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private static void DrawPager(ref int page, int pageCount)
        {
            if (pageCount <= 1)
            {
                return;
            }

            bool oldEnabled = GUI.enabled;
            GUILayout.BeginHorizontal();
            GUI.enabled = oldEnabled && page > 0;
            if (GUILayout.Button("< Previous"))
            {
                page--;
            }
            GUI.enabled = oldEnabled;
            GUILayout.Label((page + 1) + " / " + pageCount, GUILayout.Width(52f));
            GUI.enabled = oldEnabled && page + 1 < pageCount;
            if (GUILayout.Button("Next >"))
            {
                page++;
            }
            GUI.enabled = oldEnabled;
            GUILayout.EndHorizontal();
        }

        private static int FindPositionPage(HPositionInfo[] positions, string key)
        {
            for (int i = 0; i < positions.Length; i++)
            {
                if (String.Equals(positions[i].Key, key, StringComparison.Ordinal))
                {
                    return i / PageSize;
                }
            }
            return 0;
        }

        private static int FindSonyuPage(SonyuPositionInfo[] positions, int id)
        {
            for (int i = 0; i < positions.Length; i++)
            {
                if (positions[i].Id == id)
                {
                    return i / PageSize;
                }
            }
            return 0;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            if (_windowBackground != null)
            {
                UnityEngine.Object.Destroy(_windowBackground);
                _windowBackground = null;
            }
            if (_iconBackground != null)
            {
                UnityEngine.Object.Destroy(_iconBackground);
                _iconBackground = null;
            }
            if (_transparentIconBackground != null)
            {
                UnityEngine.Object.Destroy(_transparentIconBackground);
                _transparentIconBackground = null;
            }
            if (_sectionHeaderBackground != null)
            {
                UnityEngine.Object.Destroy(_sectionHeaderBackground);
                _sectionHeaderBackground = null;
            }
            _windowStyle = null;
            _iconStyle = null;
            _hoverOnlyIconStyle = null;
            _sectionHeaderStyle = null;
        }
    }
}
