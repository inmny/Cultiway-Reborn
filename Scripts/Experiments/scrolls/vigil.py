"""逐帧核对折线。只看画笔已交付的节点，不请求它补画、延寿或生成路径。"""
import json,sys
from pathlib import Path
import appendix,findings,side_by_side
p=appendix.p
compass=['words-tile-152-'+d+'-w0'for d in ('north','south','east','west','slope')]
def main():
    return ['post-tile-152','words-tile-152-w0','words-tile-152-w1','ranks-tile-152',*compass]
def more():
    return ['vigil-tile-'+str(i)for i,(_,k) in enumerate(appendix.banks()['tile'])
            if 'IInkRim'in p.catalog()['originals'][k]['interfaces'] and i!=152]

def script(tag):
    raw=appendix.testbed(tag.replace('vigil-tile-','post-tile-'))
    anchor='double age = World.world.getCurWorldTime() - started;'
    assert anchor in raw
    raw=raw.replace('PixelWorldCast cast = casts.Last(value => value.Definition == castId);','''PixelWorldCast cast = casts.Last(value => value.Definition == castId);
        var spines=new List<object>();
        object stylus=Read(cast,"Visuals");
        object progressLog=Read(cast,"runner");
        bool stillHasShape=false;''')
    raw=raw.replace(anchor,anchor+'''
            if(!cast.Finished){
                var pictures=Read(stylus,"pictures")as IDictionary;
                var curves=Read(stylus,"paths")as IDictionary;
                foreach(var unit in (IEnumerable)Read(progressLog,"Parts")){
                    if((bool)Read(unit,"Ended")||!(bool)Read(unit,"Started"))continue;
                    var current=Read(unit,"Frame");
                    int number=(int)Read(current,"Seed");
                    object line=curves?[number];
                    int count=line==null?0:(int)Read(line,"count");
                    object live=pictures?[number];
                    var needleAt=(Vector3)Read(current,"Position");
                    var knots=line==null?null:(Vector3[])Read(line,"points");
                    var delta=count<2?-1:Vector3.Distance(knots[1],needleAt);
                    var body=live==null?null:Read(live,"Art");
                    bool tracing=true;
                    if (sample.id=="v4.rebuff_tide"){
                        float at=(float)Read(current,"LandedAge");
                        var chars=typeof(PixelWorldCast).Assembly.GetType("Cultiway.Content.Combat.BasicSpells.RebuffTideCast");
                        tracing=at>=0&&at<(float)chars.GetField("RecoverAfter",F).GetValue(null);
                    }
                    if (sample.id=="v4.sweep_ray"){
                        var chars=typeof(PixelWorldCast).Assembly.GetType("Cultiway.Content.Combat.BasicSpells.SweepRayCast");
                        var edge=Read(body,"finalEdge");
                        tracing=(float)Read(body,"time")<(float)Read(body,"Recover")&&
                            (float)Read(edge,"Reach")>(float)chars.GetField("StartAt",F).GetValue(null);
                    }
                    if (sample.id=="v4.ricochet_needle"&&count==2)delta=Vector3.Distance((knots[0]+knots[1])*.5f,needleAt);
                    spines.Add(new{age,frame,number,count,live=body?.GetType().Name,delta,tracing,
                        released=(bool)Read(unit,"Released"),x=needleAt.x,y=needleAt.y,z=needleAt.z});
                }
            }''')
    raw=raw.replace('results.Add(new{sample.school,sample=sample.row', '''stillHasShape=(Read(stylus,"pictures")as IDictionary)?.Count>0;
        results.Add(new{spines,stillHasShape,sample.school,sample=sample.row''')
    return raw
def report(keys,deliver):
    rows=[]
    for name in keys or main()+more():
        clips=json.loads((p.out/name/'proof.json').read_text())
        for v in clips:
            series=v['spines']
            issued=[q for q in series if q['released']]
            live=[q for q in issued if q.get('tracing',True)]
            count=len(live)
            empty=sum(q['count']<2 for q in live)
            lost=sum(not q.get('live')for q in live)
            delta=max((q['delta']for q in live),default=-1)if v['sample'] in (152,157) else ''
            print(name,v['tier'],len(series),count,'断线',empty,'空位',lost,'偏差',delta,'余留',v['stillHasShape'])
            rows.append([name,p.catalog()['originals'][v['basis']]['title'],v['tier'],len(series),len(issued),count,empty,delta,v['stillHasShape']])
            if deliver:
                assert v['ended']and not v['stillHasShape']
                assert count>0 and empty==0
                if v['sample']==152:assert not lost and 0<=delta<.001
                if v['sample']==157:assert not lost and 0<=live[0]['delta']<.001 and any(' Reflected 'in m['action']for m in v['marks'])
    if deliver and not keys:
        findings.export('长身在途','试场 原术 境序 活动取样 离手取样 应展开取样 应展开而少于两节的时点 矛尖或针心与当拍位置最大差格 收势后留有器形',rows)
        side_by_side.bearing()
if __name__=='__main__':
    mode,*keys=sys.argv[1:]
    if mode=='take':
        p.record.script=script;p.run(keys or main()+more())
    elif mode in ('report','render'):report(keys,mode=='render')
