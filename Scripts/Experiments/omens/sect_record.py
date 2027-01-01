"""各卷共用第二卷的正式入口编排、保存、施放和实录。"""
import json,shutil,sys,subprocess
from pathlib import Path
import verify
here=Path(__file__).resolve().parent
root=here.parents[2]
out=root/'artifacts/third'
out.mkdir(parents=True,exist_ok=True)
schools=['sword','sabre','body','mind','mirage','mandate','astral']

def run(tag,rites=False,adverse=False):
    out=root/('artifacts/fifth' if adverse else 'artifacts/fourth' if rites else 'artifacts/third')
    out.mkdir(parents=True,exist_ok=True)
    order=['hostility','maw','tempter','weal'] if adverse else ['crimson','spectre','ossuary','brood'] if rites else schools
    template={'check':'checks','natural':'natural','scene':'worlds','threads':'threads','custody':'custody','plain':'duel','duel':'duel','catalog':'restore'}.get(tag,'show')
    if adverse and tag=='short':template='custody'
    if (adverse or rites) and tag in ('long','veil'):template='duel'
    name='dao_'+template
    source=verify.script(name)
    old=(here/(name+'.script')).read_text().strip()
    assert old in source
    head=source[:source.index(old)]
    if 'string[] elements=' in head:
        head=head[:head.index('string[] elements=')]+'string[] elements='+json.dumps(order).replace('[','{').replace(']','}')+';\n'+head[head.index('object LineAt('):]
        head=head.replace(' return student;\n}', ' EquipSchool(student,n);return student;\n}')
        if adverse:
            head+=(here/'lineage.inc').read_text()+(here/'adverse.inc').read_text()
        elif rites:
            head+=(here/'lineage.inc').read_text().split('void Progress(')[0]+(here/'rite.inc').read_text()
        else:
            head+=(here/'sect.inc').read_text()
    text=old
    if tag=='check':
        text=old.replace('==70','=='+str(5*len(order))).replace(' var student=Adept(0,g);','').replace('  var id=Initiate(student,i,g);','  var student=Adept(i,g);var id=Initiate(student,i,g);')
    elif tag=='catalog':
        text=old.replace('__OLD_DIR__',str(root/'artifacts/dao'))
    elif tag=='scene':
        text=old.replace('Adept(5,4)','Adept(3,4)').replace('Initiate(owner,5,4)','Initiate(owner,3,4)')
    elif template=='custody':
        text=old.replace('ordering["time"]','ordering["body"]')
    elif tag=='natural':
        text=old[:old.index('var archer')]+'''System.IO.File.WriteAllText(dir+"/natural.json",Newtonsoft.Json.JsonConvert.SerializeObject(won));
return new{dir,won};'''
    elif template=='duel':
        # 共用同一场地、人物起点、计时和跟拍。配表只决定入场时所学与初始气血。
        fights={
            'duel':(0,4,280,'whet_edge chase_sword sword_vow','lost_path fog_steps false_body'),
            'plain':(3,6,625,'thread_pull open_eyes soul_bell','orbit_well fire_star north_star')}
        if rites:
            fights={
                'duel':(0,2,240,'blood_edge draw_blood blood_river','grave_hand corpse_order grave_fog'),
                'long':(0,2,465,'blood_edge draw_blood blood_river','grave_hand corpse_order grave_fog'),
                'plain':(3,2,232,'spirit_gu charm_gu hive_call','bone_vest grave_hand corpse_order'),
                'veil':(1,0,236,'hungry_host soul_rope soul_claw','blood_edge draw_blood blood_river')}
        if adverse:
            fights={
                'duel':(0,1,244,'war_charge war_roar forge_edge','swallow_star eat_spell refine_meal'),
                'plain':(2,3,144,'heart_lure demon_seed bewitch','take_luck pass_doom call_calamity'),
                'veil':(1,2,241,'swallow_star eat_spell refine_meal','demon_shadow heart_lure demon_seed'),
                'long':(3,0,196,'read_weal take_luck pass_doom','war_charge forge_edge war_roar')}
        a,b,hp,left,right=fights[tag]
        text=old.replace('var left=Adept(5,tier);var right=Adept(1,tier);',f'var left=Adept({a},tier);var right=Adept({b},tier);')
        text=text.replace('Initiate(p,thunder?5:1,4);',f'Initiate(p,thunder?{a}:{b},2);').replace('scrollRank=4','scrollRank=2')
        text=text.replace('Learn(p,thunder?"v4.unseen_wind":"v4.venom_moth");',f'''foreach(var key in (thunder?"{left}":"{right}").Split(' '))Learn(p,"v4."+key);''')
        text=text.replace('a.setHealth(a.getMaxHealth())',f'a.setHealth(Math.Min({hp},a.getMaxHealth()))')
        if adverse and tag in ('plain','long'):
            text=text.replace('thunder?-4.1f:4.1f','thunder?-2.45f:2.45f').replace('AssetManager.actor_library.get("wolf").kingdom_id_wild','"mad"')
        if rites and tag=='veil':
            head=head.replace('Trust(person);return;','BindSouls(person);return;')
    elif (tag[0] in 'gv'  and tag[1:].isdigit()) or tag=='trial':
        is_mix=tag.startswith('v')
        grade=2 if is_mix else 4 if tag=='trial' else int(tag[1])
        intro=f'int tier={grade},beginAt=0,stopAt={6 if is_mix else len(order)};bool record={str(tag!="trial").lower()},variants={str(is_mix).lower()};'
        text=old.replace('int tier=4,beginAt=0,stopAt=14;bool record=false,variants=false;',intro).replace('int branch=5;',f'int branch={int(tag[1]) if is_mix else 0};')
        if not (rites or adverse) and is_mix and tag=='v1':
            text=text.replace('Affixes=new[]{"pierce_on_damage"}','Affixes=new[]{"scale_growth"}')
        text=text.replace('lens=6.1f;lookAt=center+Vector2.up*.47f;', 'lens=8.25f;lookAt=center+Vector2.up*1.39f;')
        text=text.replace('if(variants)Learn(p,skill);','if(variants)Learn(p,skill);a.data.stamina=100;').replace('int start=frameNo;', 'int start=frameNo;int reserve=a.data.stamina;').replace('var row=new{n,shot,tier','var row=new{n,shot,reserve,after=a.data.stamina,tier')
    elif tag=="ink":
        sample=verify.script("horizon_threads")
        text=sample[sample.index("var linesType="):]
        text=text[:text.index(" curves.Clear();")]+""" curves.Clear();
 foreach(string key in new[]{"JadeBlade","Crescent","Draw","Knuckle","Eye","Filament","Heart","Butterfly","Seal","Comet",
   "SwordFall","Rend","Quake","Colossus","Hands","Pulses","Mirrors","Rampart","Flags","Shower"}) Add("SectInk",key);
 foreach(string key in new[]{"Mist","Orbit"}) curves.Add((Delegate)T("Visuals.PixelFx.SectInk").GetField(key,F).GetValue(null));
}
"""+text[text.index("var poses="):]
        text=text.replace("args[Array.FindIndex(poseCtor.GetParameters(),x=>x.Name==\"extrusion\")]=axis;",'args[Array.FindIndex(poseCtor.GetParameters(),x=>x.Name=="extrusion")]=new Vector2(4,1);')
    elif adverse and tag=='reap':
        text=(here/'adverse_cases.script').read_text()
        text=text.replace(' var p=Adept(i,2);', ' if(key!="v4.gather_malice")continue;var p=Adept(i,2);p.GetComponent<PracticeReserve>().Guard=0;')
        text=text.replace('  var row=new{key,i,','  var paid=Balance(p);Days(4);var row=new{key,i,pending=paid.Pending,')
    elif adverse and tag=='life':
        text=(here/'adverse_cases.script').read_text().replace('for(int i=0;i<2;i++)foreach','for(int i=2;i<4;i++)foreach')
    elif rites and tag=='life':
        text=(here/'rite_cases.script').read_text().replace('for(int i=0;i<2;i++)foreach','for(int i=2;i<4;i++)foreach')
    elif tag!='threads':
        text=(here/(('adverse_' if adverse else 'rite_' if rites else 'sect_')+tag+'.script')).read_text()
    if adverse:
        if template=='show':
            text=text.replace('int reserve=a.data.stamina;', 'float reserve=Stock(p,n);').replace('after=a.data.stamina','after=Stock(p,n)')
            text=text.replace('   Stay(a,origin);','   if(n==1){wolf.GetExtend().NewCultisys(Cultisyses.Xian);wolf.GetExtend().GetCultisys<Xian>().wakan=32;}\n   Stay(a,origin);')
        if template=='custody':
            text=text.replace('ordering["body"]','ordering["maw"]').replace('Essence=7,Blood=7','Stomach=7,Flavour=1')
            text=text.replace('Read(m,"Teaching")','Call(m,"Lesson",3)').replace('赤河换骨经','吞元经')
            text=text.replace('var cause=T(', 'var savedReserve=e.GetComponent<PracticeReserve>();var cause=T(')
            text=text.replace('Check(HasArt(returned)&&reserve.Essence==7,"术或真血遗失");','''var expectedReserve=(PracticeReserve)Call(savedReserve,"At",reserve.Day);
Check(HasArt(returned)&&Math.Abs(expectedReserve.Stomach-reserve.Stomach)<.0001&&reserve.Flavour==expectedReserve.Flavour,"进度与在场不一致 "+reserve.Stomach+"/"+reserve.Flavour+" 对 "+expectedReserve.Stomach);''')
            text=text.replace('reserve.Essence,split','reserve.Stomach,reserve.Flavour,dayDelta=reserve.Day-savedReserve.Day,expectedAmount=expectedReserve.Stomach,split')
            if tag=='short':text=text.replace('720*WorldCalendar','4*WorldCalendar').replace('days=720','days=4')
        if tag=='ink':
            text=text[:text.index(' curves.Clear();')]+''' curves.Clear();
 foreach(string key in new[]{"Scar","Pennon","VoidPearl","Fang","Cinder","Sigh","Gaze","Seed","Obol","Pointer","WarCourt","WarDrum","Eclipse","Masquerade","Orrery"})Add("RiteInk",key);
}
'''+text[text.index('var poses='):]
    if rites:
        if template=='show':
            text=text.replace('int reserve=a.data.stamina;', 'float reserve=Stock(p,n);').replace('after=a.data.stamina','after=Stock(p,n)').replace('Stay(a,origin);Stay(wolf,end);','Stay(a,origin);Stay(wolf,end);if(n>=2)Stay(Partner(p),origin+new Vector2(-.83f,.48f));').replace('Ready(a,center-Vector2.right*50);','if(n>=2&&Partner(p)!=null)Ready(Partner(p),center-Vector2.right*46);Ready(a,center-Vector2.right*50);')
        if tag=='scene':text=text.replace('Adept(3,4)','Adept(0,4)').replace('Initiate(owner,3,4)','Initiate(owner,0,4)')
        if tag=='custody':text=text.replace('ordering["body"]','ordering["crimson"]')
        if template=='duel':
            text=text.replace('  a.cancelAllBeh();','  if(Partner(p)!=null){ Ready(Partner(p),a.current_position+Vector2.up*.66f);Partner(p).setKingdom(a.kingdom); }\n  a.cancelAllBeh();')
        if tag=='ink':
            text=text[:text.index(' curves.Clear();')]+''' curves.Clear();
 foreach(string key in new[]{"Artery","Sickle","Thread","Wisp","Lantern","Chain","Claw","Spear","Verdict","Wasp","Borer","Moth","BloodSea","Gate","Procession","Lamps","Fortress","Rupture","Swarm","Hive"})Add("RiteInk",key);
}
'''+text[text.index('var poses='):]
    s=head+'try{\n'+text+'\n}catch(Exception ex){return new{error=ex.ToString()};}'
    s=s.replace('1280,720','960,540').replace('EncodeToPNG(shot)','EncodeToJPG(shot,97)').replace('bytes.Length>24000','bytes.Length>2500').replace('ToString("D5")+".png"','ToString("D5")+".jpg"')
    if tag=='force':
        s=s.replace('var c=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().First(x=>x.Definition==skill);','var c=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().First(x=>x.Definition==skill && Read(x,"Caster")==unit);')
    case=out/(tag+'.script');case.write_text(s)
    log=out/(tag+'.log')
    with log.open('w') as f:
        p=subprocess.run([sys.executable,'.agents/skills/develop/scripts/dev.py','run',str(case),'--timeout','320'],cwd=root,stdout=f,stderr=subprocess.STDOUT)
    if p.returncode:raise RuntimeError(log.read_text()[:640])
    r=json.loads(log.read_text())['result']['Result']
    print(tag,str(r)[:450],flush=True)
    if isinstance(r,dict) and r.get('dir'):
        src=Path(r['dir']);target=out/tag
        target.mkdir(exist_ok=True)
        for f in src.iterdir():
            if f.suffix in ('.json','.jpg'):shutil.copyfile(f,target/f.name)
    if isinstance(r,dict) and (r.get('error') or r.get('issues')):raise RuntimeError(str(r)[:800])
if __name__=='__main__':
    for t in sys.argv[1:]:run(t)
