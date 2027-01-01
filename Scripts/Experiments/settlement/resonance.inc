// 同一个人、同一阶的蛇毒。只预置消化进度、冷却间隔、目标和远景开关。
var a=Person(0);AscendTo(a,1,8);
var p=Profile(a);long id=a.id;
var h=Arts(a).Single(x=>x.EntryId=="Beast8");
var relation=AccessTools.Field(typeof(Cultiway.Core.Skills.Effects.SkillTargetRelationResolver),"FieldRelation");
var old=relation.GetValue(null);
var foes=new HashSet<long>();
var batch=AccessTools.Field(Part("Visuals.PixelFx.PixelWorldCast"),"Main").GetValue(null);
var active=(IList)Read(batch,"Active");
var hits=new List<object>();
int payments=0;
void Paid(long who,IReadOnlyList<SkillCastPaymentEntry> entries){if(who==id)payments++;}
SkillCastPayment.Committed+=Paid;
try{
    relation.SetValue(null,new Func<long,long,int>((x,y)=>foes.Contains(y)?-1:1));
    Actor victim=null;
    foreach(int stage in new[]{0,100,100}){
        victim=map.units.createNewUnit("wolf",spot,pAdultAge:true,pSpawnWithItems:false);
        map.units.checkContainer();Place(victim,spot);foes.Add(victim.id);
        Set(p,"Digestion",stage);Set(p,"Spirit",100d);Set(p,"Updated",map.getCurWorldTime());
        Set(p,"Next",0d);((IDictionary)Read(p,"Ready")).Clear();
        bool distant=payments==2;
        var quality=Read(map,"quality_changer");var prior=(bool)Read(quality,"_low_resolution");
        int before=active.Count;
        try{
            Set(quality,"_low_resolution",distant);
            var target=new ActiveAbilityTarget(victim,victim.current_position);
            Check(ActiveAbilityService.TryUse(a.GetExtend(),h,target,ActiveAbilityUseOrigin.Autonomous),"蛇毒未成立 "+payments);
            Check(victim.hasStatus("poisoned")&&victim.hasStatus("slowness")==(stage==100),"接续错误 "+payments);
            Check(!distant||active.Count==before,"远景留下了无人观看的画稿");
            hits.Add(new{stage,distant,spent=100-Number(p,"Spirit"),slow=victim.hasStatus("slowness")});
        }finally{Set(quality,"_low_resolution",prior);}
    }
    long who=victim.id;
    var balance=Number(p,"Spirit");
    await Reload("resonance");
    a=map.units.get(id);p=Profile(a);
    var restored=Arts(a).Single(x=>x.EntryId=="Beast8");
    var state=Call(Activator.CreateInstance(Part(domain+"PotionAbilities"),true),"ResolveControlState",a.GetExtend(),restored);
    Check(Number(p,"Spirit")==balance&&payments==3&&!(bool)Read(state,"CanUse"),"重放、重复付款或冷却消失");
    Check(map.units.get(who).hasStatus("poisoned")&&map.units.get(who).hasStatus("slowness"),"中毒或迟滞丢失");
    Check(!active.Cast<object>().Any(x=>((string)Read(x,"Definition"))?.StartsWith("v4.potion.")==true),"存读后旧画层仍在");
    return new{id,who,hits,payments,balance};
}finally{relation.SetValue(null,old);SkillCastPayment.Committed-=Paid;}
