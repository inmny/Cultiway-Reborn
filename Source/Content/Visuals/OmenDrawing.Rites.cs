using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static Cultiway.Content.Visuals.CultivationInk;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

/// <summary>修法选择外轮，境界选择内相。每一瓣、每根肋骨、每片翅眼分别绕挂点运动。</summary>
internal static partial class OmenDrawing
{
    private static readonly PixelImage Bract = Ink(
        "...4...", "..343..", "..343..", ".32443.", ".32433.", "4234323", "3244323", "3234322",
        "2333322", ".23322.", "..232..", "...2...");
    private static readonly PixelImage Lantern = Ink(
        "...4...", "..343..", ".22222.", "2443442", "3424243", "3424243", "2443442", ".22222.", "..343..", "...3...");
    private static readonly PixelImage PaperSeal = Ink(
        "244442", "344443", "341143", "344143", "311113", "341443", "341143", "314113", "341443", "334433", "22..22");
    private static readonly PixelImage Skull = Ink(
        ".4.......4.", ".34.333.43.", "2.3444443.2", "32443434423", "34333333343", ".421141124.",
        ".321141123.", ".443212344.", "..2433342..", "...32323...", "...23232...");
    private static readonly PixelImage WingEye = Ink(
        ".......344443", ".....34432342", "...3343322232", "..34432244232", ".34332142432.",
        ".43322244332.", "34344322232..", "3332344332...", "242222332....", "1223332......", "12...........");
    private static readonly PixelImage Iris = Ink(
        ".....33333.....","...343222343...","..43224442234..","342224212422243","..43224142234..",
        "...343222343...",".....33333.....");
    private static readonly PixelImage Coin = Ink(
        "...333...", ".3444443.", ".4322234.", "342...243", "342...243", "342...243", ".4322234.", ".3344433.", "...333...");
    private static readonly PixelImage Robe = Ink(
        ".....4...4.....", ".....34443.....", "......343......", ".....34443.....", ".....23232.....",
        "......232......", "...344333443...", "..34233433243..", ".3432234322343.", "343.2344432.343",
        "32..2343432..23", "2..233434332..2", "..23433233432..", ".2333222223332.", "122211...112221");
    private static readonly PixelImage Night = Ink(
        "....44444....","..444444444..",".44444444444.",".44444444444.","4444444444444","4444444444444",
        "4444444444444","4444444444444","4444444444444",".44444444444.",".44444444444.","..444444444..","....44444....");

    /// <summary>本体的起伏由当地时钟给出，主修之外只叠加剑锋、器环和地貌倒影。</summary>
    private static void Unfold(MapSpriteEffects floor, MapSpriteEffects sky, Origin src, Ascent plan, Vector2 foot, float t, bool map)
    {
        var rite = plan.Array;
        var ink = rite.Tint;
        int rank = src.Level;
        float angle = t * PI * 2, surge = Sin(t * PI);
        float grow = SmoothStep(0, 1, t * 4), leave = SmoothStep(0, 1, (1 - t) * 4);
        float scale = (map ? 2f : 1) * (1.42f + rank * .48f) * (.4f + .6f * grow) * (.55f + .45f * leave);
        float alpha = SmoothStep(0, 1, t * 8) * leave;
        Vector2 hub = foot + Vector2.up * (scale * (.86f + .12f * Sin(angle * 1.6f)) + (map ? 3 : 1.7f) * grow);
        var light = Color.Lerp(ink, new Color(1,.96f,.76f), .6f);
        var dark = Color.Lerp(new Color(.065f,.04f,.13f), ink, .13f);
        Color hue = Fade(ink, alpha), rim = Fade(light, alpha);
        float open = SmoothStep(0, 1, (t - .15f) * 3.7f) * leave;
        int rays = map ? 3 : plan.Rays;
        bool edge = src.Primary == Aspect.Blade || src.Secondary == Aspect.Blade;
        float twist = (edge ? -angle : angle) + .07f * (src.Seed & 7);
        if (!map)
        {
            Arc(floor, foot, scale, .39f, twist, 5.52f, 22, .44f, Fade(ink, .8f * alpha));
            if (src.Item.HasValue)
                for (int i = 0; i < 3; i++)
                    sky.Stamp(Facet, hub + Orbit(-twist * 1.4f + i * 2.094f, scale * .61f, .78f),
                        .37f, Fade(Gold, alpha), twist * 53);
            if (edge) sky.Stamp(Edge, hub + Vector2.right * (.61f * scale * Cos(twist)), scale * .42f, rim, -29);
            if (src.Wet > .1f || src.Rock > .1f)
                for (int i = 0; i < 6; i++)
                    floor.Stamp(Stream, foot + new Vector2(Sin(i + angle) * .24f, -.38f - i * .19f),
                        (.36f + Repeat(i * .6f + t, .54f)) * scale, Fade(ink, alpha * .42f), src.Wet > src.Rock ? 0 : 33);
        }

        void Plate(PixelImage image, Vector2 p, float w, float h, float turn, Color tint) =>
            sky.Add(image, p, new Vector2(w, h) * scale, tint, Quaternion.Euler(0, 0, turn));
        void Fan(PixelImage image, Vector2 root, float a, float len, float width, Color tint)
        {
            var p = root + new Vector2(Sin(a), Cos(a)) * (.46f * len * scale);
            Plate(image, p, width * 1.09f, len * 1.04f, -a * Rad2Deg, Fade(dark, tint.a));
            Plate(image, p, width, len, -a * Rad2Deg, tint);
        }

        // 外轮先合后分。沿相反两边分层，留出内相升起的缺口。
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 S(float x, float y) => hub + new Vector2(side * x, y) * scale;
            switch (rite.Form)
            {
                case Mantle.Petals:
                    for (int i = 0; i < 2 + rank; i++)
                    {
                        float f = (i + .4f) / (rank + 1.5f);
                        float spread = SmoothStep(.1f, 1.44f, open + .15f - f * .16f + .09f * Sin(angle * 3 + i + side));
                        Fan(Bract, S(.04f, -.46f), side * (.1f + spread * f), 1.1f - .12f * f, .47f,
                            Fade(Color.Lerp(light, ink, f), alpha));
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        float k = Repeat(t * 2.4f + i * .25f, 1);
                        sky.Stamp(Pill, S(.98f * Sin(k * PI), k * 1.6f - .88f), .28f, Fade(ink, Sin(k * PI) * alpha));
                    }
                    break;
                case Mantle.Curtains:
                    float gate = .15f + .53f * open;
                    Plate(Stream, S(gate,.08f),1.6f,.11f,90,hue);
                    Plate(Stream, S(.42f,.81f),1.13f,.18f,side * 13,rim);
                    Plate(Pennant, S(gate+.17f,.52f),side*.65f,.89f,side*Sin(angle*3)*12,hue);
                    for (int i = 0; i <= rank; i++)
                    {
                        float w = angle * 1.7f + i * 1.29f;
                        float x = .35f + i * .22f + .09f * Sin(w);
                        float y = -.53f + .25f * Cos(w);
                        Plate(Soul,S(x,y),.28f,.39f,side * (26 * open + 8 * Sin(w)),rim);
                        Plate(Stream,S(x+.07f,y-.29f),.48f,.09f,side * (75+19 * Cos(w)),hue);
                    }
                    Plate(Lantern,S(gate,.05f),.26f,.38f,Sin(twist * 3)*12,rim);
                    break;
                case Mantle.Ribs:
                    for (int i = 0; i < 2 + rank; i++)
                    {
                        float k = i / (float)(rank + 2);
                        float a = .35f + .65f * SmoothStep(0,1,(t - k * .2f)*5) * leave;
                        Vector2 joint = S(.14f, .38f - k * 1.12f);
                        Vector2 elbow = S(a * (.82f - .28f * k), .54f - k * 1.26f);
                        Strand(sky,joint,elbow,.34f,rim);
                        Strand(sky,elbow,S((.58f-.18f*k)*a,.27f-k*1.22f),.32f,hue);
                    }
                    Plate(PaperSeal,S(.79f*open, -.14f),.22f,.66f,side*(14+Sin(angle*3)*12),hue);
                    if (side > 0) Plate(Skull,S(0,.58f),.78f,.74f,0,rim);
                    break;
                case Mantle.Wings:
                    float beat = .5f+.5f*Sin(angle*(3+rank*.5f)+side*.24f);
                    float span = .29f + open * (.45f + beat*.55f);
                    for (int j = 0; j < 2; j++)
                    {
                        float height = j==0?.39f:-.25f;
                        Plate(WingEye,S(.52f*span,height),side*span,j==0?1:-.65f,
                            side*(beat*16-21), j==0?hue:rim);
                    }
                    for (int i = 0; i <= rank; i++)
                        sky.Stamp(Feather,S(.92f + .31f*Sin(twist*3+i*2),Cos(twist*2+i*2)*.71f),.37f,rim,i*60+angle*85);
                    break;
                case Mantle.Sabres:
                    for (int i = 0; i < 1+rank; i++)
                    {
                        float f = (i+.55f)/(1+rank);
                        float a = side * (.25f + f * 1.33f - .88f * (1-open) + .16f*Sin(twist*2+f*3));
                        Fan(Edge,S(.08f,-.2f),a,.96f+.29f*Cos(angle*2+f),.31f,i%2==0?rim:hue);
                    }
                    Plate(Pennant,S(.73f,.51f),side*.46f,.84f,side*(25+9*Sin(angle*4)),hue);
                    break;
                case Mantle.Eclipse:
                    if (side < 0) break;
                    Plate(Night,hub,1.4f,1.4f,0,Fade(new Color(.075f,.038f,.15f),alpha));
                    for (int i = 0; i < rays; i++)
                    {
                        float a = twist+i*PI*2/rays;
                        float dist = Repeat(i*.36f-t*3,1);
                        Vector2 p = hub + Orbit(a+dist,scale*(.65f+dist*.64f),.9f);
                        sky.Stamp(Stream,p,scale*.44f,Fade(ink,alpha*(1-dist)),(a+dist)*Rad2Deg+42);
                        Arc(sky,hub,scale*.71f,1,a,PI*1.83f/rays,6,.37f,i%3==0?rim:hue);
                    }
                    break;
                case Mantle.Mirrors:
                    for (int i = 0; i < 1+rank/2; i++)
                    {
                        float delay = angle*2 - i*.75f - side*.36f;
                        var p=S((.43f+i*.29f)*open,.34f*Sin(delay)-.13f);
                        Plate(Facet,p,.49f,1.54f,side*16,hue);
                        Plate(Night,p,.33f,.77f,side*16,Fade(dark,.91f*alpha));
                        Plate(Soul,p,.34f,.49f,side*Sin(delay)*23,rim);
                    }
                    if(side>0) Plate(Iris,S(0,.77f),1.26f,.48f*(.13f+.87f*open),0,rim);
                    break;
                case Mantle.Dipper:
                    if(side<0) break;
                    for(int i=0;i<rays+1;i++)
                    {
                        float a = -twist*.73f + i*PI*2/(rays+1);
                        Vector2 p = hub+Orbit(a,scale*.91f,.8f);
                        Plate(Coin,p,.37f*(.21f+.79f*Abs(Cos(4*angle+i))),.37f,twist*30,rim);
                        Strand(sky,p,hub+Orbit(a+PI*2/(rays+1),scale*.91f,.8f),.22f,hue);
                    }
                    Fan(Edge,hub,twist,1.25f,.25f,rim);
                    break;
            }
        }
        // 筑基托台，金丹归窍，元婴破壳，化神展袍。收势时整份内相回落。
        float rise = rank < 3 ? 0 : open * (rank == 3 ? .23f : .34f);
        var core = hub + Vector2.up * (rise - .12f) * scale;
        var face = rank == 4 ? Robe : Crests[(int)plan.Crest];
        float width = scale * (rank == 4 ? .95f : rank == 1 ? .74f : .55f);
        if (rank >= 3) sky.Stamp(CrackedPill,hub - Vector2.up*.38f*scale,width*.65f,hue);
        sky.Stamp(face,core-Vector2.up*.07f,width*1.19f,Fade(dark,alpha));
        sky.Stamp(face,core,width,rim);
        sky.Stamp(Star,core + Vector2.up * width * .5f,scale*.24f,Fade(Color.white,surge*alpha));
    }

    /// <summary>节点的明灭由真实存续、输送方向和持有量决定，无流量时不画传递。</summary>
    private static void DrawArray(MapSpriteEffects floor, MapSpriteEffects above, Domain d,
        OmenSpace land, Vector2 offset, float time, float strength)
    {
        var state = d.Array;
        var rite = d.Plan.Array;
        Color hue = rite.Tint;
        var hub = land.Center(d.Parts[0].Cell) + offset;
        for (int i = 1; i < d.Parts.Count; i++)
        {
            var part = d.Parts[i];
            if (part.Gone || part.Building > 0 && !land.Standing(part.Cell,part.Building,part.Asset)) continue;
            Vector2 pos = land.Center(part.Cell) + offset;
            if (!rite.Blocks) Strand(floor,hub,pos,.31f,Fade(hue,.55f*strength));
            else if (part.Building == 0) above.Stamp(Edge,pos,.55f,Fade(hue,strength),18f);
            if (i != state.Link || !state.Flowing) continue;
            float k = Clamp01((float)(land.Time - state.Next + .62) / .62f);
            if (rite.Has(Work.Draw)) k = 1-k;
            above.Stamp(Star,Vector2.Lerp(hub,pos,k)+Vector2.up*(.45f+Sin(k*PI)*.42f),
                .62f,Fade(Gold,strength));
        }
        if (state.Held > 0 || state.Stock.HasValue)
            above.Stamp(state.Stock.HasValue ? Edge : Pill, hub+Vector2.up*1.23f,
                .47f+.56f*Clamp01(state.Held/d.Plan.Uses),Fade(Gold,strength));
        if (state.Spirit > 0 && land.Track(state.Spirit,rite.Shade().id,out var spot))
            Arc(floor,spot+offset,.64f,.4f,time*3,4.6f,10,.36f,Fade(hue,strength));
    }
}
