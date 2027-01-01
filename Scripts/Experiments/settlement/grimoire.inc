// 从六人登神后的存档进入，试场逐项准备合格对象、交战关系与满灵性。清除前一项冷却以缩短检查。
await Load(Directory.GetDirectories(Path.GetDirectoryName(initial),"pantheon-*").OrderByDescending(Directory.GetLastWriteTimeUtc).First());
city=map.cities.list.OrderByDescending(c=>c.units.Count).First();spot=city.getTile();
var owners=((IDictionary)Read(Ledger(),"People")).Keys.Cast<long>().Select(id=>map.units.get(id)).ToArray();
var relation=AccessTools.Field(typeof(Cultiway.Core.Skills.Effects.SkillTargetRelationResolver),"FieldRelation");
var old=relation.GetValue(null);
var enemies=new HashSet<long>();
var report=new List<object>();var failures=new List<string>();
int immune=0;
var batch=AccessTools.Field(Part("Visuals.PixelFx.PixelWorldCast"),"Main").GetValue(null);
var active=Read(batch,"Active") as IList;
var ink=Read(batch,"Ink");
var verify=AccessTools.Property(ink.GetType(),"Verify");
int payments=0,spatial=0;
void Paid(long id,IReadOnlyList<SkillCastPaymentEntry> items){payments++;}
SkillCastPayment.Committed+=Paid;

var crop=BuildAt("wheat",map.tiles_list.First(t=>t.zone_city==city&&t.Type.ground&&!t.Type.block&&!t.hasBuilding()&&t.distanceTo(spot)<5));
var center=map.tiles_list.First(t=>t.Type.ground&&!t.Type.block&&t.x>24&&t.y>24&&t.x<MapBox.width-24&&t.y<MapBox.height-24&&t.zone_city==null&&
    Enumerable.Range(-5,11).All(i=>map.GetTile(t.x+i,t.y).Type.ground&&!map.GetTile(t.x+i,t.y).Type.block));
var statuses=new[]{"invincible","stunned","dodge","caffeinated","rage","burning","angry","shield","frozen","poisoned","slowness","spell_silence"};
void Reset(Actor actor){
    foreach(var s in statuses)if(actor.hasStatus(s))actor.finishStatusEffect(s);
    actor.updateStats();actor.data.health=actor.getMaxHealth();
}
try{
    var camera=map.camera;
    camera.transform.position=new Vector3(center.x,center.y,camera.transform.position.z);
    MoveCamera.instance.forceZoom(9);camera.orthographicSize=9;map.setZoomOrthographic(9);
    for(int f=0;f<5;f++)await Game.NextFrame();
    verify.SetValue(ink,true);
    int start=Number(ink,"Compared");
    relation.SetValue(null,new Func<long,long,int>((x,y)=>enemies.Contains(y)?-1:1));
    foreach(var a in owners){
        var p=Profile(a);var ext=a.GetExtend();
        a.data.age_overgrowth+=30;
        foreach(var handle in Arts(a).OrderBy(h=>h.EntryId)){
            string key=handle.EntryId;
            try{
                Reset(a);Place(a,center);
                Set(p,"Next",0d);Set(p,"HiddenUntil",0d);Set(p,"Spirit",100d);Set(p,"Updated",map.getCurWorldTime());
                ((IDictionary)Read(p,"Ready")).Clear();
                var guards=(IDictionary)Read(Ledger(),"Guards");
                if(guards.Contains(a.id)){
                    var guard=map.units.get((long)Read(guards[a.id],"Unit"));guards.Remove(a.id);
                    if(guard!=null)guard.die(true,AttackType.None,false,false);
                }
                var art=Use(domain+"PotionArts","Find",key);
                var spell=Read(art,"Spell");
                var basis=Read(spell,"Original");var mastered=Read(spell,"Mastered");
                var id=(string)Read(spell,"Id");
                var words=(string[])Use("Combat.SkillV4.SpellV4Catalog","AffixOptions",id);
                Check(Use("Combat.SkillV4.SpellV4Catalog","RecipeFor",id)==basis && words.Length>0,"配方或词条缺失");
                if((bool)Read(art,"Spatial"))spatial++;
                bool friend=(bool)Read(art,"Friendly");
                var site=map.GetTile(center.x+(key=="Miracle7"?4:2),center.y);
                // 先给只在命中时生效的猫步安排一只受保护的狼，不得交割或启动冷却。
                if(key=="Beast7"){
                    var ward=map.units.createNewUnit("wolf",site,pAdultAge:true,pSpawnWithItems:false);
                    map.units.checkContainer();Place(ward,site);Reset(ward);ward.addStatusEffect("invincible",4);
                    enemies.Add(ward.id);
                    var probe=new ActiveAbilityTarget(ward,ward.current_position);
                    var beforeBlock=payments;var startHp=ward.getHealth();var startSpirit=Read(p,"Spirit");
                    Check(ActiveAbilityService.CanUse(ext,handle,probe)&&!ActiveAbilityService.TryUse(ext,handle,probe,ActiveAbilityUseOrigin.Autonomous)&&
                        payments==beforeBlock&&ward.getHealth()==startHp&&Equals(Read(p,"Spirit"),startSpirit)&&((IDictionary)Read(p,"Ready")).Count==0,
                        "免疫命中仍有交割");
                    immune++;
                    enemies.Remove(ward.id);ward.finishStatusEffect("invincible");ward.die(true,AttackType.None,false,false);
                }
                var target=map.units.createNewUnit(friend||key=="Miracle8"?"human":"wolf",site,pAdultAge:true,pSpawnWithItems:false);
                map.units.checkContainer();Place(target,site);Reset(target);
                // 确认效果的试场把随机出生者设为与施术者同战力，隔离高阶免伤掷骰。
                target.GetExtend().SetPowerLevel(ext.GetPowerLevel());
                if(!friend)enemies.Add(target.id);
                else target.data.health=Math.Max(1,target.getMaxHealth()/4);
                if(key=="Miracle7")target.setAttackTarget(owners.First(o=>o!=a));
                if(key=="Demon6"){a.data.health=Math.Max(1,a.getMaxHealth()/2);a.addToInventory("meat",1);}
                if(key=="Beast9")target.addToInventory("meat",1);
                if(key is "Life4" or "Demon5" or "Demon8" or "Chaos7")a.data.health=Math.Max(1,a.getMaxHealth()/3);
                if(key=="Miracle0")target.addStatusEffect("poisoned",4);
                if(key=="Life0")target.addStatusEffect("burning",4);
                if(key=="Life7")target.addStatusEffect("poisoned",4);
                if(key=="Demon3")target.addStatusEffect("shield",4);
                if(key=="Life9")Place(a,crop.current_tile);
                var aim=key=="Life9"?new ActiveAbilityTarget(null,crop.current_tile.posV3):
                    new ActiveAbilityTarget(target,target.current_position);
                int before=payments;
                var provider=Activator.CreateInstance(Part(domain+"PotionAbilities"),true);
                bool can=(bool)Call(provider,"CanUse",ext,handle,aim);
                int hp=target.getHealth();
                bool ok=ActiveAbilityService.TryUse(ext,handle,aim,ActiveAbilityUseOrigin.Autonomous);
                Check(ok&&payments==before+1,"出手或扣款 "+ok+"/"+(payments-before)+" 可用 "+can+" 命 "+hp+"/"+target.getHealth()+" 闪 "+target.hasStatus("dodge")+" 盾 "+target.hasStatus("shield")+" 防 "+target.stats["armor"]+" 无敌 "+target.is_invincible);
                Check(!ActiveAbilityService.TryUse(ext,handle,aim,ActiveAbilityUseOrigin.Autonomous)&&payments==before+1,"冷却重复付款");
                var cast=active.Cast<object>().Last(x=>(string)Read(x,"Definition")==id);
                var facts=((IEnumerable)Read(cast,"Facts")).Cast<object>().Select(f=>(string)Read(f,"Phase")).ToArray();
                Check(facts.Length>1&&((IList)Read(Read(cast,"Visuals"),"echoes")).Count>0,"未交回结果与画稿");
                if(key=="Beast7")Check(facts.Any(x=>x.Contains("Damage"))&&target.getHealth()<hp,"猫步未实际命中");
                if(key=="Beast9")Check(target.inventory.getResource("meat")==0&&facts.Any(x=>x.Contains("ResourceDrained")),"没有真实取物");
                if(key=="Life7")Check(facts.Any(x=>x.Contains("StatusCleared"))&&facts.Any(x=>x.Contains("Healed")),"净疫未奏效");
                if(key=="Demon3")Check(target.getStatusesDict()["shield"].is_finished&&target.hasStatus("cursed")&&!target.getStatusesDict()["cursed"].is_finished&&facts.Any(x=>x.Contains("StatusCleared")),"破盾未附咒");
                if(key=="Life4")Check(facts.Any(x=>x.Contains("Healed")),"汲血没有实收");
                var description=(string)Use(domain+"PotionNames","Text",a,key+".Extra");
                Check(!string.IsNullOrWhiteSpace(description)&&!description.StartsWith("Cultiway."),"词条说明缺失");
                report.Add(new{key,id,description,words,original=Read(basis,"Traits"),completed=Read(mastered,"Traits"),facts});
                enemies.Remove(target.id);
                if(target.isAlive())target.die(true,AttackType.None,false,false);
            }catch(Exception err){failures.Add(key+" "+err.GetBaseException().Message+" "+err.GetBaseException().StackTrace?.Split('\n').First());}
        }
    }
    Check(failures.Count==0&&report.Count==60,"已释放 "+report.Count+" "+string.Join(" | ",failures.Take(8)));
    int peak=0;
    for(int j=0;j<34;j++){
        map.map_stats.world_time+=.04;
        Call(batch,"AdvanceTo",map.getCurWorldTime());
        peak=Math.Max(peak,Number(ink,"LastMarks"));
        if(j%3==0)await Game.NextFrame();
    }
    int compared=Number(ink,"Compared")-start;
    int remaining=active.Cast<object>().Count(x=>((string)Read(x,"Definition"))?.StartsWith("v4.potion.")==true);
    Check(compared>60&&peak>0&&!(bool)Read(ink,"Mismatch")&&remaining==0,$"画稿 {compared}/{peak}/{remaining}");
    Validate();return new{count=report.Count,immune,payments,spatial,compared,peak,remaining,report};
}finally{verify.SetValue(ink,false);relation.SetValue(null,old);SkillCastPayment.Committed-=Paid;}
