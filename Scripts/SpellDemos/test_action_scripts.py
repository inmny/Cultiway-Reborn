"""验证独立实机场景的输入、控制范围和测试入口。"""
import ast
from pathlib import Path
import re
import unittest

from action_scene import FIXTURE, SCRIPTS, world_helpers
from check_skill_changes import COMMANDS, DESCRIPTIONS, SCRIPTS as GAME_CHECKS
from common import PROJECT
from verify_actions import CASES, prepare


class ActionScriptTests(unittest.TestCase):
    def test_commands_and_script_fragments_exist(self):
        self.assertEqual(set(DESCRIPTIONS), set(COMMANDS) | set(GAME_CHECKS))
        for path in GAME_CHECKS.values():
            self.assertTrue((PROJECT / path).is_file(), path)
        for path in SCRIPTS.glob('*.py'):
            program = path.read_text()
            ast.parse(program)
            if path.name.startswith('test_'):
                continue
            for name in re.findall(r"""['"]((?:verify_|record_|benchmark_)[\w-]+\.(?:py|script))['"]""", program):
                self.assertTrue((SCRIPTS / name).is_file() or name in {p.name for p in GAME_CHECKS.values()}, name)
            if re.search(r"""with_suffix\(['"]\.script['"]\)""", program):
                self.assertTrue(path.with_suffix('.script').is_file(), path)

    def test_scene_includes_only_requested_observers(self):
        clean = world_helpers('output', FIXTURE)
        self.assertNotIn('ContactConfirmed +=', clean)
        self.assertNotIn('CastEnded +=', clean)
        scene = world_helpers('output', FIXTURE, assets=['test.a', 'test.b'])
        self.assertIn('chosenAssets.Contains(id)', scene)
        self.assertNotIn(r'\n', scene)
        self.assertEqual(scene.count('ContactConfirmed +='), 1)
        for key in CASES:
            with self.subTest(key=key):
                body = prepare(Path('output'), key)
                self.assertIn('Game.Resume()', body)
                self.assertNotRegex(body, r'__[A-Z_]+__|\\nActionSimulation')
                for event in ('ContactConfirmed', 'CastEnded'):
                    self.assertEqual(body.count(f'ActionSimulation.{event} +='),
                                     body.count(f'ActionSimulation.{event} -='))

    def test_no_live_authoring_or_fixture_registration(self):
        # 固定课程可以学习，物理试验可以编译；两者都不能把外来定义写入登记表。
        forbidden = re.compile(
            r'ConstructedAbilityService|ConstructionEditing\b|WindowWanfaConstructionEditor|'
            r'ConstructedKnowledge|content\.constructed\b|ability_constructions|'
            r'(?:ActionSimulation|ActionLessons)\.Register\(|with_construction_fixtures|'
            r'--(?:opponent-)?construction\b|\.ToObject<AbilityDefinition>\(')
        for directory in ('SpellDemos', 'ActorActionTests', 'Experiments', 'UiTests'):
            for path in (SCRIPTS.parent / directory).rglob('*'):
                if path.suffix not in ('.script', '.py') or path.name.startswith('test_'):
                    continue
                match = forbidden.search(path.read_text())
                if match:
                    self.fail(f'{path.name} 仍调用退役入口 {match.group()}')
