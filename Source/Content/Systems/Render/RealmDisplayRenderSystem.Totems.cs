using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.YaoBeasts;
using PixelFx;
using static Cultiway.Content.Visuals.PixelFx.InkPatterns;
using T=Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Systems.Render;

internal sealed partial class RealmDisplayRenderSystem
{
    private readonly partial struct Look
    {
        /// <summary>伤处一时不能显形时仍留妖气和境界。妖丹、开裂和丹色照旧从本人取得。</summary>
        private static readonly Look[] Unmarked =
        [
            new(Pigment.Spirit,Foxfire),new(Pigment.Spirit,Streamers,Drift),
            new(Pigment.Spirit,Plumes,Drift),new(Pigment.Spirit,SunWheel,Drift),new(Pigment.Spirit,Aureole,Drift)
        ];

        /// <summary>每种真身只配两枚侧征和一个主形。保持同样的五境节奏，与人物志共用。</summary>
        private static Lineage Totem(string title,Pigment dye,PixelImage token,InkPattern full)
        {
            var detail=SectInk.Spurs(token);
            return new Lineage(title,dye,detail,Drift,full,Fit(detail,.72f),
                wheel:Fit(detail,1.19f,.39f),infant:Stack(SunWheel,Fit(detail,1.26f,.47f)),halo:false);
        }

        private static readonly Dictionary<YaoAspect,Lineage> Totems=new()
        {
            [YaoAspect.Claws]=Totem("利爪",Pigment.Steel,T.HookNail,SectInk.FeralHands),
            [YaoAspect.Fangs]=Totem("獠牙",Pigment.Bronze,T.ToothRoot,SectInk.FeralTeeth),
            [YaoAspect.Wings]=Totem("羽翼",Pigment.Glass,T.Pinion,SectInk.FeralWings),
            [YaoAspect.Scales]=Totem("鳞甲",Pigment.Jade,T.Plate,SectInk.FeralShield),
            [YaoAspect.Tail]=Totem("尾部",Pigment.Spirit,T.TailFin,SectInk.FeralTail),
            [YaoAspect.Horns]=Totem("犄角",Pigment.Bronze,T.Antler,SectInk.FeralHorns),
            [YaoAspect.Flood]=Totem("蛟龙",Pigment.Jade,T.Antler,SectInk.FeralDragon),
            [YaoAspect.Fox]=Totem("月狐",Pigment.Arc,T.MoonFur,SectInk.FeralFox),
            [YaoAspect.Crow]=Totem("金乌",Pigment.Flame,T.SunPinion,SectInk.FeralCrow)
        };
    }
}
