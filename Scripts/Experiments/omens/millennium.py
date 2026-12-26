"""同一份已准备的社区和遗府，按世纪取样并在千年结束时正式保存。"""
import argparse
from pathlib import Path
from verify import run


def observe(source):
    return source.replace("    // __PREPARED_SETUP__", """
    var history = new System.Collections.Generic.List<object>();
    var manager = AccessTools.Property(typeof(Cultiway.ModClass),"SubWorldManager").GetValue(Cultiway.ModClass.I);
    double nextCensus = 0;
    var skyType=typeof(ActorExtend).Assembly.GetType("Cultiway.Content.OpportunityWorld");
    var state=AccessTools.Property(skyType,"Current").GetValue(null);
    object Stats() => AccessTools.Field(skyType,"Evolution")?.GetValue(state);
    void Census() {
        var rooms=((System.Collections.IEnumerable)AccessTools.Property(manager.GetType(),"Worlds").GetValue(manager)).Cast<object>().ToArray();
        history.Add(new { year=WorldCalendar.Year(world.getCurWorldTime()), rooms=rooms.Length,
            ids=rooms.Select(w=>AccessTools.Property(w.GetType(),"InstanceId").GetValue(w)).ToArray(),
            archive=Newtonsoft.Json.JsonConvert.SerializeObject(Stats()),
            managed=GC.GetTotalMemory(false) });
        File.WriteAllText(Path.Combine(folder,"centuries.json"), Newtonsoft.Json.JsonConvert.SerializeObject(history));
    }
    Census();
""").replace('        if (every > 0 &&', '''
        if (session.Elapsed>=nextCensus+3600){ nextCensus+=3600; Census(); }
        if (every > 0 &&''').replace('/*__PREPARED_FIELDS__*/','history, ending=WorldCalendar.Year(world.getCurWorldTime()),')


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('sample',type=Path)
    parser.add_argument('output',type=Path)
    parser.add_argument('--name',default='default')
    args=parser.parse_args()
    result=run(dict(mode='prepared',seconds=36000,daySeconds=.1,timeout=3600,sample=360,
                    detail=2,save=True,seed=82417,speed='x40'),args.sample,args.output,args.name,setup=observe)
    print(result['ending'],result['run']['steps'],result['run']['realSeconds'])
