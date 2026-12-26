"""二千年加速重放。保留实验室原始输入、计时和正式存档。"""
import argparse
from millennium import observe
from verify import run
from pathlib import Path


def trace(text):
    return observe(text).replace('var scale = Config.time_scale_asset;', '''
    var scale = Config.time_scale_asset;
    float priorScale = scale.multiplier;
    int priorTicks = scale.ticks;
    scale.multiplier = 150;
    scale.ticks = 1;
    int priorInterval = UnityEngine.Rendering.OnDemandRendering.renderFrameInterval;
    UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 120;
    UnityEngine.Screen.SetResolution(320,200,false);

    var ageField = AccessTools.Field(Stats().GetType(),"Age");
    int priorAge=-1;
    var epochs = new System.Collections.Generic.List<object>();
    ''').replace('() => scale.render_skip = skip;', '() => {scale.render_skip = skip; scale.multiplier=priorScale; scale.ticks=priorTicks; UnityEngine.Rendering.OnDemandRendering.renderFrameInterval=priorInterval;};').replace(
        'if (session.Elapsed>=nextCensus', '''
        if (Time.frameCount%128==0) File.WriteAllText(Path.Combine(folder,"progress"),session.Elapsed.ToString());
        int label=Convert.ToInt32(ageField.GetValue(Stats()));
        if (label!=priorAge) {
            epochs.Add(new {date=WorldCalendar.Year(world.getCurWorldTime()),label});
            priorAge=label;
        }
        if (session.Elapsed>=nextCensus''').replace('history, ending=', 'epochs, history, ending=')


if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('sample',type=Path)
    cli.add_argument('output',type=Path)
    cli.add_argument('--name',default='default')
    args=cli.parse_args()
    result=run(dict(mode='prepared',seconds=72000,daySeconds=.1,timeout=4800,sample=360,
                    detail=2,save=True,largeStep=True,seed=82417,speed='x40'),args.sample,args.output,args.name,setup=trace)
    print(result['ending'], result['run']['steps'], result['run']['realSeconds'])
