"""第二卷补遗。独立启动后按参数运行，保留实机原始结果和固定相机逐帧记录。"""
from pathlib import Path
import json,sys,subprocess,shutil
import verify

here=Path(__file__).resolve().parent
root=here.parents[2]
out=root/'artifacts/complete'
out.mkdir(exist_ok=True,parents=True)
def run(tag):
    template={'finale':'dao_duel','scene':'dao_worlds','custody':'dao_custody','duel':'dao_duel','threads':'dao_threads','restore':'dao_restore','checks':'dao_checks'}.get(tag,'dao_show')
    body=(here/(template+'.script')).read_text().strip()
    new=body
    if template=='dao_show':
        new=body[:body.index('int branch=')]+(here/'dao_field.script').read_text().replace('__GROUP__',tag)
    if tag=='lineage':new=(here/'dao_lineage.script').read_text()
    if tag=='restore':new=new.replace('__OLD_DIR__',str(root/'artifacts/dao'))
    if tag=='custody':
        new=new.replace('bool HasArt','Learn(e,"v4.borrow_hour");Learn(e,"v4.transplant");\nbool HasArt').replace('return moves.Any','return moves.Any(x=>x.EntryId=="v4.borrow_hour")&&moves.Any(x=>x.EntryId=="v4.transplant")&&moves.Any')
    if tag=='scene':
        new=new.replace('var mantra=Initiate(owner,5,4);','string mantra="v4.fulgur_net";Learn(owner,mantra);').replace('var ability=ResolveMove','''foreach(string idOnly in new[]{"transplant","exchange","divert","draw_metal","fetch","move_rock","purify","dissolve","meld","breath"}){
 var recipe=Static("Combat.SkillV4.SpellV4Catalog","RecipeFor","v4."+idOnly);
 Check(!(bool)Static("Combat.SkillV4.SpellPort","InScene",recipe),"越界 "+idOnly);
}
var ability=ResolveMove''')
    if template=='dao_duel':
        new=new[:new.index('  // 两人')]+'''  foreach(var name in (thunder?"fulgur_net thunder_finger storm_pass gold_mail":"grave_wind soul_snare caustic exorcise split_mail").Split(' '))Learn(p,"v4."+name);
'''+new[new.index('  Ready(a,center'):];new=new.replace('scrollRank=4','scrollRank=0')
    if tag=="finale":
        new=new.replace("a.setHealth(a.getMaxHealth())","a.setHealth(Math.Min(235,a.getMaxHealth()))")
    if tag=="objects":new=(here/'dao_objects.script').read_text()
    text=verify.script(template).replace(body,'try{\n'+new+'\n}catch(Exception ex){return new{error=ex.ToString()};}')
    text=text.replace('1280,720','960,540').replace('EncodeToPNG(shot)','EncodeToJPG(shot,97)').replace('bytes.Length>24000','bytes.Length>2500').replace('ToString("D5")+".png"','ToString("D5")+".jpg"')
    case=out/(tag+'.script');case.write_text(text)
    log=out/(tag+'.log')
    with log.open('w') as f:
        p=subprocess.run([sys.executable,'.agents/skills/develop/scripts/dev.py','run',str(case),'--timeout','340'],cwd=root,stdout=f)
    if p.returncode:raise RuntimeError(log.read_text()[-880:])
    r=json.loads(log.read_text())['result']['Result']
    print(tag,str(r)[:580],flush=True)
    if isinstance(r,dict) and r.get('dir'):
        src=Path(r['dir']);target=out/tag
        target.mkdir(exist_ok=True)
        for f in src.iterdir():
            if f.suffix in ('.json','.jpg'):shutil.copyfile(f,target/f.name)
    if isinstance(r,dict) and r.get('error'):raise RuntimeError(r['error'][:480])
for tag in sys.argv[1:]:run(tag)
