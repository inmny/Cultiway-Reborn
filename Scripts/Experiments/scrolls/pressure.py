"""同版本完整退场、同一实机输入的多线程核对和人口背景压力。工作量按实际出手数和在场帧列明。"""
import sys
from pathlib import Path
import reprise as p
here=Path(__file__).resolve().parent
base=p.script
def script(tag):
    if tag.startswith('neutral-'):
        # 另存一份尚未授课的演武地图，两个版本各从自己的登记簿生成默认教材。
        # 只在实验地图暂停时使用。所有在途保存、传承和入册检验另走未经处理的正常世界。
        count=tag.split('-')[1]
        draft=script('pressure-bench-metal-'+count+'-0-0')
        head=draft[:draft.index('const int total=')]
        return head+"""
var bare=System.IO.Path.Combine(outRoot,"scroll-ground-__TOTAL__");
Check(!System.IO.Directory.Exists(bare),"相同地图已存在");
foreach(long actor in hands){
 var who=map.units.get(actor).GetExtend();
 Check(!Learned(who).Any(entry=>entry.StartsWith("v4.created.")),"入场前已有推演成品");
}
var runnerType=typeof(ActorExtend).Assembly.GetType("Cultiway.Core.Performance.CooperativeSimulationRunner");
await Game.WaitUntil(()=>(bool)runnerType.GetProperty("IsAtCycleBoundary").GetValue(runnerType.GetProperty("Instance").GetValue(null)),3600);
var web=Cultiway.Content.MagicWebManager.Instance;
int lessons=web.DefaultCount;
Call(web,"ClearWorldState");
Static(V4+"SpellV4Creations","Clear");
Check(web.DefaultCount==0&&((Array)Static(V4+"SpellV4Creations","CaptureDefinitions")).Length==0,"尚有世界成品");
Cultiway.Content.Testing.SimulationLab.SaveSample(bare,new Newtonsoft.Json.Linq.JObject());
System.IO.File.Copy(System.IO.Path.Combine(boardPath,"roster.json"),System.IO.Path.Combine(bare,"roster.json"));
await Load(bare);await Frames(8);
Check(hands.Concat(marks).All(id=>map.units.get(id)?.isAlive()==true),"入场资料不全");
return new{bare,lessons,registered=Cultiway.Content.MagicWebManager.Instance.DefaultCount,hands=hands.Length,targets=marks.Length};
}catch(Exception error){return new{error=error.ToString()};}
""".replace("__TOTAL__",count)
    if tag.startswith('pressure-') or tag.startswith('board-'):
        root=base('post-sabre-1')
        head=root[:root.index('try{\n if(capture){lens=')]
        if tag.startswith('board-'):
            return head+(here/'board.inc').read_text().replace('__TOTAL__',tag.split('-')[1])+'\n}catch(Exception error){return new{dir,error=error.ToString()};}'
        _,edition,way,count,slots,inhabitants,*extra=tag.split('-')
        head=head[:head.index('Randy.resetSeed(41731);')]+"""
var boardPath=System.IO.Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"scroll-board-__SIZE__");
var inputs=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(boardPath,"roster.json")));
var hands=inputs["hands"].ToObject<long[]>();var marks=inputs["marks"].ToObject<long[]>();
await Load(boardPath);await Frames(7);
var ground=World.world.GetTile((int)inputs["x"],(int)inputs["y"]);
Randy.resetSeed(44147);
""".replace('__SIZE__',count)+head[head.index('Call(manager,"FocusMainWorld");'):]
        body=(here/'pressure.inc').read_text()
        for key,val in [('__MIX__',str(way=='choir').lower()),('__TOTAL__',count),('__LANES__',slots),('__PEOPLE__',inhabitants),('__DEBUG__',str('film'in extra).lower())]:
            body=body.replace(key,val)
        if 'common'in extra:head=head.replace('scroll-board-','scroll-ground-')
        return head+body
    return base(tag)
def work(edition):
    for group,count in [('solo',1),('metal',24),('choir',24),('choir',64)]:
        yield f'pressure-{edition}-{group}-{count}-0-0'
    if edition!='before':
        for slots in [1,4,8]:yield f'pressure-{edition}-choir-24-{slots}-0'
        yield f'pressure-{edition}-choir-24-0-100000000'
if __name__=='__main__':
    p.record.script=script
    import itertools
    p.run(itertools.chain.from_iterable(work(v) if '-'not in v else [v]for v in sys.argv[1:]))
