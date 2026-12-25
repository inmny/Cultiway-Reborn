"""同一社区的两份独立起点。只观察机缘与支持，不派工、不修改气运。"""
import argparse
from pathlib import Path
from natural import run, trace


def observe(text):
    return trace(text).replace('var records =', '''
    var mandates=(System.Collections.IDictionary)Read(current,"Chosen");
    var holders=new System.Collections.Generic.HashSet<long>();
    int peakChosen=0, seenActive=0;
    void ObserveMandates(){
        peakChosen=Math.Max(peakChosen, mandates.Count);
        foreach(long id in mandates.Keys){
            holders.Add(id);
            if(world.units.get(id)?.isAlive()==true) seenActive++;
        }
    }
    ObserveMandates();
    var records =''').replace('Collect();','Collect(); ObserveMandates();').replace(
        'startYear, closing, terrain,', 'peakChosen,seenActive,chosenIds=holders.Count,startYear, closing, terrain,')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('inputs', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--name', default='default')
    parser.add_argument('--years', type=int, default=150)
    args = parser.parse_args()
    for sample in ('plain', 'rich'):
        plan = dict(mode='prepared', seconds=args.years * 36, daySeconds=.1, timeout=2400,
                    sample=360, detail=2, save=True, largeStep=True, seed=82417, speed='x40')
        result = run(plan, args.inputs / sample, args.output / sample, args.name, setup=observe)
        print(sample, result['closing'], result['chosenIds'], result['run']['realSeconds'], flush=True)
