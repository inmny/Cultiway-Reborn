"""共用独立游戏副本，先以 navigation.py 生成双城档，再逐段记录游戏画面。"""
from pathlib import Path
from textwrap import indent
import sys
import json

here = Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent))
from run import dev, read, write

def record(output, name):
    common = read(here/'scene.script') + '\n' + read(here.parent/'population_world.script')
    template, _, setup = name.partition('-')
    animal, _, equipment = setup.partition('-')
    action = read(here / (template + '.script'))
    action = action.replace('    //__VOYAGE__', read(here/'port.script').rstrip()) if '//__VOYAGE__' in action else action
    if '//__COUNCIL__' in action:
        common = 'using Civics = Cultiway.Core.Institutions;\n' + common
        action=action.replace('    //__COUNCIL__',read(here/'statutes.script').rstrip())
    if '//__UNIONS__' in action:
        action=action.replace('    //__UNIONS__',read(here/'unions.script').rstrip()) + '\n    } finally { Config.setWorldSpeed("x1",false); WorldCalendar.SetDaySeconds(oldDay); realm.SetValue(oldRealm); }\n'
    if '//__WORKS__' in action:
        action = action.replace('    //__WORKS__',read(here/'foundry.script').rstrip()) + '\n    } finally { realm.SetValue(oldRealm); }\n'
    if '//__PASTURE__' in action:
        yard = read(here / 'corral.script').rstrip()
        yard = yard.replace('__CAPTURE__', '' if template == 'farmcheck' else 'Begin();')
        action = action.replace('    //__PASTURE__', yard)
    if '//__LAB__' in action:
        lab=read(here/'lab.script').rstrip()
        action=action.replace('    //__LAB__',lab)
    if '//__ENTRANCE__' in action:
        animal = animal or 'ox'
        action = action.replace('    //__ENTRANCE__',read(here / 'entrance.script').rstrip())
        if template == 'inside':
            action = action.replace('    //__TEACH__','')
    action = action.replace('    //__CAVE__', read(here / 'cave.script').rstrip())
    if '//__TEACH__' in action:
        pad = "            " if template == 'tandem' else "    "
        action = action.replace(pad+"//__TEACH__", indent(read(here / 'teach.script').rstrip(), pad[4:]))
    if "//__SADDLE__" in action:
        action = action.replace("        //__SADDLE__", indent(read(here / "saddle.script").rstrip(), "    "))
    if animal:
        choices = {'ox': '"cow"', 'horse': 'Cultiway.Content.Actors.Horse.id',
                   'tiger': 'Cultiway.Content.Actors.WhiteTiger.id', 'dragon': 'Cultiway.Content.Actors.QingLong.id',
                   'wyvern': 'Cultiway.Content.Actors.FireWyvern.id', 'shell': 'Cultiway.Content.Actors.XuanWu.id',
                   'eagle': 'Cultiway.Content.Actors.Eagle.id'}
        action = action.replace('__SPECIES__', choices[animal])
    # 物种与武器是独立的镜头参数。运行时没有物种与姿势、武器的对应表。
    action = action.replace("__AWAKEN__", "false" if template == "ride" and animal in ("horse", "ox") else "true")
    if '//__SEED__' in action:
        action = action.replace('    //__SEED__', read(here/'seeded.script').partition('    //__YEARS__')[0])
    if '//__YEARS__' in action:
        action = action.replace('    //__YEARS__', read(here/'decades.script').rstrip())
    if template in ("fight", "duel"):
        equipment = equipment or {"ox": "blade", "horse": "spear", "tiger": "bow"}[animal]
        weapon, style, technique, distance, title = {
            "blade": ("sword_iron", "Duelist", "CommittedStrike", 2, "骑乘挥剑"),
            "spear": ("spear_iron", "Lancer", "FormationCharge", 5, "挺枪冲阵"),
            "bow": ("bow_iron", "Bowman", "BowQuick", 6, "骑射快箭")
        }[equipment]
        for slot, value in zip(("WEAPON", "STYLE", "ATTACK", "GAP", "TITLE"),
                               (weapon, style, technique, distance, title)):
            action = action.replace("__" + slot + "__", str(value))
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
