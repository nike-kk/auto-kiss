"""Source-level regression guards; these are not C# behavioral tests."""
from pathlib import Path
import re
import unittest

RUNTIME = Path(__file__).resolve().parents[1] / 'src' / 'AutoKiss' / 'Runtime'


class SourceRegressions(unittest.TestCase):
    def test_hidden_panel_never_queries_pointer(self):
        source = (RUNTIME / 'AutoKissSession.cs').read_text(encoding='utf-8-sig')
        self.assertRegex(source, r'bool inGamePanelOwnsPointer\s*=\s*!externalInputUiBlocked\s*&&\s*!_isVrScene\s*&&\s*_preHSettingsPanel\.IsPointerBlocking\s*;')
        self.assertRegex(source, r'if\s*\(inGamePanelOwnsPointer\)\s*\{[^}]*_preHSettingsPanel\.SuppressUnderlyingLegacyClick\(\);')

    def test_identity_is_not_formatted_during_candidate_search(self):
        source = (RUNTIME / 'HSceneDetector.cs').read_text(encoding='utf-8-sig')
        scan = source.split('private HSceneDetection ScanScene()', 1)[1].split('private HSceneDetection CreateCachedResult()', 1)[0]
        candidates, selection = scan.split('result.IsVrScene = vrController != null;', 1)
        self.assertNotRegex(candidates, r'\bIdentity\s*\(')
        self.assertRegex(selection, r'Identity\(vrController,\s*"VR controller"\)')
        self.assertRegex(selection, r'Identity\(bestHController,\s*"score="\s*\+\s*bestHScore\)')
        self.assertRegex(selection, r'result\.IsHScene\s*\?\s*Identity\(bestHController,\s*"score="\s*\+\s*bestHScore\)\s*:\s*"-"')

    def test_disabled_reset_once_and_scan_immediately_after_enable(self):
        source = (RUNTIME / 'AutoKissSession.cs').read_text(encoding='utf-8-sig')
        self.assertRegex(source, r'(?s)if \(!_config\.Enabled\.Value\).*?if \(!_masterWasDisabled\).*?ResetRuntimeState\(false\);.*?_masterWasDisabled = true;.*?return;.*?_masterWasDisabled = false;')
        self.assertRegex(source, r'(?s)if \(!preserveHState\).*?_sceneScanTimer = 0f;.*?_cameraScanTimer = 0f;')
        self.assertIn('_kissController.Tick(false, false, DiagnosticSample.Empty, deltaTime);', source)

    def test_panel_config_and_icon_paths(self):
        plugin = (RUNTIME.parent / 'Plugin.cs').read_text(encoding='utf-8-sig')
        panel = (RUNTIME / 'PreHSettingsPanel.cs').read_text(encoding='utf-8-sig')
        # The removed runtime setting may appear once, as a read-only migration key.
        self.assertNotIn('ShowPreHSettingsPanel', panel)
        self.assertEqual(plugin.count('ShowPreHSettingsPanel'), 1)
        self.assertIn('legacyKey = "ShowPreHSettingsPanel";', plugin)
        for key, section, default in [('OpenPanelOnFreeH', 'GeneralSection', 'true'), ('ShowPanelIcon', 'GeneralSection', 'true'), ('TogglePanelKey', 'ShortcutsSection', 'new KeyboardShortcut(KeyCode.None)')]:
            self.assertRegex(plugin, rf'{key} = Bind\(config, {section}, "{key}",\s*{re.escape(default)}')
        self.assertIn('_expanded = surface == PanelSurface.FreeH && _config.OpenPanelOnFreeH.Value;', panel)
        self.assertIn('_config.ShowPanelIcon.Value && GetIconRect().Contains(guiPoint)', panel)
        self.assertIn('_config.ShowPanelIcon.Value && GUI.Button', panel)
        self.assertIn('_config.ShowPanelIcon.Value && GetIconRect().Contains(point)', panel)
        self.assertIn('GUILayout.Button("Close")', panel)
        self.assertIn('_config.TogglePanelKey', panel)

    def test_external_ui_precedes_shortcuts_and_cancels_capture(self):
        source = (RUNTIME / 'AutoKissSession.cs').read_text(encoding='utf-8-sig')
        self.assertLess(source.index('_inputUiGate.IsBlocked('), source.index('HandleHotkeys();'))
        self.assertRegex(source, r'(?s)if \(externalInputUiBlocked\)\s*\{\s*_preHSettingsPanel.CancelShortcutCapture\(\);\s*\}\s*else\s*\{\s*HandleHotkeys\(\);')
        hotkeys = source.split('private void HandleHotkeys()', 1)[1]
        self.assertLess(hotkeys.index('IsCapturingShortcut'), hotkeys.index('TryToggleFromShortcut()'))
        self.assertLess(hotkeys.index('TryToggleFromShortcut()'), hotkeys.index('ToggleOverlayKey'))
        self.assertRegex(hotkeys, r'if \(_preHSettingsPanel.TryToggleFromShortcut\(\)\)\s*\{\s*return;')

    def test_pointer_uses_refreshed_surface_without_rechecking(self):
        panel = (RUNTIME / 'PreHSettingsPanel.cs').read_text(encoding='utf-8-sig')
        pointer = panel.split('internal bool IsPointerBlocking', 1)[1].split('internal void SuppressUnderlyingLegacyClick()', 1)[0]
        suppression = panel.split('internal void SuppressUnderlyingLegacyClick()', 1)[1].split('internal void Draw()', 1)[0]
        self.assertNotIn('GetCurrentSurface()', pointer)
        self.assertNotRegex(suppression, r'if\s*\([^)]*IsPointerBlocking')
        self.assertIn('_surface', pointer)


    def test_reflection_metadata_cache(self):
        source = (RUNTIME / 'ReflectionAccess.cs').read_text(encoding='utf-8-sig')
        self.assertIn('Dictionary<MemberLookupKey, MemberInfo>', source)
        self.assertIn('MemberCache.TryGetValue(key, out member)', source)
        self.assertIn('new MemberLookupKey(type, name, isStatic, isProperty)', source)
        self.assertIn('if (cacheable)', source)
        self.assertIn('MemberCache[key] = member;', source)

    def test_scene_uses_direct_api(self):
        source = (RUNTIME / 'RuntimeUtil.cs').read_text(encoding='utf-8-sig')
        self.assertNotIn('EnsureSceneReflection', source)
        self.assertNotIn('loadedLevelName', source)
        self.assertIn('SceneManager.GetActiveScene()', source)
        self.assertIn('SceneManager.GetSceneByName(sceneName)', source)

    def test_type_miss_not_cached_after_assembly_load(self):
        source = (RUNTIME / 'ReflectionAccess.cs').read_text(encoding='utf-8-sig')
        self.assertIn('int generation;', source)
        self.assertIn('generation = _assemblyLoadGeneration;', source)
        self.assertIn('_assemblyLoadGeneration++;', source)
        self.assertRegex(source, r'(?s)if \(_assemblyLoadSubscribed && generation == _assemblyLoadGeneration\)\s*\{\s*MissingLoadedTypes.Add\(fullName\);')

    def test_scene_events_invalidate_before_hotkeys(self):
        source = (RUNTIME / 'AutoKissSession.cs').read_text(encoding='utf-8-sig')
        for event, handler in [('activeSceneChanged', 'OnActiveSceneChanged'), ('sceneLoaded', 'OnSceneLoaded'), ('sceneUnloaded', 'OnSceneUnloaded')]:
            self.assertIn('SceneManager.' + event + ' += ' + handler, source)
            self.assertIn('SceneManager.' + event + ' -= ' + handler, source)
        self.assertLess(source.index('RefreshSceneInvalidation();'), source.index('HandleHotkeys();'))
        self.assertIn('if (_activeSceneChanged ||', source)
        self.assertRegex(source, r'(?s)if \(_sceneTopologyChanged\).*?_hSceneDetector\.Invalidate\(\);.*?_sceneScanTimer = 0f;')

    def test_component_session_lifecycle(self):
        source = (RUNTIME.parent / 'Plugin.cs').read_text(encoding='utf-8-sig')
        start = source.split('private void Start()', 1)[1].split('private void OnEnable()', 1)[0]
        self.assertLess(start.index('IsVrLaunch()'), start.index('new PluginConfig'))
        self.assertIn('CreateSession();', start)
        self.assertRegex(source, r'(?s)private void OnEnable\(\)\s*\{\s*CreateSession\(\);')
        self.assertRegex(source, r'(?s)private void CreateSession\(\).*?_session = new AutoKissSession\(Settings, Logger\);')
        self.assertRegex(source, r'(?s)private void OnDisable\(\)\s*\{\s*DisposeSession\(\);')
        self.assertRegex(source, r'(?s)private void OnDestroy\(\)\s*\{\s*DisposeSession\(\);.*?Settings = null;')
        self.assertNotIn('OnDebugModeChanged', source)

    def test_shortcuts_stop_after_first_eligible_action(self):
        source = (RUNTIME / 'AutoKissSession.cs').read_text(encoding='utf-8-sig')
        hotkeys = source.split('private void HandleHotkeys()', 1)[1].split('private void RefreshSceneAndTargets', 1)[0]
        for start, end in [('ToggleOverlayKey', 'ToggleAutoKissKey'), ('ToggleAutoKissKey', 'ToggleAlwaysKissKey'), ('ToggleAlwaysKissKey', 'ToggleAibuKissModeKey'), ('ToggleAibuKissModeKey', 'CycleTargetKey'), ('CycleTargetKey', 'ManualKissKey')]:
            self.assertIn('return;', hotkeys.split(start, 1)[1].split(end, 1)[0])

    def test_panel_rect_clamped_before_pointer_check(self):
        source = (RUNTIME / 'PreHSettingsPanel.cs').read_text(encoding='utf-8-sig')
        pointer = source.split('internal bool IsPointerBlocking', 1)[1].split('internal void SuppressUnderlyingLegacyClick', 1)[0]
        self.assertIn('ClampWindowToScreen();', pointer)
        self.assertLess(pointer.index('ClampWindowToScreen();'), pointer.index('_windowRect.Contains(guiPoint)'))
        clamp = source.split('private void ClampWindowToScreen()', 1)[1].split('private void EnsureStyles()', 1)[0]
        self.assertIn('_windowRect.width = Mathf.Min(WindowWidth, right);', clamp)
        self.assertIn('_windowRect.height = Mathf.Min(', clamp)

    def test_startup_log_uses_version_constant(self):
        source = (RUNTIME.parent / 'Plugin.cs').read_text(encoding='utf-8-sig')
        self.assertNotIn('v0.5.0 loaded', source)
        self.assertIn('PluginName + " v" + PluginVersion', source)


    def test_panel_fixed_choices_and_closed_selector(self):
        source = (RUNTIME / 'PreHSettingsPanel.cs').read_text(encoding='utf-8-sig')
        self.assertIn('static readonly FinishDuringAutoKissBehavior[] FinishChoices', source)
        draw = source.split('private void DrawFinishBehaviorDropdown()', 1)[1].split('private static string FormatFinishBehavior', 1)[0]
        self.assertNotIn('new FinishDuringAutoKissBehavior[]', draw)
        selector = source.split('private void DrawSonyuSelector()', 1)[1].split('private void DrawDelay()', 1)[0]
        self.assertIn('SonyuPositionCatalog.EnsureGameCatalogLoaded(_log);', selector)
        self.assertIn('_sonyuExpanded ? SonyuPositionCatalog.Snapshot(_log) : null', selector)
        self.assertIn('positions = SonyuPositionCatalog.Snapshot(_log);', selector)

    def test_game_intermediate_outputs_are_isolated(self):
        import xml.etree.ElementTree as ET
        root = ET.parse(RUNTIME.parent / 'AutoKiss.csproj').getroot()
        ns = {'m': 'http://schemas.microsoft.com/developer/msbuild/2003'}
        paths = [e.text for e in root.findall('.//m:IntermediateOutputPath', ns)]
        self.assertEqual(paths, ['obj\\$(ProductTarget)\\$(GameTarget)\\$(Configuration)\\'])

    def test_four_package_paths(self):
        root = RUNTIME.parents[2]
        script = (root / 'scripts/build.ps1').read_text(encoding='utf-8-sig')
        all_script = (root / 'scripts/build-all.ps1').read_text(encoding='utf-8-sig')
        self.assertIn('/p:ProductTarget=$Product',script)
        self.assertIn('dist\\$Product\\$Target',script)
        self.assertIn('foreach ($product in',all_script)
        self.assertIn("'AutoKiss', 'AutoHSetup'",all_script)

    def test_ui_release_grace_reuses_reason(self):
        source = (RUNTIME / 'InputUiGate.cs').read_text()
        self.assertIn('if (_lastImmediateReason != immediateReason)', source)
        self.assertIn('_releaseGraceReason = "settings UI transition grace after " + immediateReason;', source)
        self.assertIn('reason = _releaseGraceReason;', source)
        self.assertNotIn('reason = "settings UI transition grace after " +', source)

    def test_unused_private_method_removed(self):
        source = (RUNTIME / 'HSceneLocationBridge.cs').read_text(encoding='utf-8-sig')
        self.assertNotIn('CurrentCategoryContains', source)


    def test_closed_position_selectors_skip_snapshot(self):
        panel = (RUNTIME / 'PreHSettingsPanel.cs').read_text(encoding='utf-8-sig')
        cases = [
            (panel.split('private void DrawHPositionSelector()', 1)[1].split('private void DrawSonyuSelector()', 1)[0], 'HPositionCatalog', '_positionExpanded', '_positionPage'),
            ((RUNTIME / 'HPositionCatalog.cs').read_text(encoding='utf-8-sig').split('internal static class HPositionSelector', 1)[1], 'HPositionCatalog', '_expanded', '_page'),
            ((RUNTIME / 'SonyuPositionCatalog.cs').read_text(encoding='utf-8-sig').split('internal static class SonyuPositionSelector', 1)[1], 'SonyuPositionCatalog', '_expanded', '_page'),
        ]
        for body, catalog, expanded, page in cases:
            self.assertIn(catalog + '.EnsureGameCatalogLoaded(', body)
            self.assertLess(body.index('if (!' + expanded + ')'), body.index(catalog + '.Snapshot('))
            self.assertIn('if (opening)', body)
            self.assertRegex(body, rf'{page} = Find(?:Position)?Page\(positions,')
        self.assertIn('!HPositionCatalog.HasConcreteEntries && !HPositionCatalog.GameCatalogLoaded', cases[0][0])
        catalog = (RUNTIME / 'HPositionCatalog.cs').read_text(encoding='utf-8-sig')
        self.assertRegex(catalog, r'(?s)internal static bool HasConcreteEntries.*?lock \(Sync\).*?return Names.Count > 0;')

    def test_harmony_uses_direct_supported_six_parameter_api(self):
        self.assertFalse((RUNTIME / 'HarmonyPatchCompat.cs').exists())
        self.assertNotIn('HarmonyPatchCompat.cs', (RUNTIME.parent / 'AutoKiss.csproj').read_text())
        total = 0
        for path in (RUNTIME / 'StandardKissBridge.cs', RUNTIME / 'HSceneLocationBridge.cs'):
            source = path.read_text(encoding='utf-8-sig')
            self.assertNotIn('HarmonyPatchCompat', source)
            calls = re.findall(r'_harmony\.Patch\(([^;]+)\);', source)
            total += len(calls)
            for call in calls:
                args = [a.strip() for a in call.split(',')]
                self.assertEqual(len(args), 6)
                self.assertEqual(args[-2:], ['null', 'null'])
        self.assertEqual(total, 8)

    def test_unused_transition_description_removed(self):
        self.assertNotIn('DescribePreferredSonyuTarget', (RUNTIME / 'HSceneTransitionBridge.cs').read_text(encoding='utf-8-sig'))


    def test_transition_resolvers_have_no_constant_boolean_arguments(self):
        source = (RUNTIME / 'HSceneTransitionBridge.cs').read_text(encoding='utf-8-sig')
        self.assertIn('private object ResolveInitialTarget(out bool fallbackUsed)', source)
        self.assertIn('private object ResolveSonyuTarget(bool allowConfiguredFallback)', source)
        self.assertNotIn('respectTargetPreference', source)
        self.assertIn('ResolveSonyuTarget(false)', source)
        self.assertIn('ResolveSonyuTarget(true)', source)
        self.assertIn('ResolveInitialTarget(out fallbackUsed)', source)


    def test_controller_score_reads_flags_once(self):
        source = (RUNTIME / 'HSceneDetector.cs').read_text(encoding='utf-8-sig')
        score = source.split('private static int ScoreHContext(', 1)[1].split('private static string Identity(', 1)[0]
        self.assertEqual(score.count('ReflectionAccess.GetMemberValue(behaviour, "flags", "flag", "hFlag")'), 1)
        self.assertEqual(score.count('flags.GetType().Name'), 1)
        self.assertRegex(score, r'(?s)if \(String.Equals\(typeName, "HandCtrl", StringComparison.Ordinal\)\).*?score \+= 900;.*?if \(hasHFlag\).*?score \+= 300;')
        self.assertRegex(score, r'if \(hasHFlag\)\s*\{\s*score \+= 600;')
        self.assertNotIn('ReflectionAccess.HasMember(', source)
        self.assertNotIn('internal static bool HasMember(', (RUNTIME / 'ReflectionAccess.cs').read_text(encoding='utf-8-sig'))


    def test_panel_icon_rect_clamped_to_screen(self):
        source = (RUNTIME / 'PreHSettingsPanel.cs').read_text(encoding='utf-8-sig')
        icon = source.split('private Rect GetIconRect()', 1)[1].split('private void EnsureWindowPosition()', 1)[0]
        self.assertIn('Mathf.Min(IconSize, Mathf.Min(Screen.width, Screen.height))', icon)
        self.assertIn('Mathf.Clamp(', icon)
        self.assertIn('Screen.width - size', icon)
        self.assertIn('float top = 14f + 2f * size;', icon)
        self.assertIn('Mathf.Min(top, Screen.height - size)', icon)
        self.assertIn('Mathf.Min(top, Screen.height - 2f * size - gap)', icon)
        self.assertIn('size, size', icon)

    def test_configuration_manager_binds_public_bool_getter_once(self):
        source = (RUNTIME / 'InputUiGate.cs').read_text(encoding='utf-8-sig')
        self.assertIn('private Func<bool> _isDisplayingWindow;', source)
        self.assertIn('Delegate.CreateDelegate(typeof(Func<bool>)', source)
        self.assertIn('displayingWindow.PropertyType != typeof(bool)', source)
        self.assertIn('displayingWindow.GetGetMethod()', source)
        self.assertIn('return _isDisplayingWindow();', source)
        self.assertIn('_isDisplayingWindow = null;', source)
        self.assertNotIn('ConfigurationManagerPlugin', source)
        self.assertNotIn('.GetValue(_manager', source)

    def test_panel_drag_region_uses_actual_width(self):
        source = (RUNTIME / 'PreHSettingsPanel.cs').read_text(encoding='utf-8-sig')
        self.assertIn('GUI.DragWindow(new Rect(0f, 0f, Mathf.Max(0f, _windowRect.width - 4f), 24f));', source)

    def test_full_build_invalidates_previous_checksum_before_building(self):
        source = (RUNTIME.parents[2] / 'scripts/build-all.ps1').read_text(encoding='utf-8-sig')
        self.assertIn('Remove-Item -Force $checksumPath', source)
        self.assertLess(source.index('Remove-Item -Force $checksumPath'), source.index('$releaseFiles = foreach'))
        self.assertEqual(source.count('$checksumPath = Join-Path'), 1)

    def test_packaging_scripts_only_build_release(self):
        root = RUNTIME.parents[2]
        single = (root / 'scripts/build.ps1').read_text(encoding='utf-8-sig')
        matrix = (root / 'scripts/build-all.ps1').read_text(encoding='utf-8-sig')
        for script in (single, matrix):
            self.assertNotIn('$Configuration', script)
            self.assertNotIn("'Debug', 'Release'", script)
        self.assertIn('/p:Configuration=Release', single)
        self.assertIn(r'bin\$Product\$Target\Release\$dllName', single)
        self.assertIn('Assert-NoLocalPathsInReleaseBinary $builtDll', single)

    def test_single_release_rebuild_invalidates_checksum_before_compile(self):
        source = (RUNTIME.parents[2] / 'scripts/build.ps1').read_text(encoding='utf-8-sig')
        self.assertIn("$checksumPath = Join-Path $root 'dist\\SHA256SUMS.txt'", source)
        self.assertLess(source.index('Remove-Item -Force $checksumPath'), source.index('& $msbuildExe $project'))
        self.assertNotIn('Set-Content -Encoding ASCII -Path $checksumPath', source)

    def test_matrix_invalidates_checksum_before_reference_validation(self):
        source = (RUNTIME.parents[2] / 'scripts/build-all.ps1').read_text(encoding='utf-8-sig')
        self.assertLess(source.index('Remove-Item -Force $checksumPath'), source.index("throw 'KK reference root is missing."))
        self.assertLess(source.index('Remove-Item -Force $checksumPath'), source.index("throw 'KKS reference root is missing."))

    def test_direct_build_guards_every_explicit_reference(self):
        import xml.etree.ElementTree as ET
        ns = {'m': 'http://schemas.microsoft.com/developer/msbuild/2003'}
        project = ET.parse(RUNTIME.parent / 'AutoKiss.csproj').getroot()
        target = project.find("m:Target[@Name='CheckGameRoot']", ns)
        self.assertEqual(target.get('BeforeTargets'), 'ResolveAssemblyReferences')
        guards = [e.get('Condition') for e in target.findall('m:Error', ns)]
        for game in ('KK', 'KKS'):
            for group in project.findall('m:ItemGroup', ns):
                if group.get('Condition') and group.get('Condition').strip() != f"'$(GameTarget)' == '{game}'":
                    continue
                for path in group.findall('m:Reference/m:HintPath', ns):
                    with self.subTest(game=game, path=path.text):
                        self.assertTrue(any(f"!Exists('{path.text}')" in condition and
                                            ("$(GameTarget)" not in condition or
                                             f"'$(GameTarget)' == '{game}'" in condition)
                                            for condition in guards))
        for prop, values in [('GameTarget', ('KK', 'KKS')), ('ProductTarget', ('AutoKiss', 'AutoHSetup'))]:
            self.assertTrue(any(all(f"'$({prop})' != '{v}'" in condition for v in values)
                                for condition in guards))

    def test_project_lists_all_sources_once_and_selects_framework(self):
        import xml.etree.ElementTree as ET
        ns = {'m': 'http://schemas.microsoft.com/developer/msbuild/2003'}
        root = RUNTIME.parent
        project = ET.parse(root / 'AutoKiss.csproj').getroot()
        items = [e.get('Include').replace(chr(92), '/') for e in project.findall('.//m:Compile', ns)]
        self.assertEqual(len(items), len(set(items)))
        self.assertEqual(set(items), {p.relative_to(root).as_posix() for p in root.rglob('*.cs')
                                      if not {'bin', 'obj'}.intersection(p.relative_to(root).parts)})
        framework = {e.get('Condition').strip(): e.text for e in project.findall('.//m:TargetFrameworkVersion', ns)}
        self.assertEqual(framework, {"'$(GameTarget)' == 'KK'": 'v3.5', "'$(GameTarget)' == 'KKS'": 'v4.6'})

    def test_single_build_invalidates_checksum_before_reference_validation(self):
        source = (RUNTIME.parents[2] / 'scripts/build.ps1').read_text(encoding='utf-8-sig')
        self.assertLess(source.index('Remove-Item -Force $checksumPath'), source.index('if (-not (Test-Path $GameRoot))'))
        self.assertLess(source.index('Remove-Item -Force $checksumPath'), source.index('if ([String]::IsNullOrWhiteSpace($GameRoot))'))
        self.assertEqual(source.count('$checksumPath = Join-Path'), 1)

    def test_python_generated_files_are_ignored(self):
        ignore = (RUNTIME.parents[2] / '.gitignore').read_text().splitlines()
        self.assertIn('__pycache__/', ignore)
        self.assertIn('*.pyc', ignore)

    def test_game_symbols_are_canonical_and_release_arguments_normalized(self):
        import xml.etree.ElementTree as ET
        ns = {'m': 'http://schemas.microsoft.com/developer/msbuild/2003'}
        project = ET.parse(RUNTIME.parent / 'AutoKiss.csproj').getroot()
        constants = project.findall('.//m:DefineConstants', ns)
        self.assertFalse(any('$(GameTarget)' in e.text for e in constants))
        for game in ('KK', 'KKS'):
            self.assertTrue(any((e.get('Condition') or '').strip() == f"'$(GameTarget)' == '{game}'" and
                                e.text == 'TRACE;' + game for e in constants))
        script = (RUNTIME.parents[2] / 'scripts/build.ps1').read_text(encoding='utf-8-sig')
        self.assertIn('$Target = $Target.ToUpperInvariant()', script)
        self.assertIn("$Product = if ($Product -eq 'AutoKiss') { 'AutoKiss' } else { 'AutoHSetup' }", script)
        self.assertLess(script.index('$Target = $Target.ToUpperInvariant()'), script.index('$dllName ='))


    def test_non_vr_process_and_launch_guard(self):
        plugin = (RUNTIME.parent / 'Plugin.cs').read_text()
        for name in ['Koikatu', 'Koikatsu Party', 'KoikatsuSunshine']:
            self.assertIn('[BepInProcess("' + name + '")]', plugin)
        start = plugin.split('private void Start()', 1)[1].split('private void OnEnable()', 1)[0]
        self.assertLess(start.index('IsVrLaunch()'), start.index('new PluginConfig'))
        self.assertIn('Environment.GetCommandLineArgs()', plugin)
        self.assertIn('"--vr"', plugin)
        self.assertIn('Chainloader.PluginInfos.TryGetValue', plugin)
        self.assertIn('VRGIN.Helpers.SteamVRDetector', plugin)
        self.assertIn('"IsRunning"', plugin)
        session = (RUNTIME / 'AutoKissSession.cs').read_text()
        self.assertIn('if (_isVrScene && _sceneScanTimer <= 0f)', session)
        self.assertIn('if (_disposed || !_config.Enabled.Value || _isVrScene)', session)
        self.assertRegex(session, r'(?s)private void HandleHotkeys\(\)\s*\{\s*if \(_isVrScene\)\s*\{\s*return;')

    def test_configuration_metadata_only_contains_used_fields(self):
        plugin = (RUNTIME.parent / 'Plugin.cs').read_text(encoding='utf-8-sig')
        metadata = plugin.split('internal sealed class ConfigurationManagerAttributes', 1)[1]
        fields = set(re.findall(r'public\s+[^;{}]+?\s+(\w+);', metadata))
        self.assertEqual(fields, {'Browsable', 'DispName', 'Order', 'CustomDrawer', 'Category', 'IsAdvanced'})

    def test_no_debug_visibility_refresh(self):
        plugin = (RUNTIME.parent / 'Plugin.cs').read_text(encoding='utf-8-sig')
        self.assertNotIn('TryRefreshConfigurationManager', plugin)
        self.assertNotIn('BuildSettingList', plugin)
        self.assertNotIn('_debugAttributes', plugin)

if __name__ == '__main__':
    unittest.main()
