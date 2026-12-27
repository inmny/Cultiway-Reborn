using Cultiway.Content.YaoBeasts;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Content.Behaviours;
using Cultiway.Core.Libraries;
using Cultiway.Utils;
using System;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cultiway;
using Cultiway.Content;
using Cultiway.Content.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Artifacts.Baibao;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
if (!Application.persistentDataPath.Contains("cultiway-dev")) throw new Exception("仅限独立环境");
Game.Resume();
await Game.WaitUntil(()=>World.world?.units!=null && !SmoothLoader.isLoading() && WorldboxGame.I.SpiritVeins.IsReady,3600);
Config.paused=true;
const BindingFlags F=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
object Read(object x,string k)=>x.GetType().GetField(k,F)?.GetValue(x)??x.GetType().GetProperty(k,F)?.GetValue(x);
void Put(object x,string k,object v)=>x.GetType().GetField(k,F).SetValue(x,v);
object Call(object x,string k,params object[] v)=>(x?.GetType().GetMethods(F).SingleOrDefault(m=>m.Name==k&&m.GetParameters().Length==v.Length)??throw new Exception(k+" "+x?.GetType())).Invoke(x,v);
Type T(string name)=>typeof(ActorExtend).Assembly.GetType("Cultiway.Content."+name,true);
void Check(bool ok,string s){if(!ok)throw new Exception(s);}
async Task Frames(int n=1){for(int i=0;i<n;i++)await Game.NextFrame();}
object events=T("OpportunityWorld").GetProperty("Current",F).GetValue(null);
var sites=(IDictionary)Read(events,"Sites");
var manager=Read(Cultiway.ModClass.I,"SubWorldManager");
var fortune=FortuneWorld.Current;
ActorExtend Human(WorldTile at,int level,string name)
{
    var a=World.world.units.createNewUnit("human",at,pAdultAge:true,pSpawnWithItems:false);
    World.world.units.checkContainer();
    a.setName(name);
    var e=a.GetExtend();
    if(!e.HasCultisys<Xian>())e.NewCultisys(Cultisyses.Xian);
    e.GetCultisys<Xian>().level=level;
    e.MarkCultiwayStatsDirty();
    a.setStatsDirty();a.updateStats();a.setHealth(a.getMaxHealth());
    e.GetCultisys<Xian>().wakan=500;
    return e;
}
Entity Sword(ActorExtend owner)
{
    var design=ArtifactComposer.ComposeDesign(new ArtifactDesignRequest{Shape=ItemShapes.Sword,Atoms=new[]{ArtifactAtoms.SwordEdge,ArtifactAtoms.Iron},Level=ItemLevel.FromValue(20),Name="青冥"});
    var sword=ArtifactBlueprintCodec.Materialize(ArtifactBlueprintCodec.FromComposeResult(design),owner.Base.getName());
    owner.AddSpecialItem(sword);
    return sword;
}
void Learn(ActorExtend e,string id)=>T("Combat.SkillV4.LearnedSpellV4Abilities").GetMethod("TryLearn",F).Invoke(null,new object[]{e,id});
