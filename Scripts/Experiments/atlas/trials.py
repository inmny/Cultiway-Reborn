"""复用同一批洞天、城册回场和真实施放试验，只替换本轮的画稿和法术。"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path('Scripts/Experiments/omens').resolve()))
import verify
def case(key,anchor):
 s=verify.script('horizon_'+key)
 tail=s[s.index(anchor):]
 return s.replace(tail,'try{\n'+tail+'\n}catch(Exception ex){return new{error=ex.ToString()};}')
d=Path('artifacts/atlas')
s=case('threads','var linesType=')
s=s.replace(' curves.Clear();',''' curves.Clear();
 Add("GateInk","Passage");
 foreach(string k in new[]{"Grove","Whirlpool","Enclosure","Breach","Collapse","Fish","Talisman","Hour","Twister","River","Nest","Echoes","Pod","Pinwheel","Knot"})Add("MeridianInk",k);
 foreach(string k in new[]{"Stones","Scroll","Kiln","Tide","Wraith","Strings"})Add("ArtInk",k);
 foreach(string k in new[]{"Grit","Leaves","Current","Foliage","Bloom","Outlet","Flare","Unravel","Steam","Ripples"})Add("InkPatterns",k);
''')
s=s.replace(".GetMethod(key,F)",".GetMethods(F).Single(m=>m.Name==key&&m.GetParameters().Length==3&&m.GetParameters()[0].ParameterType==linesType)")
(d/'thread.script').write_text(s)
s=case('batch','var spellBatch=')
s=s.replace('"v4.sun_crow","v4.moon_eclipse","v4.fold_space","v4.venom_moth"','"v4.tide_arrow","v4.well_prison","v4.bramble_grove","v4.hungry_void"')
s=s.replace('lens=8;', 'Time.captureFramerate=24;lens=8;').replace('var spellBatch=', 'var spellBatch=').replace('try{\n lens','try{\n lens')
s=s.replace('var casts=new List<object>();','var casts=new List<object>();int rate=Time.captureFramerate;')
s=s.replace('verify.SetValue(ink,true);','verify.SetValue(ink,true);double began=map.getCurWorldTime();').replace('  peak=Math.Max','  if(map.getCurWorldTime()-began>=frameNo*.05)Collect();\n  peak=Math.Max').replace('var result=new{casters=', 'var result=new{dir,frameNo,casters=').replace('ReleaseView();','Time.captureFramerate=rate;ReleaseView();').replace('1280,720','960,540').replace('EncodeToPNG(shot)','EncodeToJPG(shot,94)').replace('bytes.Length>24000','bytes.Length>2500').replace('ToString("D5")+".png"','ToString("D5")+".jpg"')
(d/'rush.script').write_text(s)
(d/'world.script').write_text(case('worlds','var worlds=manager;').replace('var mantra="v4.sun_crow"','var mantra="v4.tide_arrow"'))
s=case('custody','var m=CultivateMethods.KillAbsorb;')
s=s[:s.index('string[] book=horizon')] + '''string[] book={"v4.tide_arrow","v4.bramble_grove","v4.hungry_void","v4.rift","v4.well_prison","v4.yesterday","v4.afterimage","v4.iron_hammer","v4.wind_step","v4.earth_spike","v4.play_stone","v4.brush_tiger","v4.frost_bank","v4.sand_jaws"};
''' + s[s.index('foreach(string idSkill in book)'):]
(d/'custody.script').write_text(s)
# 沉钉用三格内的目标，洞天只读场内体力，独立于主世界的血量。
s=(d/'world.script').read_text().replace('var mantra="v4.tide_arrow"','var mantra="v4.heavy_nail"').replace('Join(enemy,16*32+19)','Join(enemy,16*32+15)')
s=s.replace('int hp=enemy.getHealth();','var stamina=(Dictionary<string,float>)Read(to,"Reserves");stamina["stamina"]=50;int hp=enemy.getHealth();')
s=s.replace('lost=hp-enemy.getHealth(),','lost=50-stamina["stamina"],')
(d/'reserve.script').write_text(s)
