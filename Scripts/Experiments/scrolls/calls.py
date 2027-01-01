"""号令只在实伤且真正收势后成立。预先发出一次已学军令，三名同伴由世界调度。"""
import sys
import duels
p=duels.p
def exercise(tag):
    _,role=tag.split('-')
    src=duels.script(next(duels.jobs([38],9000,7591,4.36,'shore-camp-reverse-steady-clans-line')))
    src=src.replace(" foreach(var p in new[]{left,right}){"," var team=new List<Actor>();\n foreach(var p in new[]{left,right}){",1)
    src=src.replace('    fellow.Base.setKingdom(a.kingdom);','    team.Add(fellow.Base);fellow.Base.setKingdom(a.kingdom);')
    src=src[:src.index(' // 下文只采集。')]+(p.here/'call.inc').read_text().replace('__MODE__',role)+src[src.rindex('}finally{\n Config.paused=true;Time.captureFramerate=rate;'):]
    return src
if __name__=='__main__':
    p.record.script=exercise
    p.run(sys.argv[1:] or ['signal-'+n for n in ('order','legion','far','retreat','evade')])
