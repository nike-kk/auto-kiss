"""Static compile boundary checks; real Unity behavior needs the UAT."""
from pathlib import Path
import re
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1] / 'src/AutoKiss'
NS = {'m': 'http://schemas.microsoft.com/developer/msbuild/2003'}

def project(text, symbols):
    stack = [True]
    out = []
    for line in text.splitlines():
        match = re.match(r'\s*#if\s+(!?\w+)\s*$', line)
        if match:
            condition = match[1]
            stack.append(stack[-1] and ((condition[1:] not in symbols) if condition.startswith('!') else condition in symbols))
        elif line.strip() == '#else':
            stack[-1] = stack[-2] and not stack[-1]
        elif line.strip() == '#endif':
            stack.pop()
        elif stack[-1]:
            out.append(line)
    assert stack == [True]
    return '\n'.join(out)

def sources(product, game):
    tree = ET.parse(ROOT / 'AutoKiss.csproj')
    result = {}
    for group in tree.findall('m:ItemGroup', NS):
        condition = group.get('Condition', '')
        if 'ProductTarget' in condition and f"== '{product}'" not in condition:
            continue
        for item in group.findall('m:Compile', NS):
            path = ROOT / item.get('Include').replace('\\', '/')
            result[path.stem] = project(path.read_text(encoding='utf-8-sig'), {game} | ({'SETUP'} if product == 'AutoHSetup' else set()))
    return result

class ProductIndependence(unittest.TestCase):
    def test_no_visual_or_sensible_runtime_outside_provider_bridge(self):
        code = '\n'.join(p.read_text(encoding='utf-8-sig') for p in ROOT.rglob('*.cs'))
        for name in ('VisualEnhancementDriver', 'VisualEnhancementState', 'EnableNeckLook', 'EnableEyeLook', 'ControlEyeOpenness', 'EnhancementEngageSeconds', 'BepInIncompatibility', 'FlowGuid', 'ChangeLookNeckPtn', 'ChangeLookEyesPtn', 'ChangeEyesBlinkFlag', 'ChangeEyesOpenMax', 'ChangeEyebrowOpenMax'):
            self.assertNotIn(name, code)

        for path in ROOT.rglob('*.cs'):
            if path.name != 'AibuProviderPatch.cs':
                self.assertNotIn('SensibleH', path.read_text(encoding='utf-8-sig'))

    def test_compile_boundaries_and_config(self):
        for game in ('KK','KKS'):
            kiss = sources('AutoKiss', game)
            setup = sources('AutoHSetup', game)
            for name in ('AutoKissSession','StandardKissBridge','ProximityKissController','KissPatchGate','FinishAnimationPatchGate','FemaleResolver','DesktopCameraResolver','ProximityCalculator','DebugOverlay','CompatibilityManager'):
                self.assertIn(name,kiss); self.assertNotIn(name,setup)
            for name in ('HSceneSetupSession','HSceneSetupController','HSceneSetupOverlay','HSceneLocationBridge','HSceneAppearanceBridge','HSceneTransitionBridge','HPositionCatalog','SonyuPositionCatalog'):
                self.assertIn(name,setup); self.assertNotIn(name,kiss)
            self.assertNotIn('AutoKissEnabled', setup['Plugin'])
            self.assertNotIn('AlwaysKiss', setup['PreHSettingsPanel'])
            self.assertNotIn('OverrideInitialHLocation',kiss['Plugin'])
            self.assertIn('new HSceneSetupSession',setup['Plugin'])
            self.assertIn('new AutoKissSession',kiss['Plugin'])
            self.assertIn('com.autohsetup.'+game.lower(),setup['Plugin'])
            self.assertIn('com.autokiss.'+game.lower()+'.standalone',kiss['Plugin'])
            self.assertIn('IsVrLaunch()',setup['Plugin'])
            self.assertIn('IsVrLaunch()',kiss['Plugin'])
            for compiled, other in ((kiss, setup), (setup, kiss)):
                code = '\n'.join(compiled.values())
                for excluded in other.keys() - compiled.keys():
                    self.assertNotRegex(code, rf'\b{excluded}\b')
                fields = set(re.findall(r'\bConfigEntry<[^>]+> (\w+);', compiled['Plugin']))
                bound = set(re.findall(r'\b(\w+)\s*= Bind\(', compiled['Plugin']))
                self.assertEqual(fields, bound)
                refs = set(re.findall(r'\b_config\.(\w+)', code))
                self.assertFalse(refs - fields - {'PlayerMouthOffset'})

    def test_distinct_panel_identity_and_positions(self):
        k = sources('AutoKiss','KK')['PreHSettingsPanel']
        s = sources('AutoHSetup','KK')['PreHSettingsPanel']
        self.assertNotEqual(re.search(r'WindowId = (\d+)',k)[1],re.search(r'WindowId = (\d+)',s)[1])
        self.assertIn('"AK+"',k); self.assertIn('"HS+"',s)
        self.assertIn('Screen.width - size - 14f',k)
        self.assertIn('Screen.width - size - 14f',s)
        self.assertIn('Screen.width - WindowWidth - 18f',k)
        self.assertIn('Screen.width - WindowWidth - 18f',s)

    def test_setup_lifecycle_and_no_cross_product_calls(self):
        s = sources('AutoHSetup','KK')['HSceneSetupSession']
        for name in ('SceneManager.activeSceneChanged +=','SceneManager.activeSceneChanged -=','SceneManager.sceneLoaded +=','SceneManager.sceneLoaded -=','SceneManager.sceneUnloaded +=','SceneManager.sceneUnloaded -=','_flow.Dispose()', '_panel.Dispose()', '_flow.ExecuteRequest(', '_flow.Invalidate()', '_isVrScene'):
            self.assertIn(name,s)
        self.assertNotRegex(s, r'KissController|ForceStop|SuppressAutomaticKissStart')
        self.assertIn('else if (wasHScene)', s)

if __name__ == '__main__': unittest.main()
