"""受术人刚离手就被他人救下再中招。近景、画外、已更换的状态都从实际技能流程读取。"""
import sys
import appendix as a
p=a.p

def script(tag):
    _,slot,style=tag.split('-')
    swap='swap'in style
    root=a.testbed(f'post-tile-{slot}'+('-far'if 'far'in style else ''))
    root=root.replace('        bool crossingIce = false,',"""
        bool exchanged=false,confirmed=false;
        double confirmedAt=0,deadline=0,expiredAt=0;
        var history=new List<object>();
        bool intactAtTouch=false,observed=false;
        long beforeSlow=brushStep?target.getStatusesDict()["slowness"].id:0;
        Friflo.Engine.ECS.Entity beforeBind=default;
        var knot=Cultiway.Content.StatusEffects.Bound;
        if(looseBough){
            object[] captureBinding={target,knot,null};
            Check((bool)typeof(CombatStatusEffects).GetMethod("TryGetActiveStatus",BindingFlags.NonPublic|BindingFlags.Static)
                .Invoke(null,captureBinding),"未种束缚");
            beforeBind=(Friflo.Engine.ECS.Entity)captureBinding[2];
        }
        Friflo.Engine.ECS.Entity late=default;
        bool crossingIce = false,""")
    if swap:
        root=root.replace('            double age = World.world.getCurWorldTime() - started;',"""
            double age = World.world.getCurWorldTime() - started;
            if(!exchanged&&cast.Facts.Any(x=>x.Phase.Contains("Released"))){
                Check(!cast.Facts.Any(x=>x.Phase.Contains("StatusCleared")),"已经解去");
                if(brushStep)target.finishStatusEffect("slowness");
                else Check(CombatStatusEffects.RemoveStatus(target,knot)>0,"第一道束缚未解");
                exchanged=true;
            }else if(exchanged&&!confirmed){
                if(brushStep){
                    if(!target.getStatusesDict().ContainsKey("slowness"))target.addStatusEffect("slowness",20f,false);
                    confirmed=HasNativeSlow(target)&&target.getStatusesDict()["slowness"].id!=beforeSlow;
                }else{
                    late=CombatStatusEffects.ApplyConfirmedStatus(target,knot,18f,caster,caster.GetExtend().GetPowerLevel());
                    confirmed=!late.IsNull&&late!=beforeBind;
                }
            }
""")
    root=root.replace('        var marks=cast.Facts.Select',"""
        bool current=brushStep?HasNativeSlow(target):IsBound(target);
        bool removed=cast.Facts.Any(x=>x.Phase.Contains("StatusCleared")&&x.Target==target.id);
        File.WriteAllText(Path.Combine(dir,"held.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{
          current,removed,exchanged,confirmed,history,confirmedAt,deadline,expiredAt,observed,intactAtTouch,ended=cast.Finished,events=cast.Facts.Select(x=>x.Phase)}));
        // 同一目标的第二道束缚会受连续控制衰减，余效可能短于收势。核对身份、每拍余时及实际到期点。
        bool accounted=exchanged
            ? observed&&intactAtTouch&&!removed&&(brushStep?current:
              current?expiredAt==0:expiredAt>=deadline-.001 && expiredAt<=deadline+.081)
            : !current&&removed;
        Check(exchanged==__REPLACE__&&confirmed==exchanged&&accounted&&cast.Finished,
           "被换掉的状态或结束不符 "+current+" / "+removed+" / "+exchanged+" / "+confirmed+" / "+string.Join(",",cast.Facts.Select(x=>x.Phase)));
        var marks=cast.Facts.Select""".replace('__REPLACE__',str(swap).lower()))
    root=root.replace('            if (foldSail && cast.Facts.Count',"""
            if(confirmed){
                bool matched=brushStep?(HasNativeSlow(target)&&target.getStatusesDict()["slowness"].id!=beforeSlow):
                    CombatStatusEffects.TryGetStatus(target,knot,null,out var stillHeld)&&stillHeld==late;
                double left=looseBough?CombatStatusEffects.GetStatusRemaining(target,knot):-1;
                if(confirmedAt==0){confirmedAt=age;deadline=age+left;Check(matched,"新状态未登记");}
                if(looseBough){
                    if(matched)Check(expiredAt==0&&Math.Abs(deadline-age-left)<.006,"新束缚被缩短或延长");
                    else if(expiredAt==0)expiredAt=age;
                }
                if(!observed&&cast.Facts.Any(e=>e.Phase.Contains("Actor")||e.Phase.Contains("Interrupted")||e.Phase.Contains("Expired"))){
                    observed=true;intactAtTouch=matched;
                }
                if(history.Count<46)history.Add(new{age,matched,observed,intactAtTouch,time=left});
            }
            if (foldSail && cast.Facts.Count""")
    return root
if __name__=='__main__':
    p.record.script=script
    p.run(sys.argv[1:] or [f'mark-{j}-{m}'for j in [137,140]for m in ('present','far','swap','swapfar')])
