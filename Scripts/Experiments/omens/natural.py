"""用实验室真实时钟连续推进。旁路观察只导出已结束天象，不调用发布或推进接口。"""
import argparse
from pathlib import Path
from verify import run


def trace(text, control=False, students=0):
    if students:
        text = text.replace('using Cultiway.Core;', """using Cultiway.Core;
using Cultiway.Content;
using Cultiway.Content.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Utils.Extension;""").replace('// __PREPARED_SETUP__', """
    int disciples=0;
    foreach(var a in world.units.getSimpleList().Where(a=>a.isAlive()&&a.asset.civ&&a.isAdult()).Take(__LIMIT__).ToArray()){
        var owner=a.GetExtend();
        if(!owner.HasCultisys<Xian>()) owner.NewCultisys(Cultisyses.Xian);
        owner.GetCultisys<Xian>().level=XianLevels.Jindan;
        owner.MarkCultiwayStatsDirty();
        a.setStatsDirty();
        a.updateStats();
        disciples++;
    }
    if(disciples==0) throw new Exception("无适合的初始人物");
    // __PREPARED_SETUP__""".replace('__LIMIT__',str(students)))
    return text.replace('Config.customMapSize = "standard";', 'Config.customMapSize = "small";').replace(
        '// __PREPARED_SETUP__', '''
    var kind = typeof(ActorExtend).Assembly.GetType("Cultiway.Content.OpportunityWorld");
    var current = AccessTools.Property(kind, "Current").GetValue(null);
    object Read(object source, string key) => AccessTools.Field(source.GetType(), key).GetValue(source);
    var log = (System.Collections.IEnumerable)Read(current, "CompletedSkies");
    var stats = Read(current, "Evolution");
    // __CONTROL__
    var rows = new System.Collections.Generic.List<object>();
    var records = new System.Collections.Generic.List<object>();
    int startYear = WorldCalendar.Year(initial);
    var land = world.tiles_list;
    var terrain = new {
        MapBox.width, MapBox.height, water=land.Count(t=>t.Type.liquid),
        rock=land.Count(t=>t.Type.mountains||t.Type.rocks), flora=land.Count(t=>t.building?.asset.flora==true)
    };
    long last = 0;
    int baseline = (int)Read(stats,"Emerged");
    double census = 0;
    void Collect() {
        foreach (var row in log) {
            long id=(long)Read(row,"Id");
            if(id<=last) continue;
            rows.Add(row);
            last=id;
        }
    }
    void Record() {
        records.Add(new {year=WorldCalendar.Year(world.getCurWorldTime()),
            trend=JObject.FromObject(stats), cities=world.cities.list.Count, actors=world.units.getSimpleList().Count(a=>a.isAlive()),
            opportunityBytes=System.Text.Encoding.UTF8.GetByteCount(Newtonsoft.Json.JsonConvert.SerializeObject(current)),
            managed=GC.GetTotalMemory(false)});
    }
    Record();''').replace('// __CONTROL__',
        'AccessTools.Field(stats.GetType(), "Charge").SetValue(stats,-1e9);' if control else '').replace('var scale = Config.time_scale_asset;', '''
    var scale = Config.time_scale_asset;
    float priorScale = scale.multiplier;
    int priorTicks = scale.ticks;
    scale.multiplier = 150;
    scale.ticks = 1;
    int priorInterval = UnityEngine.Rendering.OnDemandRendering.renderFrameInterval;
    UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 120;''').replace(
        '() => scale.render_skip = skip;', '''() => {scale.render_skip = skip; scale.multiplier=priorScale;
            scale.ticks=priorTicks; UnityEngine.Rendering.OnDemandRendering.renderFrameInterval=priorInterval;};''').replace(
        'if (every > 0 &&', '''
        if (session.Elapsed>=census+36) {
            Collect();
            census=session.Elapsed;
            if(Time.frameCount%10==0) File.WriteAllText(Path.Combine(folder,"progress"),census.ToString());
        }
        if (session.Elapsed>=records.Count*1800) Record();
        if (every > 0 &&''').replace('// __PREPARED_PROBE__', '''
    Collect();
    Record();
    var closing=WorldCalendar.Year(world.getCurWorldTime());
    var active=Read(current,"Skies");
    int Bytes(object o)=>System.Text.Encoding.UTF8.GetByteCount(Newtonsoft.Json.JsonConvert.SerializeObject(o));
    int skyBytes=Bytes(new{active,cells=Read(current,"RecentCells"),names=Read(current,"RecentSkies")});
    int eventBytes=Bytes(current);
    int produced=(int)Read(stats,"Emerged")-baseline;''').replace(
        '/*__PREPARED_FIELDS__*/','startYear, closing, terrain, records, produced, rows, skyBytes, eventBytes,')


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('output', type=Path)
    source = cli.add_mutually_exclusive_group(required=True)
    source.add_argument('--template')
    source.add_argument('--sample', type=Path)
    cli.add_argument('--students',type=int,default=0,help='可选的专项初始条件。让已有成年居民从金丹起步')
    cli.add_argument('--control',action='store_true',help='只用于同档对照。起始蓄势设为极低值，阻止新天象')
    cli.add_argument('--seed', type=int, default=82417)
    cli.add_argument('--years', type=int, default=300)
    cli.add_argument('--name', default='default')
    args = cli.parse_args()
    plan = dict(mode='prepared', seconds=args.years*36, daySeconds=.1, timeout=2400, sample=360,
                detail=2, save=True, largeStep=True, seed=args.seed, speed='x40')
    if args.template:
        plan['template'] = args.template
    result = run(plan, args.sample, args.output, args.name, setup=lambda text: trace(text,args.control,args.students))
    (args.output / 'sky-mode.txt').write_text('suppressed' if args.control else f'students={args.students}' if args.students else 'natural',encoding='utf8')
    print(result['closing'], len(result['rows']), result['run']['realSeconds'])
