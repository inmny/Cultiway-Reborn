// 六名真实持有人依次入洞天，每一招使用新的局部身体。场内编号刻意相同，交叉试投。
await Load(Directory.GetDirectories(Path.GetDirectoryName(initial),"pantheon-*").OrderByDescending(Directory.GetLastWriteTimeUtc).First());
var owners=((IDictionary)Read(Ledger(),"People")).Keys.Cast<long>().Select(id=>map.units.get(id)).ToArray();
var manager=Read(Cultiway.ModClass.I,"SubWorldManager");
var doors=((IEnumerable)Read(Read(WorldboxGame.I.SpiritVeins,"Wonders"),"Sites")).Cast<object>().ToArray();
var room=((IEnumerable)Read(manager,"Worlds")).Cast<object>().Single(x=>(long)Read(x,"EntranceId")== (long)Read(doors[0],"Entrance"));
var type=mod.GetType("Cultiway.Core.SubWorlds.Runtime.SubWorldCombat",true);
object Scene()=>Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new[]{room},null);
object Fighter(object scene,bool side)=>Call(scene,"Add",new Vector3(side?5:6,5,0),side,"human",500);
var ctor=typeof(ActiveAbilityTarget).GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic).Single(k=>k.GetParameters().Length==2);
var root=new GameObject("当地试场");
var acted=new List<string>();var refused=new List<string>();int crossed=0;
try{
    foreach(var a in owners){
        var p=Profile(a);
        Place(a,map.tiles_list[Number(doors[0],"Tile")]);
        Check((bool)Call(manager,"TryEnter",Read(room,"InstanceId"),a),"过门失败 "+a.id);
        foreach(var art in Arts(a)){
            var scene=Scene();var foreign=Scene();
            try{
                var source=Fighter(scene,true);Set(source,"Person",a);
                var target=Fighter(scene,false);var outsider=Fighter(foreign,false);
                bool Cast(object foe,Transform where){
                    var order=Activator.CreateInstance(Part("Combat.BattleOrder"),BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,new object[]{scene,source,foe,where},null);
                    var aim=(ActiveAbilityTarget)ctor.Invoke(new object[]{order,null});
                    return ActiveAbilityService.TryUse(a.GetExtend(),art,aim,ActiveAbilityUseOrigin.Autonomous);
                }
                Set(p,"Next",0d);((IDictionary)Read(p,"Ready")).Clear();Set(p,"Spirit",100d);
                Set(p,"Updated",(double)Use(world,"TimeOf",a));
                Check(!Cast(outsider,null)&&Number(p,"Spirit")==100&&Number(outsider,"Health")==500,"跨场串号 "+art.EntryId);
                crossed++;
                var can=(bool)Read(Use(domain+"PotionArts","Find",art.EntryId),"Spatial");
                bool done=Cast(target,acted.Count%2==0?root.transform:null);
                Check(done==can&&(can?Number(p,"Spirit")<100:Number(p,"Spirit")==100),"场地资格 "+art.EntryId+" "+done);
                (done?acted:refused).Add(art.EntryId);
            }finally{Call(scene,"Close");Call(foreign,"Close");}
        }
        Check((bool)Call(manager,"TryLeave",a.id),"出界失败 "+a.id);
    }
    Validate();Check(acted.Count==30&&crossed==60,"场地能力数");
    return new{crossed,acted,refused};
}finally{UnityEngine.Object.Destroy(root);}
