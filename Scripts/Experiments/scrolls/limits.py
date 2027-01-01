"""同一门示范接法，固定施术人、目标和时钟，只换双方的距离。"""
import sys
import reprise as p

original=p.script
def script(tag):
    _,scene,k=tag.split('-')
    gap={'short':6.10,'in':7.83,'out':8.05}[k]
    want='true' if k!='out' else 'false'
    if scene=='world':
        src=p.capture('post-tempter-13')
        # 同一机位，双方都停在同一条通路上，不改后招的搜敌、命中或费用。
        src=src.replace('aim=center+Vector2.right*(scale<5?1.06f:2.5f);',f'aim=origin+Vector2.right*{gap}f;')
        src=src.replace('films.Add(row);count++;', '''
   var child=marks.Any(m=>m.action.Contains("接续受理")&&m.action.Contains("v4.heart_lure"));
   var missed=marks.Any(m=>m.action.Contains("射程之外"));
   if(!marks.Any(m=>m.action.Contains("StatusApplied"))||child!=__OK__||missed==__OK__ ||
      (child!=(row.net>paid)) || !b.isAlive())failed.Add("目标未保留魔种或射程判定异常 "+row.net+"/"+row.loss);
   films.Add(row);count++;'''.replace('__OK__',want))
        import stage
        return stage.bank(src)
    src=original('scene-5-tempter-4-quiet-demon_song')
    start='var mantra="v4.demon_song";Learn(owner,mantra);'
    assert start in src
    col=13+round(gap)
    src=src.replace('Join(enemy,16*32+19);',f'Join(enemy,16*32+{col});')
    src=src.replace('value=(Vector3)Call(space,"GetTileCenter",start);',f'value=(Vector3)Call(space,"GetTileCenter",start)+(who==enemy?Vector3.right*({gap}f-{col-13}):Vector3.zero);')
    src=src.replace('Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);','''
var waiting=(IDictionary)Read(battle,"Recovery");
waiting[rider.id]=(double)Read(time,"LocalTime")+.01;
waiting[enemy.id]=(double)Read(time,"LocalTime")+16;
Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);''')
    src=src.replace(start,'''
float gap=Vector2.Distance((Vector3)Read(from,"Foot"),(Vector3)Read(to,"Foot"));
string school="tempter";
var fork=((IList)Read(paths[school],"Branches"))[1];
var mantra=(string)Read(fork,"Key");
var draft=Read(fork,"Draft");
Learn(owner,"v4.demon_seed");
Learn(owner,"v4.heart_lure");
Static(V4+"HeavenScrolls","Pass",owner,draft,mantra);
''').replace('var phase=new List<string>();','''Check((string)Read(shot,"ability")==mantra,"没有用上一念心魔");
Put(local,"Next",(double)Read(time,"LocalTime")+12);
var phase=new List<string>();''')
    return src.replace('var marks=new{other,id,mantra,','var marks=new{gap,other,id,mantra,net=energy-Energy(owner,2),').replace('Check(paid>0&&marks.lost>0',f'Check(Mathf.Abs(gap-{gap}f)<.04f&&continuation.Any(s=>s.StartsWith("v4.heart_lure"))=={want}&&phase.Any(s=>s.StartsWith("StatusApplied"))&&paid>0&&marks.lost>0')
if __name__=='__main__':
    p.record.script=script
    p.run(sys.argv[1:]or [f'range-{m}-{side}' for m in ('world','room')for side in ('in','out')])
