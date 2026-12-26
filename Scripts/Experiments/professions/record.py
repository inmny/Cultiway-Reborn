"""共用独立游戏副本，先以 navigation.py 生成双城档，再逐段记录游戏画面。"""
from pathlib import Path
import sys
import json

here = Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent))
from run import dev, read, write

def record(output, name):
    common = read(here/'scene.script') + '\n' + read(here.parent/'population_world.script')
    action = read(here / (name + '.script')).replace('    //__CAVE__', read(here / 'cave.script').rstrip())
    program = read(here / 'film.script').replace('//__ACTION__', action)
    script = output / (name+'.script')
    script.write_text((common+'\n'+program).replace('__SOURCE__',str(output/'world'))
        .replace('__CASE__',name).replace('__FOLDER__',str(output)))
    result = dev('default','run',script,'--timeout',250)['result']['Result']
    write(output/(name+'.json'),result)
    print(name,json.dumps(result,ensure_ascii=False)[:1150],flush=True)
    if not result['ok']: raise RuntimeError(result.get('error','未完成'))

if __name__=='__main__':
    for scene in sys.argv[2:]:
        record(Path(sys.argv[1]).resolve(),scene)
