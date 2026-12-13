"""Start a single survey in an already running disposable dev.py environment."""
import argparse
import json
import os
from pathlib import Path
import subprocess

SCENARIOS = {
    'continent': ('continent', 82417),
    'islands': ('islands', 48163),
    'plains': ('boring_plains', 91657),
    'eastern': ('continent', 82417),
    'shortday': ('continent', 82417),
    'mixed': ('continent', 82417),
}
parser = argparse.ArgumentParser()
parser.add_argument('scenario', choices=SCENARIOS)
parser.add_argument('directory', type=Path)
parser.add_argument('--probe', choices=['planners','guard'])
args = parser.parse_args()
folder = args.directory.resolve() / args.scenario
folder.mkdir(parents=True, exist_ok=True)
if args.probe and not (folder / 'start.json').exists():
    parser.error('Launch a world first.')
if (folder / (args.probe+'.log' if args.probe else 'start.json')).exists():
    parser.error('This survey has already started.')
template, seed = SCENARIOS[args.scenario]
filename = (args.probe or 'observe') + '.script'
source = Path(__file__).with_name(filename).read_text()
script = folder / filename
script.write_text(source.replace('__TEMPLATE__', template).replace('__SEED__', str(seed))
                  .replace('__SCENARIO__', args.scenario)
                  .replace('__OUTPUT__', str(folder).replace('"', '""')))
command = ['python3', '.agents/skills/develop/scripts/dev.py', '--name', args.scenario,
           'run', str(script), '--timeout', '180']
process = subprocess.run(command, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                         env=dict(os.environ, DOTNET_ROLL_FORWARD='Major'))
(folder / ((args.probe or 'launch') + '.log')).write_text(process.stdout)
if process.returncode:
    raw = json.loads(process.stdout)['error']
    if not raw.startswith('{'):
        raise SystemExit(raw)
    report = json.loads(raw)
    for item in report.get('Diagnostics', []):
        if item['Severity'] == 'error':
            print(item['Line'], item['Message'])
    raise SystemExit(str(report.get('Error'))[:900] or 'Failed')
print(json.loads(process.stdout)['result']['Result'])
