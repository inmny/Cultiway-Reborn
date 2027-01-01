"""补录早期十四道、通用表和卷外。复用原术测试的伤者、工事、环境与敌对动作。"""
from pathlib import Path
import json,re,sys
import reprise as p
here=p.here
def banks():
    result={}
    for row in (here/'appendix.txt').read_text().splitlines():
        code,key,*picks=row.split()
        result.setdefault(code,[]).extend((key,'v4.'+x) for x in picks)
    assert len({i for v in result.values() for k,i in v})==251
    result['supply'].sort(key=lambda pair:pair[1])
    result['rivers']=[(k,f['level']) for k,line in list(p.reference()['volumes'].items())[:14] for f in line['forms']]
    return result
def batches(kind):
    for code,entries in banks().items():
        if code=='rivers' and kind not in ('pre','post'):continue
        # 一位传人单独起图。法阵、召物与改土不越镜，地面试招每组在清过的地面上进行。
        size=1 if code!='tile' else {'ranks':3,'words':6}.get(kind,11)
        for j in range(0,len(entries),size):yield '-'.join([kind,code,*map(str,range(j,min(len(entries),j+size)))])
def rows(tag):
    kind,code,*picks=tag.split('-')
    picks=[x for x in picks if x.isdigit()]
    m=p.archive() if kind=='pre' else p.catalog()
    db=banks()
    for j in map(int,picks):
        k,i=db[code][j]
        if kind=='opening' and code=='rivers':
            form=m['volumes'][k]['forms'][0]
            yield(j,k,form['basis'],0,[])
        elif code=='rivers':
            form=m['volumes'][k]['forms'][i-1]
            yield (j,k,form['basis'],i,[])
        elif kind=='ranks':
            for grade in (0,1,3,4):
                if not any(x.startswith('t') and x[1:].isdigit() and int(x[1:])!=grade for x in tag.split('-')[2:]):
                    yield(j,k,i,grade,[])
        elif kind=='words':
            for pos,mix in enumerate(p.variants(m['originals'][i])):
                if not any(x.startswith('w') and x[1:].isdigit() and int(x[1:])!=pos for x in tag.split('-')[2:]):
                    yield (j,k,i,2,mix)
        else:yield (j,k,i,2,[])
def asset(path):
    return (here.parents[1]/path).read_text()
def testbed(tag):
    kind,code=tag.split('-')[:2]
    setup,show=p.record.head()
    if code=='tile':return fixture(tag,setup)
    if code=='hand':
        setup=p.record.holy(setup,p.record.omens).replace("unit.joinCity(homeland);",'unit.joinCity(homeland);Put(homeland,"timer_build",600f);')
        fields=asset('UiTests/verify_spell_ink_fields.script')
        setup='using Cultiway.Content.Crafting; using Cultiway.Content.Sects; using Cultiway.Content.Combat;\n'+setup+'\nconst BindingFlags flags=F; var asm=typeof(ActorExtend).Assembly;\n'+fields[fields.index('void BeginBrew'):fields.index('var cases =')]
        setup=setup.replace(' EquipSchool(student,n);','')
    items=[f'{j}/{k}/{i}/{t}/'+','.join(w) for j,k,i,t,w in rows(tag)]
    src=setup+(p.record.here/'common.inc').read_text()+show[:show.index('int branch=')]+(here/'appendix.inc').read_text()
    src=src.replace('__TAPES__',','.join(map(json.dumps,items))).replace('__COURSE__','true' if code=='rivers' else 'false')
    for tok,txt in [('__CHOOSE__',(here/(code+'.inc')).read_text() if code!='rivers' else '')]:
        src=src.replace(tok,txt)
    if code!='rivers':
        high=' or '.join(str(j) for j,(_,i)in enumerate(banks()[code])if p.high(i))
        lock='lookAt=center+Vector2.up*rise;lens=scale;'
        if high:src=src.replace(lock,f'if((sample is {high}) && scale+rise<8.23f){{scale=7.86f;rise=1.63f;}}'+lock)
    return src.replace('1280,720','960,540').replace('EncodeToPNG(shot)','EncodeToJPG(shot,96)').replace('bytes.Length>24000','bytes.Length>2500').replace('ToString("D5")+".png"','ToString("D5")+".jpg"')
def fixture(tag,setup):
    text=asset('SpellDemos/verify_skill_v4_catalog.script').replace('GetType("Cultiway.Content.Skills.ActionSimulation")','GetType("Cultiway.Content.Skills.CombatTerrain")')
    # 保留原测试逐术的地面、第三人和矢道准备；读回施法日志和整段画面。
    src=text[:text.index('const string fixture')]+'''using Cultiway;
using System.Threading.Tasks;
if (!Application.persistentDataPath.Contains("cultiway-dev"))throw new Exception("仅限独立环境");
Game.Resume();await Game.WaitUntil(()=>World.world?.units!=null&&!SmoothLoader.isLoading(),3600);
var dir=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"ground-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
const string learnedProvider = "content.learned_spell_v4";
int rate=Time.captureFramerate,frameNo=0;
var failed=new List<string>();
void Check(bool ok,string info){if(!ok)throw new Exception(info);}
'''+setup[setup.index('const BindingFlags F='):setup.index('void Check(')]+setup[setup.index('object Static('):setup.index('object Way(')]+setup[setup.index('string ComposeArt('):setup.index('string[] Repertoire(')]
    src+='''
void Record(string path){
 var camera=World.world.camera;
'''+setup[setup.index(' var oldTarget=camera'):setup.index('// 同修脚本')]
    samples={k:line.strip().rstrip(',')for line in text.splitlines() if (m:=re.search(r'\(id: "(v4\.\w+)"',line)) for k in [m[1]]}
    specs=[]
    for j,k,i,t,w in rows(tag):
        sample=samples[i]
        specs.append(sample[:-1]+f', row: {j}, school: "{k}", tier: {t}, words: "{",".join(w)}")')
    src+=text[text.index('var tryLearn ='):text.index('var samples =')]+'var samples = new[]{\n'+',\n'.join(specs)+'\n};\n'
    src+='var chosen=new HashSet<string>();\n'+text[text.index('var results ='):text.index('        int damage = cast.Facts.Where')]
    src=src.replace('World.world.save_manager.loadWorld(fixture);','''var oldMap=World.world.map_stats;Randy.resetSeed(41731);Config.current_map_template="continent";
    Config.paused=false;World.world.generateNewMap();
    await Game.WaitUntil(()=>World.world.map_stats!=oldMap&&!SmoothLoader.isLoading()&&WorldboxGame.I.SpiritVeins.IsReady,3600);
    for(int readyFrame=0;readyFrame<70;readyFrame++)await Game.NextFrame();
    var photoScope=Read(Cultiway.ModClass.I,"SubWorldManager");
    Call(photoScope,"FocusMainWorld");
    for(int focusFrame=0;focusFrame<4;focusFrame++)await Game.NextFrame();
    Check(Read(photoScope,"FocusedInstanceId")==null,"主图仍未获得镜头");
    Time.captureFramerate=20;''').replace('Config.setWorldSpeed("x1"','Config.setWorldSpeed("x2"')
    src=src.replace('69f, 80f','68.4f, 78.3f').replace('forceZoom(9f)','forceZoom(6.15f)').replace('Size = 9f','Size = 6.15f').replace('ZoomOrthographic(9f)','ZoomOrthographic(6.15f)')
    src=src.replace('if (tile.Type.liquid || tile.Type.block) tile.setTileTypes(TileLibrary.soil_low, TopTileLibrary.grass_low);',
                    'tile.setTileTypes(TileLibrary.soil_low, TopTileLibrary.grass_low,true);')
    src=src.replace("void SetCamera()", """float lens=6.15f,rise=.8f,pan=2.9f;
void FocusTile(int j){
    // 脚位不变。巨相、水幕和升空术共用较高的上沿，近身操作留出脚下的格子。
    (lens,rise,pan)=j switch{
        67 => (11.43f,3.47f,1.71f),
        55 => (12.57f,1.12f,3.3f),
        117 => (10.96f,5.42f,2.45f),
        8 => (10.91f,1.73f,6.68f),
        130 => (10.42f,3.19f,1.52f),
        162 => (20.23f,.91f,4.51f),
        80 => (9.53f,1.23f,4.77f),
        146 => (8.31f,3.23f,1.73f),
        23 => (14.91f,.93f,3.31f),
        60 => (12.53f,.67f,3.06f),
        77 => (8.01f,.93f,2.51f),
        119 => (11.91f,1.16f,6.41f),
        104 => (23.79f,9.9f,2.31f),
        91 or 120 or 161 => (13.67f,1.09f,5.66f),
        30 => (12.07f,4.77f,3.35f),
        50 => (11.61f,1.39f,1.86f),
        76 or 110 or 123 or 124 => (9.83f,2.67f,1.97f),
        42 or 43 or 46 or 79 or 134 or 136 or 147 or 151 or 152 or 155 or 156 or 166 => (8.73f,2.43f,2.16f),
        37 or 32 or 98 or 99 or 109 or 145 or 159 => (9.07f,2.79f,2.59f),
        29 or 31 or 35 or 44 or 70 or 106 or 108 or 125 or 127 or 133 or 135 or 143 or 148 or 158 => (9.53f,1.51f,2.97f),
        0 or 5 or 11 or 15 or 18 or 38 or 47 or 54 or 57 or 68 or 71 or 116 or 149 or 153 or 154 or 157 or 160 => (7.89f,1.53f,3.47f),
        66 or 138 => (6.83f,1.13f,1.95f),
        118 => (8.42f,1.49f,2.31f),
        58 or 73 or 93 or 150 or 163 => (7.76f,1.6f,2.56f),
        _ =>(6.49f,1.19f,2.43f)
    };
}
void SetCamera()""")
    src=src.replace('new Vector3(68.4f, 78.3f, camera','new Vector3(source.x+pan,source.y+rise, camera').replace('Zoom(6.15f)','Zoom(lens)').replace('Size = 6.15f','Size = lens').replace('Orthographic(6.15f)','Orthographic(lens)')
    src=src.replace('        Vector2 point = source +','        Tile(source).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);\n        if(sample.check=="block")for(int u=-2;u<=5;u++)for(int v=-12;v<=12;v++)Tile(source+new Vector2(u,v)).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);\n        Vector2 point = source +')
    src=src.replace('    var visualPairs =',"""    SetCamera();
    for(int x=43;x<=93;x++)for(int y=64;y<69+Math.Abs(x-66)%3;y++)
         Tile(new Vector2(x,y)).setTileTypes(TileLibrary.shallow_waters,null,true);
    foreach(var q in new[]{(55,77),(56,75),(58,82),(62,81),(74,81),(59,73),(67,85),(76,86),(61,88),(79,79),(78,72),(80,70),(85,83),(89,75)}){
       var patch=Tile(new Vector2(q.Item1,q.Item2));
       if(!patch.hasBuilding())World.world.buildings.addBuilding("tree_green_1",patch,pCheckForBuild:false);
    }
    World.world.buildings.checkContainer();
    Config.paused=false;for(int warm=0;warm<18;warm++)await Game.NextFrame();Config.paused=true;
    // 按开场和收势各核对一次演武地。洞天入口会在新地生成，不能让它挡住后来才上场的两人。
    void CheckGround(Vector2 point) {
        for (int x=-4;x<=4;x++) for (int y=-4;y<=3;y++) {
            var building=Tile(point+new Vector2(x,y))?.building;
            Check(building?.asset?.type!="type_cultiway_natural_gate",
                "天然入口挡住试场，请只重开受影响的场次 "+point);
        }
    }
    var visualPairs =""")
    src=src.replace('int rate=Time.captureFramerate,frameNo=0;', 'int rate=Time.captureFramerate,frameNo=0; bool bubbles=PlayerConfig.optionBoolEnabled("talk_bubbles");PlayerConfig.setOptionBool("talk_bubbles",false);')
    src=src.replace('    Config.ui_main_hidden = hidden;','    Config.ui_main_hidden = hidden;PlayerConfig.setOptionBool("talk_bubbles",bubbles);')
    src=src.replace('foreach (var sample in samples)\n    {','foreach (var sample in samples)\n    {\n        visualPairs.Clear();FocusTile(sample.row);CheckGround(source);')
    # 农作实物在施法前已经种好。暂停城中后续施工，避免新营火替换正要观察的麦株。
    src=src.replace('caster.joinCity(city);','caster.joinCity(city);Put(city,"timer_build",600f);')
    src=src.replace('actor.setCurrentTile(Tile(point));','actor.setCurrentTile(Tile(point));actor.checkIsInLiquid();')
    src=src.replace('ActorExtend owner = Train(caster);','''ActorExtend owner = Train(caster);
        owner.GetCultisys<Xian>().level=sample.tier;
        owner.SetPowerLevel(Cultisyses.Xian.PowerLevels[sample.tier]);
        owner.MarkCultiwayStatsDirty();''')
    src=src.replace('        if (!TryPrepareLearnedSpell(owner, sample.id,','''        var words=sample.words.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
        string castId=sample.id;
        if(words.Length>0){
          Check(TryPrepareLearnedSpell(owner,castId,out _),"基础习得 "+castId);
          castId=ComposeArt(new{Rules=3,Basis=castId,Affixes=words});
        }
        if (!TryPrepareLearnedSpell(owner, castId,''')
    src=re.sub(r'string folder = PixelFxExport.Begin.*','string folder=dir;var casterStart=caster.current_position;int startClip=frameNo;float initial=owner.GetCultisys<Xian>().wakan;',src)
    src=src.replace('PixelFxExport.End();','').replace('await Game.WaitUntil(() => !PixelFxExport.Recording, 900);','')
    src=src.replace('value.Definition == sample.id','value.Definition == castId')
    src=src.replace('if (age > recordSeconds - .3f) break;', '''if(age>=(frameNo-startClip)*.05){SetCamera();Record(Path.Combine(dir,(frameNo++).ToString("D5")+".jpg"));}
            if(age>1.69&&cast.Finished||age>27)break;''')
    src=src.replace('if(age>1.69&&cast.Finished||age>27)break;',
                    'if(age>1.69&&cast.Finished||age>27){CheckGround(source);CheckGround(point);break;}')
    # 后一式若被拒绝，也要记下拒绝时的现场。地面余火会晚于火星本身熄灭。
    src=src.replace('var casterAtRejection = new { caster.id,', """
            File.AppendAllText(Path.Combine(dir,"denied.txt"),Newtonsoft.Json.JsonConvert.SerializeObject(new {
                sample.id, sample.words, sample.tier, site.tile_id,
                terrain=site.Type.id, nativeFlame=site.isOnFire(),
                remains=Static("Combat.SkillV4.WorldInfluence","Burning",site), paid=initial-owner.GetCultisys<Xian>().wakan
            })+Environment.NewLine);
            var casterAtRejection = new { caster.id,""")
    src=src.replace('results.Add(new { sample.id, passed = false' ,'failed.Add(sample.id+" "+sample.tier+" "+sample.words);results.Add(new { sample.id, passed = false')
    src+='''
        var marks=cast.Facts.Select(x=>new{t=Math.Round(x.WorldTime-started,3),action=x.Phase,hp=x.HealthLost,target=x.Target,point=new[]{x.Point.x,x.Point.y,x.Height},amount=x.Strength,shield=x.ShieldAbsorbed}).ToArray();
        results.Add(new{sample.school,sample=sample.row,sample.tier,words,slot=sample.id,id=castId,basis=sample.id,marks,subject=target?.id,
            wings=formationTargets.Select(u=>u?.id).ToArray(),frontSaved=!sweepRay||target.getHealth()==mainTargetLife,
            ward=guardSettlements.Select(pair=>new{after=pair.Key.After,hp=pair.Value.HealthLost,absorbed=pair.Value.ShieldAbsorbed}),
            releasedControl=!HoldsMovement(caster),
            crop=(grain||sprout)?new{before=grainBefore,after=plantedSpells.Select((s,j)=>s?.data!=null&&plantPlots[j].building==s?s.component_wheat.getCurrentLevel():-1).ToArray()}:null,
            camera=lens,rise,pan,version=2,home=new[]{casterStart.x-source.x,casterStart.y-source.y},goal=new[]{point.x-source.x,point.y-source.y},main=Read(photoScope,"FocusedInstanceId")==null,practiced=owner.GetCultisys<Xian>().level,start=startClip,frameNo,ended=cast.Finished,elapsed=World.world.getCurWorldTime()-started,paid=initial-owner.GetCultisys<Xian>().wakan,loss=marks.Sum(x=>x.hp)});
        if(Read(photoScope,"FocusedInstanceId")!=null)throw new Exception("试招期间离开主图");
        if(!cast.Finished||!marks.Any(x=>x.action.Contains("Released")))failed.Add(sample.id+" 未离手或收招");
        File.WriteAllText(Path.Combine(dir,"proof.json"),Newtonsoft.Json.JsonConvert.SerializeObject(results));
'''+text[text.rindex('        if (moves) crossing.'):]
    src=src.replace('    return results;\n}\nfinally','''    return new{dir,count=results.Count,failed};
}catch(Exception e){return new{dir,error=e.ToString()};}
finally''').replace('    if (PixelFxExport.Recording) PixelFxExport.End();','    Time.captureFramerate=rate;PlayerConfig.setOptionBool("talk_bubbles",bubbles);')
    src=src.replace('new Vector2(3.8f, flank)', 'new Vector2(2.95f, flank*.89f)')
    src=src.replace('        if (foldSail) targetStart +=', '''        if(crossFall){
            var castAxis=new Vector2(.77f,.64f).normalized;
            point=source+castAxis*sample.aim;
            targetStart=source+castAxis*sample.enemy;
        }
        if (foldSail) targetStart +=''')
    # 回甲的刃口随供力外移。内圈与外圈各站一人，五境、新旧和词条使用相同脚位。
    src=src.replace('        if (forkedFlame)\n            foreach (Actor upper', '''        if(orbitPlate){
            var radial=(targetStart-source).normalized;
            foreach(float away in new[]{2.24f,3.36f}){
                var scout=Make(source+radial*away,Actors.Gui.id);
                caster.addAggro(scout);scout.addAggro(caster);
                formationTargets.Add(scout);
            }
        }
        if (forkedFlame)
            foreach (Actor upper''')
    # 镜头四角留够取景余量，让真实树丛和滩岸进入视野。
    src=src.replace('row = 70; row <= 88; row++','row = 64; row <= 94; row++',1)
    src=src.replace('column = 61; column <= 82; column++','column = 43; column <= 93; column++',1)
    for suffix,direction in {'north':'Vector2.up','south':'Vector2.down','west':'Vector2.left','slope':'new Vector2(.61f,.79f).normalized','east':'Vector2.right'}.items():
        if '-'+suffix not in tag:continue
        src=src.replace('FocusTile(sample.row);','FocusTile(sample.row);pan=0f;rise=sample.row==67?3.65f:1.75f;lens=sample.row==67?11.76f:10.95f;')
        src=src.replace('        if (foldSail) targetStart +=',"""        var sightLine="""+direction+""";
        point=source+sightLine*sample.aim;targetStart=source+sightLine*sample.enemy;
        if (foldSail) targetStart +=""")
        # 夹角、旁靶和无伤空隙跟随瞄准基向量旋转。自身回旋式固定走整圈，左右翻身由本人朝向决定。
        src=src.replace('if (forkedFlame) targetStart += Vector2.up * .81f;', 'if(forkedFlame)targetStart+=Vector2.Perpendicular(sightLine)*.81f;')
        src=src.replace('upper.current_position - Vector2.up * 1.62f','upper.current_position-Vector2.Perpendicular(sightLine)*1.62f')
        src=src.replace('source + Vector2.right * 2.49f','source+sightLine*2.49f')
        src=src.replace('point + new Vector2(.72f, .69f)','point+sightLine*.72f+Vector2.Perpendicular(sightLine)*.69f')
        src=src.replace('targetStart + Vector2.up * 2.10f','targetStart+Vector2.Perpendicular(sightLine)*2.10f')
        src=src.replace('        if (!ActiveAbilityService.TryUse(owner, handle, order,', '''        if(orbitPlate)caster.setFlip(sightLine.x>=0);
        if (!ActiveAbilityService.TryUse(owner, handle, order,''')
        src=src.replace('lens=sample.row==67?11.76f:10.95f;', 'lens=sample.row==67?11.76f:10.95f;if(sample.row is 1 or 6 or 133 or 141 or 148 or 152){lens=6.94f;rise=.72f;}')
        src=src.replace('Vector2 finish = new Vector2(source.x, archer.current_position.y);','Vector2 finish=source;')
        src=src.replace('new Vector2(source.x, shooter.current_position.y)','source')
    if '-far' in tag:
        src=src.replace('FocusTile(sample.row);','FocusTile(sample.row);pan=41;rise=30;lens=11.69f;')
    if '-wide' in tag:src=src.replace('FocusTile(sample.row);','FocusTile(sample.row);lens=39f;')
    # 拨翎的两种远置出口都要先蓄势。主片给同一记足够长的抛起，试场另留低抛落空的对照。
    if '-low' not in tag:
        src=src.replace('member.addForce(0f, 0f, 1.75f, pIgnorePosHeight: true);',
                        'member.addForce(0f, 0f, nudgeFeather?2.72f:1.75f, pIgnorePosHeight: true);')
    if any(i=='v4.flame_ring' for _,_,i,_,_ in rows(tag)):
        inside=(here/'ring.inc').read_text().replace('__WALL__','true'if '-iron'in tag else 'false')
        src=src.replace('        string folder=dir;',inside+'        string folder=dir;')
        stamp='double age = World.world.getCurWorldTime() - started;'
        src=src.replace(stamp,stamp+'''
            if(recipients.Count>0&&lastFeet.Count==0&&age>=.20){
                var member=((IEnumerable)Read(Read(cast,"runner"),"Parts")).Cast<object>().First();
                var matrix=(Vector3)Read(Read(member,"Frame"),"Size");
                var forward=(Vector2)Read(Read(member,"Frame"),"Forward");
                fireWidth=1f/Mathf.Sqrt(forward.y*forward.y/(matrix.x*matrix.x)+forward.x*forward.x/(matrix.y*matrix.y));
                lastFeet.AddRange(recipients.Select(z=>Vector2.Distance(z.current_position,source)));
            }''')
        src=src.replace("releasedControl=!HoldsMovement(caster),","releasedControl=!HoldsMovement(caster),recipientIds=recipients.Select(z=>z.id).ToArray(),firstFeet,lastFeet,fireWidth,")
    if '-shatter' in tag:src=src.replace('bool shatterGuard = sample.check == "spiritGuardShatter";','bool shatterGuard=wearableGuard;')
    high=' or '.join(str(j)for j,(_,i)in enumerate(banks()['tile'])if p.high(i))
    src=src.replace('};\n}\nvoid SetCamera()',f'}};\n    if((j is {high}) && lens+rise<8.23f){{lens=7.86f;rise=1.63f;}}\n}}\nvoid SetCamera()')
    return src.replace('1280,720','960,540').replace('EncodeToPNG(shot)','EncodeToJPG(shot,96)').replace('bytes.Length>24000','bytes.Length>2500')
if __name__=='__main__':
    p.record.script=testbed
    if sys.argv[1] in ['pre','post','words','ranks']:p.run(batches(sys.argv[1]))
    else:p.run(sys.argv[1:])
