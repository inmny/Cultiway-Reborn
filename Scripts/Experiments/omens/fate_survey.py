"""同一社区各份独立起点。只观察机缘与支持，不派工、不修改气运。"""
import argparse
from pathlib import Path
from natural import run, trace


def observe(text, speed=150):
    return trace(text).replace('scale.multiplier = 150;', f'scale.multiplier = {speed};').replace(
        'using Cultiway.Core;', '''using Cultiway.Core;
using Cultiway.Utils.Extension;
using Cultiway.Content.Extensions;
using Cultiway.Content.Components;''').replace('var records =', '''
    var mandates=(System.Collections.IDictionary)Read(current,"Chosen");
    var holders=new System.Collections.Generic.HashSet<long>();
    var lives = new System.Collections.Generic.Dictionary<long,int[]>();
    int peakChosen=0, seenActive=0;
    void ObserveMandates(){
        peakChosen=Math.Max(peakChosen, mandates.Count);
        foreach(long id in mandates.Keys){
            holders.Add(id);
            var a=world.units.get(id);
            if(a?.isAlive()!=true) continue;
            seenActive++;
            if(!a.TryGetExtend(out var person)||person.E.IsNull||person.Base!=a)continue;
            var level=person.HasCultisys<Xian>()?(int)person.GetCultisys<Xian>().level:-1;
            if(!lives.TryGetValue(id,out var life))lives[id]=life=new[]{level,level,0,0};
            life[1]=Math.Max(life[1],level);
            life[2]=Math.Max(life[2],(int)Read(mandates[id],"Service"));
            life[3]++;

        }
    }
    ObserveMandates();
    var records =''').replace('Collect();','Collect(); ObserveMandates();').replace(
        'startYear, closing, terrain,', 'lives,peakChosen,seenActive,chosenIds=holders.Count,startYear, closing, terrain,')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('inputs', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--name', default='default')
    parser.add_argument('--years', type=int, default=150)
    parser.add_argument('--speed', type=int, choices=(40, 150), default=150)
    parser.add_argument('--samples', nargs='+', default=['plain','rich'])
    args = parser.parse_args()
    for sample in args.samples:
        plan = dict(mode='prepared', seconds=args.years * 36, daySeconds=.1, timeout=2400,
                    sample=360, detail=2, save=True, largeStep=True, seed=82417, speed='x40')
        result = run(plan, args.inputs / sample, args.output / sample, args.name, setup=lambda t: observe(t,args.speed))
        print(sample, result['closing'], result['chosenIds'], result['run']['realSeconds'], flush=True)
