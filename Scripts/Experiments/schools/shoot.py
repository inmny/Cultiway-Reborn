"""逐术实录沿用游戏的主动入口。固定机位按原式的实际射程选择，不随境界或词条变化。"""
from pathlib import Path
import json,sys
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent/'cadence'))
import take
import record
from films import read,overview
folder=record.root/'artifacts/schools'
folder.mkdir(parents=True,exist_ok=True)
record.out=folder
schools='sword body strings stones crimson maw'.split()

def script(tag):
    if tag in ("sky_recipe","chorus"):
        src=record.verify.script("sky_recipe")
        if tag=="sky_recipe":
            pos=src.index("// 创法选项")
            return src[:pos]+"try{\n"+src[pos:]+"\n}catch(Exception detail){return new{error=detail.ToString()};}"
        start=src.index("// 明确给出起点")
        return src[:start].replace('PrepareAid(owner,false)','PrepareAid(owner,true)').replace("血剑未能出手","琴剑未能出手")+"""
int releases=((Cultiway.Content.Visuals.PixelFx.PixelWorldCast)live).Facts.Count(q=>q.Phase.StartsWith("V4 Released"));
int reserve=owner.GetComponent<CultivationPracticeState>().rhythm.Reserve;
Check(Enum.GetName(T("WayGift"),report.gift)=="Chorus"&&releases>=2&&reserve<3,"未分拍 "+releases+" "+reserve);
return new{releases,reserve,report};
"""
    if tag=="contest":
        src=take.script("board")
        return src[:src.index("// 用本人弃子")]+(here/"contest.script").read_text()+src[src.rindex("}catch(Exception detail)"):]
    if tag=='pledge':
        src=take.original('b3-tier-sword')
        return src[:src.index('try{\n if(capture)')]+(here/'pledge.script').read_text()+src[src.rindex('}catch(Exception detail)'):]
    if tag=='catalog':
        text=take.script(tag)
        return text.replace('gesture=Read(recipe,','drawn=Read(recipe,"Illustration")!=null,gesture=Read(recipe,').replace('kind=shape.GetType().Name=="BeatShape"?Read(shape,"Extent").ToString():null,','kind=shape.GetType().Name=="BeatShape"?Read(shape,"Extent").ToString():null,')
    if tag.startswith("take-"):
        from reels import reel
        return reel(tag,take.script,folder)
    from extra import trial
    return trial(tag,take.script(tag))
record.script=script
if __name__=='__main__':
    for tag in sys.argv[1:]:record.run(tag)
