"""同一版游戏，在一个进程封卷，下次开机才拆封。留一份不停机的对照。"""
import json,sys,shutil
from pathlib import Path
import reprise as p,sideclock,transmission
here=Path(__file__).resolve().parent
shelves=p.out/'winter-books'
lessons=[*transmission.cases,'retuned']
def session(src):
    return src.replace('var map=World.world;', '''var map=World.world;
string run=System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(outRoot));
int process=System.Diagnostics.Process.GetCurrentProcess().Id;''',1)
def side(tag,save):
    stem='scroll-winter'
    base=session(sideclock.script('sideclock-direct')).replace('scroll-room-start',stem)
    if save:
        partial=base[:base.index('async Task Resume()')]
        return partial+'''
var books=new List<object>();
async Task PauseAt(double stamp){
    await Wait(stamp);Remember();
    var inAir=Call(running,"CaptureFlight");
    Check(inAir!=null,"洞天在途未保留");
    var pending=((IList)Read(inAir,"Delayed")).Count;
    Check(pending==3-times.Count&&pending>0,"候发与实发不符");
    string folder=await Save();
    var receipt=new{run,process,casterNo,victimNo,reserveNo,castNo,id,other,mantra,began,hp,energy,paid,frozen,standby,
        saved=Clock(),before=times.ToArray(),prior=hits.ToArray(),loss=hp-enemy.getHealth(),kept=Energy(owner,0),pending};
    System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"receipt.json"),Newtonsoft.Json.JsonConvert.SerializeObject(receipt));
    books.Add(new{folder,pending,receipt});
}
await PauseAt(.99);
await PauseAt(2.64);
await Wait(5.14);Remember();
var result=new{books,run,process,castNo,mantra,times,hits,totalFollow,paid,net=energy-Energy(owner,0),initial=hp,lost=hp-enemy.getHealth(),
    parked=standby-parked.getHealth(),ended=running.Finished,frozen=Equals(frozen,Read(hold,"LocalTime"))};
Check(result.ended&&result.frozen&&result.parked==0&&times.Count==3&&totalFollow==2,"对照不符");
return result;
}catch(Exception ex){return new{error=ex.ToString()};}
'''
    return base[:base.index('var groundFile=')]+str((here/'winter.inc').read_text()).replace('__BOOK__',tag)
def evening(key,save,repeat=False):
    src=session(transmission.script('teach-'+('sabre'if key=='retuned'else key)))
    if key=='retuned':
        a=src.index('string pathName="Xian";')
        b=src.index('var heir=Adept(',a)
        src=src[:a]+(here/'copybook.inc').read_text()+src[b:]
        src=src.replace('float paid=start-BalanceOf();','''float paid=start-BalanceOf();
var trace=(string)Static(V4+"HeavenScrolls","FigureFor",selected[0],user);
var drawing=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>()
  .Single(x=>x.Definition==selected[0]&&Read(x,"Caster")==user);
Check(trace==selected[1] && Read(drawing,"crest")!=null,"还卷后改谱失去所本的合相");''')
    if repeat:return src
    if save:
        return src[:src.index('var save=await Save();')]+'''
var folder=await Save();
var proof=new{run,process,equip,selected,pathName,handed,lecture,entry,numbers,count,channels,field.x,field.y};
System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"receipt.json"),Newtonsoft.Json.JsonConvert.SerializeObject(proof));
return new{folder,run,process,equip,selected,pathName,entry,handed,lecture,numbers,count,channels};
}catch(Exception ex){return new{error=ex.ToString()};}
'''
    start=src[:src.index('// 先按本门的真实依托和等级传授')]
    helpers=src[src.index('object School(string method'):src.index('bool PassPage(')]+src[src.index('object Inventory(ActorExtend'):src.index('map.items.checkLists();\nvar equip=')]
    return start+'''
var folder=System.IO.Path.Combine(outRoot,"scroll-winter-__TAG__");
var novel=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(folder,"receipt.json")));
Check(run!=(string)novel["run"]&&process!=(int)novel["process"],"没有重启");
await Load(folder);
field=map.GetTile((int)novel["x"],(int)novel["y"]);
center=new Vector2(field.x+.5f,field.y+.5f);
var numbers=novel["numbers"].ToObject<long[]>();
long entry=(long)novel["entry"];
string pathName=(string)novel["pathName"];
string[] selected=novel["selected"].ToObject<string[]>();
int handed=(int)novel["handed"],count=(int)novel["count"];
bool lecture=(bool)novel["lecture"];
var channels=novel["channels"];
var equip=novel["equip"];
'''.replace('__TAG__',key)+helpers+src[src.index('var survivors=numbers.Select'):].replace('reader=survivors[2]','var reader=survivors[2]').replace('new{dir,equip,resumed','new{dir,run,process,equip,resumed')
def script(tag):
    _,key,how=tag.split('-')
    if key=='field':return sideclock.script('sideclock-origin').replace('scroll-room-start','scroll-winter')
    if key in ('both','one','two'):return side(key,how=='seal')
    return evening(key,how=='seal',how=='once')
def cases(action,choices):
    if action=='seal':
        if not choices or 'both' in choices:
            yield 'winter-field-seal'
            yield 'winter-both-seal'
    elif action=='read':
        for point in ('two','one'):
            if not choices or point in choices:yield 'winter-'+point+'-read'
    for k in lessons:
        if not choices or k in choices:yield 'winter-'+k+'-'+action
def receipt(key,action):
    from findings import answer
    return answer(f'winter-{key}-{action}')
def collect(keys):
    if not keys or 'both'in keys:
        for row in receipt('both','seal')['books']:
            keep('two' if row['pending']==2 else 'one',row)
    for k in lessons:
        if not keys or k in keys:keep(k,receipt(k,'seal'))
def keep(name,data):
    directory=shelves/('scroll-winter-'+name)
    src=Path(data['folder'])
    assert (src/'receipt.json').is_file() and src.parent.name=='output' and not directory.exists(),src
    shutil.copytree(src,directory)
    print('保留本轮',name,sum(p.stat().st_size for p in directory.rglob('*')if p.is_file()))

def evidence():
    import findings as f
    base=receipt('both','seal')
    rows=[]
    def beats(r):return ' / '.join(str(round(t,4))for t in r['times'])
    def row(r):return [beats(r),' / '.join(map(str,r['hits'])),r['net'],r['lost'],r['parked'],r['frozen'],r['ended'],r['process'],r['run'],r['mantra']]
    rows.append(['不停机',0,0,*row(base)])
    for k in ('two','one'):
        after=receipt(k,'read')
        for field in ('castNo','mantra','lost','net','parked','frozen','ended','hits'):
            assert base[field]==after[field],(field,base[field],after[field])
        assert len(after['times'])==len(base['times']) and all(abs(a-b)<.00001 for a,b in zip(after['times'],base['times']))
        original=next(e for e in base['books']if e['pending']==after['delayed'])['receipt']
        assert after['process']!=base['process'] and after['run']!=base['run']
        rows.append(['重新启动',round(original['saved']-original['began'],5),after['delayed'],*row(after)])
    f.export('重启后的洞天追招','方式 保存时刻秒 读回待发 离手秒 每击损血 净耗 敌人总损血 主图同位损血 旁界停钟 已收势 进程 场次 成品',rows)
    rows=[]
    for k in lessons:
        first=receipt(k,'seal');after=receipt(k,'read')
        assert after['process']!=first['process'] and after['run']!=first['run']
        assert after['selected']==first['selected'] and after['count']==first['count'] and after['entry']==first['entry']
        # 所有场都要面授、成书、读回后真正出手。只有仙道场另安排同宗听讲。
        path=first['pathName']
        assert after['pathName']==path and all(v==path for v in first['channels'])
        assert first['handed']==after['handed']==after['count']==len(after['selected'])
        assert first['lecture']==after['lecture']==(path=='Xian')
        assert after['paid']>0 and after['loss']>0 and after['resumed']['ready']and after['resumed']['owned']
        assert after['resumed']['person']==first['numbers'][2]
        assert after['resumed']['kind']==after['equip']['kind']
        rows.append(['改作传授' if k=='retuned'else f.schools[k],first['entry'],first['numbers'][0],first['numbers'][1],first['numbers'][2],first['count'],
               '同宗听讲通过'if after['lecture']else '未安排听讲',f.weapon_name(after['resumed']['kind']),after['paid'],after['net'],after['loss'],first['process'],after['process'],' / '.join(after['selected'])])
    f.export('重启后的师徒与藏书','门路 藏书 传授人 编书人 后来读者 书中招数 另场讲道 读者武备 初耗 净耗 实伤 存盘进程 读盘进程 所学编号',rows)

if __name__=='__main__':
    what,*keys=sys.argv[1:]
    if what=='once':
        p.record.script=script
        p.run('winter-'+k+'-once'for k in keys)
    if what in ('seal','read'):
        p.record.script=script
        p.run(cases(what,keys))
        if what=='seal':collect(keys)
    if what=='collect':collect(keys)
    if what=='report':evidence()
