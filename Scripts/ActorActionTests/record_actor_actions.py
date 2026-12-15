#!/usr/bin/env python3
"""录制原版整身动作图鉴和正式对练。"""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Scripts' / 'SpellDemos'))
import baseline_scenarios as baseline
from benchmark_combat_load import other_games
from common import write_json


def main():
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        raise SystemExit('请通过 dev.py exec 在独立游戏中运行')
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("scene", choices=("catalog", "battle", "interruption", "guard", "exchange", "pressure", "interference", "duel", "autonomous", "autonomous-basic", "autonomous-grown", "autonomous-mixed", "autonomous-storm", "spear-chain", "spear-catalog", "sword-catalog", "shield-catalog", "axe-catalog", "hammer-catalog", "bow-catalog", "live-combos", "live-combo-miss", "crowd", "crowd-mixed", "staged-solo", "staged-company", "staged-retinue", "staged-century", "check-artifact", "check-companion", "check-device", "check-dharma", "staged-cohort", "staged-relay", "staged-assist", "staged-legion", "staged-dragon", "staged-duel", "staged-hundred", "staged-storm", "staged-army", "staged-near", "staged-far", "staged-fields", "staged-crossfire", "staged-siege", "staged-confluence", "staged-surf", "staged-peers", "staged-swords", "staged-core", "staged-water", "staged-learn", "staged-route", "staged-lancer", "staged-blink", "staged-contact", "staged-breakthrough", "close-strikes"))
    parser.add_argument("--weapon", choices=("spear", "sword", "shield", "axe", "hammer", "bow"), default="spear")
    parser.add_argument("--opponents", type=int, choices=(1, 10, 100), default=10, help="完整流派对练、两场混战或一敌百")
    parser.add_argument("--moves", default="", help="逐招片段编号，可用逗号分隔选取补录片段")
    args = parser.parse_args()
    output = Path(tempfile.mkdtemp(prefix=f"actor-actions-{args.scene}-", dir=os.environ["CULTIWAY_DEV_OUTPUT"]))
    scripts = Path(__file__).parent
    if args.scene in ('crowd', 'crowd-mixed'):
        main_script = (scripts / 'measure_actor_battle.script').read_text()
        library = output / 'allocation-counter.so'
        demos = ROOT / 'Scripts' / 'SpellDemos'
        subprocess.run(['cc', '-O2', '-shared', '-fPIC', str(demos / 'mono_allocation_counter.c'),
                        '-ldl', '-o', str(library)], check=True)
        bindings = (demos / 'combat_mono_allocations.script').read_text()
        main_script = main_script.replace('// ALLOCATION_COUNTER', bindings.replace(
            '__ALLOCATION_LIBRARY__', json.dumps(str(library))))
    else:
        if args.scene in ('exchange', 'pressure', 'interference'):
            scenario = 'record_exchange.script'
        elif args.scene == 'close-strikes':
            scenario = 'verify_close_strikes.script'
        elif args.scene == 'guard':
            scenario = 'record_guard.script'
        elif args.scene in ('autonomous', 'autonomous-basic', 'autonomous-grown', 'autonomous-mixed', 'autonomous-storm'):
            scenario = 'record_autonomous.script'
        elif args.scene.startswith('check-'):
            scenario = 'verify_combat_company.script'
        elif args.scene.startswith('staged-'):
            scenario = 'record_staged_combat.script'
        elif args.scene == 'duel':
            scenario = 'record_duel.script'
        elif args.scene == 'spear-chain':
            scenario = 'record_spear_chain.script'
        elif args.scene == 'bow-catalog':
            scenario = 'record_bow_catalog.script'
        elif args.scene.endswith('-catalog'):
            scenario = 'record_held_catalog.script'
        elif args.scene == 'live-combos':
            scenario = 'record_live_weapon_combos.script'
        elif args.scene == 'live-combo-miss':
            scenario = 'verify_live_weapon_miss.script'
        else:
            scenario = 'record_actor_actions.script'
        main_script = (scripts / 'actor_action_camera.script').read_text()
        if args.scene.startswith(('staged-', 'check-')):
            main_script += (scripts / 'actor_action_company.script').read_text()
        if args.scene.startswith('check-'):
            main_script += f'string host = {json.dumps(args.scene[6:])};\n'
        main_script += (scripts / scenario).read_text()
        if args.scene == 'live-combos':
            main_script = main_script.replace('__WEAPON__', json.dumps(args.weapon)).replace('__ROUNDS__', '2' if args.opponents == 10 else '1')
            main_script = main_script.replace('__OPPONENTS__', str(args.opponents))
        if args.scene.endswith('-catalog'):
            main_script = main_script.replace('__MOVES__', json.dumps(args.moves)).replace(
                '__SWORD__', 'true' if args.scene == 'sword-catalog' else 'false').replace(
                '__SHIELD__', 'true' if args.scene == 'shield-catalog' else 'false').replace(
                '__AXE__', 'true' if args.scene == 'axe-catalog' else 'false').replace(
                '__HAMMER__', 'true' if args.scene == 'hammer-catalog' else 'false')
    fixture = ROOT / 'Scripts/WorldSaveTests/Fixtures/world-format-1'
    helpers = Path(__file__).with_name('actor_action_scene.script').read_text().replace(
        '__OUTPUT__', json.dumps(str(output))).replace('__WORLD__', json.dumps(str(fixture)))
    script = output / 'input.script'
    script.write_text(helpers + f"\nvar scene = {json.dumps(args.scene)};\n" + main_script)
    baseline.connect(False, validate_runtime=False)
    if args.scene in ('crowd', 'crowd-mixed'):
        pid = int(os.environ['CULTIWAY_DEV_PID'])
        concurrent = other_games(pid)
    long_run = args.scene.startswith('staged-') or args.scene in ('hammer-catalog', 'bow-catalog') or (
        args.scene == 'live-combos' and (args.opponents == 100 or args.weapon in ('shield', 'hammer', 'bow')))
    timeout = '210000' if long_run else '110000'
    result = baseline.call('run', str(script), timeout)
    if args.scene in ('crowd', 'crowd-mixed'):
        result['otherGamesAtBoundaries'] = sorted(set(concurrent + other_games(pid)))
    write_json(output / 'result.json', result)
    print(json.dumps(dict(output=str(output), result=result), ensure_ascii=False))
    if not result.get('passed'):
        raise SystemExit(1)


if __name__ == '__main__':
    main()
