"""同一份已学法诀经正式面授、讲道、成书，再由读者跨存档施用。"""
import sys,re
from pathlib import Path
import reprise as p
here=Path(__file__).resolve().parent
base=p.script
# 由第一卷的持有人传给后辈。卷中有配方的，原术、进阶及其中一条旁支各带一份。
cases={'sabre':('Xian','ebb_cut'),'flood':('Yao','dragon_water'),'evocation':('Magic','mana_bullet'),
       'knblade':('Knight','edge_light'),'vitality':('Knight','vigor_burst')}
def script(tag):
    k=tag.split('-')[1]
    path,core=cases[k]
    src=base(f'ledger-{p.book[k]}-{k}')
    src=src[:src.index('string[] IndexOf(ActorExtend')]
    src=src.replace('var owner=Adept(', """
// 真实图书馆先完工再招收弟子，留出的过场时间不占用授课机会。
var shelf=map.tiles_list.Where(t=>t.zone?.city==city && !t.hasBuilding() && t.Type.ground && !t.Type.block)
 .OrderBy(t=>Math.Abs(t.x-field.x+7)+Math.Abs(t.y-field.y-4)).First();
var storage=map.buildings.addBuilding("library_human",shelf,pCheckForBuild:false);
map.buildings.checkContainer();
await RunFor(1.6f);
Check(storage!=null&&city.hasBookSlots(),"城中无书架 "+city.countBookSlots()+" / "+storage?.asset.book_slots);
var owner=Adept(""")
    if path=='Knight':
        # 后辈只练成持械门槛；LearnStyle 会同时把整卷教完，不能用它预设听课者。
        src=src.replace('ActorExtend Adept(int i,int tier){','ActorExtend Adept(int i,int tier,bool lesson=true){')
        src=src.replace('KnightTechniqueSkills.LearnStyle(holder,styles[n]);','if(lesson)KnightTechniqueSkills.LearnStyle(holder,styles[n]);')
    n,stage=re.search('var owner=Adept\\((\\d+),(\\d+)\\);',src).groups()
    more=list(p.catalog()['volumes'][k]['forms'])
    if k=='knblade': selected=['v4.turn_blade']
    else:selected=[more[0]['id'],more[-1]['id']]
    return src+(here/'transmission.inc').read_text().replace('__N__',n).replace('__STAGE__',stage+(',false'if path=='Knight'else'')).replace('__PATH__',path).replace('__SPELLS__',','.join('"'+v+'"'for v in ['v4.'+core,*selected]))
if __name__=='__main__':
    p.record.script=script
    p.run(sys.argv[1:] or ['teach-'+k for k in cases])
