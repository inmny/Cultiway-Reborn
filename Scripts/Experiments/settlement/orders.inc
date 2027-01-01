// 同一落区预置十七名对手和一名同伴。只指定关系，选人、支付与伤害均由正式施放入口完成。
var a=Person(0);var friend=Person(1);
AscendTo(a,2,1);
Check(Supply(2,1)&&Supply(2,1)&&(bool)Use(domain+"PotionRites","Begin",a),"仪式缺件");
var p=Profile(a);Set(p,"Progress",Number(p,"Goal"));
Check((bool)Book("Ascend",a.id),"登神");
a.setStatsDirty();a.updateStats();
var foes=new List<Actor>();
for(int i=0;i<17;i++){
    var unit=map.units.createNewUnit("human",spot,pSpawnWithItems:false,pAdultAge:true);
    Place(unit,spot);unit.finishStatusEffect("invincible");unit.updateStats();foes.Add(unit);
}
map.units.checkContainer();
await ResumeFor(6);
Place(a,spot);Place(friend,spot);
foreach(var unit in foes){
    Place(unit,spot);unit.finishStatusEffect("invincible");unit.data.health=unit.getMaxHealth();
}
Set(p,"Spirit",100d);Set(p,"Updated",map.getCurWorldTime());
var owner=a.GetExtend();
var move=Arts(a).Single(h=>h.EntryId=="Calamity0");
var target=new ActiveAbilityTarget(foes[0],foes[0].current_position);
var relation=AccessTools.Field(typeof(Cultiway.Core.Skills.Effects.SkillTargetRelationResolver),"FieldRelation");
var old=relation.GetValue(null);
var enemies=new HashSet<long>(foes.Select(x=>x.id));
int count=0;double debit=0;
void Payment(long id,IReadOnlyList<SkillCastPaymentEntry> items){
    if(id==a.id){count++;debit+=items.Sum(x=>x.Spent);}
}
SkillCastPayment.Committed+=Payment;
try{
    relation.SetValue(null,new Func<long,long,int>((x,y)=>enemies.Contains(y)?-1:1));
    var selected=(Actor[])Use(domain+"PotionEffects","Contacts",a,foes[0],move.EntryId);
    Check(selected.Length==14&&selected.Distinct().Count()==14&&!selected.Contains(friend),$"命中人数 {selected.Length} 邻近 {Finder.getUnitsFromChunk(spot,2).Count()} 在场 {Use(world,"Present",foes[0])} 敌对 {Cultiway.Core.Skills.Effects.SkillTargetRelationResolver.IsHostile(a,foes[0])}");
    var provider=Activator.CreateInstance(Part(domain+"PotionAbilities"),true);
    var preview=Activator.CreateInstance(mod.GetType("Cultiway.Core.Skills.ActiveAbilities.AbilityAimPreview",true),true);
    Call(provider,"Preview",owner,move,target,preview);
    int marks=((IList)Read(preview,"Segments")).Count;
    Check(marks==29,"瞄准未标明全部触点 "+marks);
    int health=friend.getHealth(),initialSpirit=Number(p,"Spirit");
    Check(!ActiveAbilityService.TryUse(owner,move,new ActiveAbilityTarget(friend,friend.current_position),ActiveAbilityUseOrigin.Player),"命中友方");
    Check(count==0&&initialSpirit==Number(p,"Spirit"),"失败仍扣款");
    Check(ActiveAbilityService.TryUse(owner,move,target,ActiveAbilityUseOrigin.Player),"灾祸施放失败");
    Check(!ActiveAbilityService.TryUse(owner,move,target,ActiveAbilityUseOrigin.Autonomous),"自动出招重复付款");
    int affected=foes.Count(v=>!v.isAlive()||v.getHealth()<v.getMaxHealth()||v.hasStatus("burning"));
    Check(health==friend.getHealth()&&count==1&&debit==initialSpirit-Number(p,"Spirit")&&affected==14,
        $"命中或交割不符 {affected}/{count}/{debit}/{initialSpirit}/{Number(p,"Spirit")}");
    return new{marks,affected,count,debit,radius=ActiveAbilityService.ResolveEffectRadius(owner,move)};
}finally{relation.SetValue(null,old);SkillCastPayment.Committed-=Payment;}
