"""在活动洞天引出两拍追刃，主图留着同方位的敌人，另一个洞天停钟。出手、付款与结算走真实遭遇。"""
import sys
from pathlib import Path
import reprise as p
seed=p.script
def script(tag):
    mode=tag.partition('-')[2]
    src=seed('scene-3-mind-4-quiet-thread_pull')
    src=src[:src.index('var phase=new List<string>();')]
    src=src.replace('Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);','''
var waits=(IDictionary)Read(battle,"Recovery");
waits[rider.id]=(double)Read(time,"LocalTime")+.03;waits[enemy.id]=(double)Read(time,"LocalTime")+16;
Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);''')
    src=src.replace('var mantra="v4.thread_pull";Learn(owner,mantra);','''
string basis="v4.thunder_writ",follow="v4.spirit_blade";
Learn(owner,basis);Learn(owner,follow);
var mantra=ComposeArt(new{Rules=3,Basis=basis,Stages=new[]{new{Spell=follow,On=1,Delay=1460,Limit=1,Repeat=2,Interval=1230}}});
Learn(owner,mantra);''')
    stable='var groundFile=System.IO.Path.Combine(outRoot,"scroll-room-start");\n'
    if mode=='origin':
        return src[:src.index('rider.addAggro(enemy);')]+stable+"""
var info=new{other,id,a=rider.id,b=enemy.id,c=parked.id};
var checkpoint=await Save();System.IO.Directory.Move(checkpoint,groundFile);
System.IO.File.WriteAllText(System.IO.Path.Combine(groundFile,"start.json"),Newtonsoft.Json.JsonConvert.SerializeObject(info));
return info;
}catch(Exception detail){return new{error=detail.ToString()};}
"""
    src=src[:src.index('// 洞天内出手')]+stable+"""
var ids=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(groundFile,"start.json")));
await Load(groundFile);await Frames(6);
var worlds=manager;
long id=(long)ids["id"],other=(long)ids["other"];
var space=Call(worlds,"Get",id);var time=Read(space,"Clock");
var hold=Read(Call(worlds,"Get",other),"Clock");var frozen=Read(hold,"LocalTime");
var rider=map.units.get((long)ids["a"]);var enemy=map.units.get((long)ids["b"]);var parked=map.units.get((long)ids["c"]);
var owner=rider.GetExtend();var standby=parked.getHealth();
Randy.resetSeed(21884);
"""+src[src.index('rider.addAggro(enemy);'):]
    return src+(Path(__file__).parent/'sideclock.inc').read_text().replace('__MODE__',mode)
if __name__=='__main__':
    p.record.script=script
    p.run(sys.argv[1:]or ['sideclock-origin','sideclock-direct','sideclock-late','sideclock-twice'])
