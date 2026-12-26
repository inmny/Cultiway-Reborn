using PixelFx;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static UnityEngine.Mathf;
using static Cultiway.Content.Visuals.CultivationInk;

namespace Cultiway.Content.Visuals;

internal static partial class OmenDrawing
{
    /// <summary>同一组世界坐标同时驱动光场、地物和空中画稿。镜头只裁去不可见细节。</summary>
    internal static void Weather(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light,
        OpportunityWorld world, bool map)
    {
        double now = World.world.getCurWorldTime();
        float time = (float)(now % 4096);
        double month = OpportunityWorld.SkyTime;
        foreach (var sky in world.Skies)
        {
            var rule = sky.Rule;
            float phase = Mathf.Clamp01((float)((month - sky.Start) / rule.Months));
            float fade = Mathf.SmoothStep(0, 1, Mathf.Min(phase, 1 - phase) * 9);
            Vector2 centre = sky.Center(phase);
            float radius = sky.Radius;
            if (!SpatialVisualEffects.IsRelevant(centre, radius * 1.38f + 40, true)) continue;
            var plan = sky.Plan;
            var fracture = new Fracture(sky, now, phase);
            if (plan.SplitAt(-1) >= 0) fade = Min(1, fracture.Age * 4) * SmoothStep(0, 1, (1 - phase) * 10);
            if (plan.Sun || plan.Moon)
            {
                Daylight(light, sky, centre, fade);
                WaterLight(ground, sky, phase, time, fade);
                if (plan.Sun && !plan.Occult) Sunbreak(ground, sky, phase, time, fade * (plan.Twin ? .52f : 1));
            }
            for (int index = 0; index < plan.Count; index++)
            {
                var step = plan[index];
                switch (step.Action)
                {
                    case Act.Sphere: Globe(air, sky, index, phase, time, fade); break;
                    case Act.Occlude: Transit(air, Surface(sky, step.From, phase, fade), phase); break;
                    case Act.Align: Converge(ground, air, light, sky, phase, time, fade); break;
                    case Act.Mist:
                    case Act.Ribbon: Current(ground, air, light, sky, phase, time, fade, step.Action == Act.Ribbon, plan.SplitAt(index) >= 0 ? fracture.Width : 0); break;
                    case Act.Cloud:
                        Banks(air, light, sky, index, phase, time, fade);
                        if (plan.SplitAt(index) >= 0)
                            Plate(air, StormBanks[0], Surface(sky, index, phase, fade), true, fracture);
                        if (step.From >= 0)
                        {
                            var face = Surface(sky, step.From, phase, fade);
                            for (int j = 0; j < 7; j++)
                            {
                                float drift = Repeat(time * .023f + j * .414f, 1);
                                var at = face.Centre + new Vector2((drift - .5f) * 3.2f, Sin(j * 2.4f) * .88f) * face.Radius;
                                air.Add(StormBanks[j % 3], at, new Vector2(1.58f, .34f) * face.Radius, Fade(new Color(.43f, .32f, .44f), Sin(drift * PI) * .74f * face.Alpha), Quaternion.Euler(0, 0, 7));
                            }
                        }
                        light.Add(centre, sky.Cross, radius, radius * sky.Depth, new Color(.66f, .71f, .85f), fade * Min(1, step.Scale));
                        break;
                    case Act.Pour: Rain(ground, air, sky, phase, time, fade, step, fracture); break;
                    case Act.Split:
                        Rupture(ground, air, light, sky, Surface(sky, step.From, phase, fade), fracture, time, fade, step.From >= 0);
                        break;
                    case Act.Arc:
                    case Act.Scatter:
                        Release(ground, air, light, sky, phase, time, now, month, fade, step);
                        break;
                }
            }
            Shore(ground, air, sky, phase, time, fade, map);
        }
        Drops(air, world);
        Echoes(ground, air, light, world);
    }

    /// <summary>从上游节点取得出口，星芒、断边和带电云胞分别提供稳定的局部点。</summary>
    private static Vector2? Emitter(Sky sky, Cue step, float phase, float t, int seed, Vector2 aim)
    {
        if (step.From < 0) return null;
        var parent = sky.Plan[step.From];
        if (parent.Action == Act.Align) return StarSlot(sky, (seed & int.MaxValue) % 5, phase);
        if (parent.Action == Act.Split)
        {
            var face = Surface(sky, step.From, phase, 1);
            if (face.Alpha < .01f) return null;
            float u = Clamp(Vector2.Dot(aim - face.Centre, face.Axis) / face.Radius, -.93f, .93f);
            return Seam(face, u);
        }
        if (parent.Action != Act.Cloud) return null;
        int cells = Cells(sky);
        Vector2 best = default;
        float gap = float.MaxValue;
        for (int i = 0; i < cells; i++)
        {
            var pos = CloudTop(CloudFoot(sky, phase, t, i, cells), i);
            float d = (pos - aim).sqrMagnitude;
            if (d < gap) { gap = d; best = pos; }
        }
        return best;
    }

    /// <summary>释放前兆以本次作用的计划落点为准，不能提前算命中。</summary>
    private static void Release(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light, Sky sky,
        float phase, float time, double now, double month, float fade, Cue step)
    {
        bool meteor = step.Action == Act.Scatter;
        float radius = sky.Radius;
        var centre = sky.Center(phase);
        if (meteor)
        {
            // 高空掠过的碎星只留冷辉和曳光，不向地面补造落点。
            light.Add(centre, sky.Cross, radius, radius * sky.Depth, new Color(.87f, .88f, 1.12f), fade);
            for (int i = 0; i < 22; i++)
            {
                float f = Mathf.Repeat(time * .63f + PixelMotion.Noise(sky.Seed, i), 1);
                float tail = Mathf.Sin(f * Mathf.PI) * fade;
                var at = sky.At(phase, .8f * Mathf.Cos(i * 2.4f), .78f * Mathf.Sin(i * 9.3f)) + new Vector2(13, -9) * (f - .5f);
                air.Add(Stream, at, new Vector2(4.6f, .15f), Fade(Gold, .64f * tail), Quaternion.Euler(0, 0, -35));
                air.Stamp(Shade, at + new Vector2(1.6f, -1.12f), .86f, Fade(Gold, .73f * tail));
            }
        }
        // 季节由日历推进，短时俯冲和放电不随玩家的长日历变成慢动作。
        float lead = meteor ? 1.2f : .5f;
        int count = sky.Count;
        for (int j = sky.Hits; j < count; j++)
        {
            double left = sky.SecondsUntil(j, month);
            if (left > lead) break;
            if (!sky.Sends(j, step.Action)) continue;
            float u = Mathf.Clamp01(1 - (float)(left / lead));
            Vector2 target = sky.Landing(j);
            int seed = sky.Seed + j + 1;
            Vector2? from = Emitter(sky, step, phase, time, seed, target);
            if (meteor)
            {
                Meteor(ground, air, light, target, seed, u, from);
                continue;
            }
            var top = from ?? SourceAbove(target, seed);
            if (u > .32f)
            {
                var end = Vector2.Lerp(top, target, .54f * Pow(u, 3));
                var path = end - top;
                if (path.sqrMagnitude > .12f) Fissure(air, (top + end) * .5f, path.magnitude * .5f, seed % 89 + u, Silver, .67f * u, true, path.normalized);
            }
            air.Stamp(Shade, top, 9, Fade(new Color(.61f, .75f, 1), .66f * u * u));
        }
    }

    /// <summary>日月改变受光，屋灯随影区出现。两路光以相反的入射方向扫过同一片地形。</summary>
    private static void Daylight(WorldIllumination light, Sky sky, Vector2 centre, float fade)
    {
        var rule = sky.Rule;
        float r = sky.Radius;
        if (sky.Plan.Occult)
        {
            light.Add(centre, sky.Direction, r, r, new Color(.51f, .61f, .81f), fade);
            light.Add(centre, sky.Direction, r * .49f, r * .49f, new Color(.76f, .72f, .72f), fade, .35f);
            return;
        }
        if (sky.Plan.Red)
        {
            light.Add(centre, sky.Direction, r, r, new Color(1.01f, .72f, .76f), fade, .32f);
            light.Add(centre, sky.Cross, r * .61f, r * .48f, new Color(.94f, .79f, .82f), fade);
            return;
        }
        bool dual = sky.Plan.Twin;
        if (sky.Plan.Sun)
            light.Add(centre - sky.Direction * (dual ? r * .42f : 0), sky.Cross, r, r * .78f, new Color(1.39f, 1.16f, .77f), fade, .21f);
        if (sky.Plan.Moon)
            light.Add(centre + sky.Direction * (dual ? r * .42f : 0), sky.Cross, r, r * sky.Depth, new Color(.64f, .84f, 1.39f), fade, .27f);
    }

    /// <summary>高处逆风折返成帘，低处沿风向分成有卷首的薄雾。两者都给下方地形留出空隙。</summary>
    private static void Current(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light,
        Sky sky, float phase, float time, float fade, bool curtain, float gap)
    {
        Vector2 centre = sky.Center(phase), along = sky.Direction, across = sky.Cross;
        float r = sky.Radius;
        if (!curtain)
        {
            light.Add(centre, across, r, r * sky.Depth, new Color(1.14f, .91f, 1.44f), fade);
            // 长风沿同一个方向穿林，远近两股速度不同。越过树木的只有薄薄一层亮丝。
            for (int k = 0; k < 19; k++)
            {
                float seed = PixelMotion.Noise(sky.Seed, k);
                float x = (k - 9 + .61f * (seed - .5f)) / 10f;
                float size = (1.4f + 2.6f * seed) * Sqrt(1 - x * x);
                Vector2 at = centre + across * (x * r);
                float reach = r * sky.Depth * .93f * Sqrt(1 - x * x);
                if (!SpatialVisualEffects.IsRelevant(at, reach + size * 3, true)) continue;
                var hue = Color.Lerp(new Color(.64f, .28f, .94f), new Color(1, .68f, .89f), seed);
                Vector2 last = at;
                for (int i = 0; i <= 68; i++)
                {
                    float u = i / 68f;
                    float spin = u * 17 + seed * 45 - time * .56f;
                    float twist = Sin(spin) + .32f * Sin(spin * 2.35f + seed * 4);
                    float moving = .5f + .5f * Sin(spin * 1.5f - time * .9f);
                    Vector2 p = at + along * ((2 * u - 1) * reach) + across * (size * twist * .62f);
                    float alpha = Sin(u * PI) * fade * (.26f + .63f * moving);
                    if (i > 0)
                    {
                        ground.Add(Shade, p, new Vector2(size * 3.8f, size * 1.53f), Fade(hue, alpha * .19f), Quaternion.Euler(0, 0, sky.Angle * Rad2Deg));
                        Filament(ground, last, p, .57f * size, Fade(hue, .6f * alpha));
                        Filament(ground, last, p, .095f * size, Fade(new Color(1, .81f, 1), alpha * .8f));
                        if (moving > .55f)
                        {
                            var shift = across * (size * .24f);
                            Filament(air, last + shift, p + shift, .14f, Fade(Gold, alpha * (moving - .55f)));
                        }
                    }
                    last = p;
                }
            }
            return;
        }

        // 帘底是一条连续折线。亮峰沿折线游走，帘丝保持在同一条法线方向，不能拼出一排贴片。
        light.Add(centre, across, r, r * .77f, new Color(.53f, .66f, 1.03f), fade);
        int steps = Clamp(CeilToInt(r * 3), 128, 512);
        for (int strand = 0; strand < 2; strand++)
        {
            Vector2 previous = centre;
            float f = strand == 0 ? 1 : .58f;
            for (int k = 0; k <= steps; k++)
            {
                float x = k * 2f / steps - 1;
                float wave = Sin(x * 11 + time * .49f + strand * .93f);
                float fold = Sin(x * 26 - time * .78f);
                float arch = .133f * wave + .036f * fold + .19f * strand - .087f;
                Vector2 foot = centre + across * (x * r) + along * (arch * r * sky.Depth + gap * (strand == 0 ? -4 : 4));
                float pulse = .5f + .5f * Cos(x * 18 - time * 1.4f);
                float alpha = fade * (1 - x * x) * f;
                float h = Min(22, r * .183f) * (.49f + .31f * pulse + .24f * PixelMotion.Noise(sky.Seed, k));
                var hue = Color.Lerp(new Color(.10f, 1, .58f), new Color(.65f, .39f, 1), .43f + .41f * wave);
                if (k % 12 == 0) light.Add(foot, along, r * .131f, r * .085f, Color.white + hue, .57f * alpha);
                if (k > 0)
                {
                    Filament(air, previous, foot, .51f, Fade(hue, alpha * .86f));
                    Filament(air, previous, foot, .165f, Fade(Color.white, alpha * (.54f + .45f * pulse)));
                }
                float w = 2 * r / steps;
                air.Add(Curtain, foot + new Vector2(.31f, .95f) * h * .5f, new Vector2(w * 2.65f, h), Fade(hue, alpha * .87f), Quaternion.Euler(0, 0, -18));
                if (k % 3 == 0)
                    Filament(air, foot, foot + new Vector2(.31f, .95f) * (h * .71f), .16f, Fade(Silver, alpha * .74f * pulse));
                previous = foot;
            }
        }
    }

    /// <summary>云中放电只在云瓣之间游走，不连到地面。末端的真实落雷单独读接触回执。</summary>
    private static void SheetLightning(MapSpriteEffects air, Vector2 centre, float radius, int seed, float time, float opacity)
    {
        float cycle = time * .54f + PixelMotion.Noise(seed, 3);
        float f = Repeat(cycle, 1);
        if (f > .22f) return;
        float brightness = opacity * Sin(f * PI / .22f);
        var tint = new Color(.63f, .78f, 1);
        int stroke = seed + FloorToInt(cycle);
        var axis = Orbit(PixelMotion.Noise(stroke, 1) * 6.28f, 1, 1);
        air.Stamp(Shade, centre, radius * 1.4f, Fade(tint, brightness * .48f));
        Vector2 p = centre - axis * radius * .55f;
        for (int i = 1; i <= 13; i++)
        {
            float u = i / 13f;
            float a = brightness * Clamp01(2.4f - Abs(u - f * 6) * 4);
            var q = centre + axis * ((u - .5f) * radius) + Vector2.Perpendicular(axis) * ((PixelMotion.Noise(stroke, i) - .5f) * radius * .23f);
            Filament(air, p, q, .51f, Fade(tint, a * .62f));
            Filament(air, p, q, .139f, Fade(Color.white, a));
            if (i % 4 == 0) Filament(air, p, p - Vector2.Perpendicular(axis) * radius * .25f, .109f, Fade(tint, a));
            p = q;
        }
    }

    /// <summary>露珠在下缘聚成暖色，向上收尖。</summary>
    private static readonly PixelImage Drop = Ink("...3...", "...4...", "..343..", "..444..", ".34443.", ".44444.", ".34443.", "..333..");

    /// <summary>雨脚跟随同一份局部云胞坐标，近景的雨滴读原版资产，远景表现为一段雨带。</summary>
    private static void Rain(MapSpriteEffects ground, MapSpriteEffects air, Sky sky, float phase, float t, float fade, Cue step, Fracture cut)
    {
        var kind = step.Material;
        var asset = WorldboxGame.Drops.WeatherDrop(kind);
        var fall = Precipitation.Of(kind);
        var frames = asset.cached_sprites;
        if (frames == null || frames.Length == 0) frames = asset.cached_sprites = SpriteTextureLoader.getSpriteList(asset.path_texture);
        bool honey = kind == Matter.Nectar;
        Color tint = honey ? Gold : kind == Matter.Ice ? Color.white : Silver;
        var parent = sky.Plan[step.From];
        var surface = Surface(sky, step.From, phase, fade);
        int cells = Cells(sky);
        for (int i = 0; i < cells; i++)
        {
            Vector2 foot = CloudFoot(sky, phase, t, i, cells);
            float fill = CloudFill(t, i);
            float power = fade * (.32f + .68f * fill);
            if (parent.Action == Act.Split || parent.Action == Act.Sphere)
            {
                float x = (i + .5f) * 2 / cells - 1;
                var source = parent.Action == Act.Split ? Seam(surface, x) : surface.Centre + new Vector2(x, -Sqrt(1 - x * x)) * surface.Radius;
                float fed = parent.Action == Act.Split ? cut.At(x) * cut.Width : 1;
                float u = Repeat(t * .58f + i * .371f, 1);
                float neck = SmoothStep(0, 1, u * 1.43f);
                float drift = Pow(Max(0, u - .63f) / .37f, 2);
                Vector2 bead = source - Vector2.up * (neck * 1.46f + drift * 9);
                float glow = surface.Alpha * fed;
                if (glow > .01f)
                {
                    Filament(air, source, source - Vector2.up * (1.43f * neck * (1 - drift)), .23f, Fade(tint, glow));
                    air.Stamp(Shade, bead, 2.8f, Fade(tint, .67f * glow * neck));
                    air.Stamp(Drop, bead, 1.3f * neck, Fade(tint, glow * (1 - drift)));
                    if (parent.Action == Act.Split) power *= Clamp01(fed);
                }
            }
            bool ice = kind == Matter.Ice;
            // 远景保留整片雨脚和发射源，近景只补小滴的细部，世界高度不变。
            float span = Clamp(sky.Radius * .161f, 6, 16);
            if (!SpatialVisualEffects.IsRelevant(foot, span + 13, true)) continue;
            float slope = honey ? .16f : .27f + .1f * Sin(t * .64f + i);
            if (!honey)
                air.Add(Shade, foot + new Vector2(slope*4,4), new Vector2(span,13),
                    Fade(tint,power*(ice?.12f:.17f)), Quaternion.identity);
            // 大尺度轮廓来自成束的雨列，随云胞行进。下端逐渐收细，避免画成一块雾板。
            int streams = honey ? 2 : ice ? 3 : 5;
            for(int band=0;band<streams;band++)
            {
                int grain = sky.Seed+i*83+band;
                float beat = Repeat(t * asset.falling_speed * .39f + PixelMotion.Noise(grain,7),1);
                var baseAt=foot + new Vector2((band+.5f-streams*.5f)*span/streams,Sin(grain%313)*2);
                float high=8+3*PixelMotion.Noise(grain,3);
                var p=baseAt+fall.Above(beat,high,slope*high,grain%113);
                var q=baseAt+fall.Above(Max(0,beat-.22f),high,slope*high,grain%113);
                float shine=power*Sin(PI*beat);
                if (honey)
                {
                    air.Stamp(Shade,p,3.1f,Fade(Gold,shine*.63f));
                    air.Stamp(Star,p,.96f,Fade(Color.white,shine));
                }
                else if (ice)
                    air.Stamp(CrystalDrop,p,1.16f,Fade(tint,shine),beat*215+grain%89);
                else Filament(air,q,p,.32f,Fade(tint,shine*.48f));
            }
            int count = RoundToInt(fall.Density * step.Scale);
            for(int k=0;k<count;k++)
            {
                int seed=sky.Seed+i*911+k;
                float angle=PixelMotion.Noise(seed,1)*2*PI;
                float radius=Sqrt(PixelMotion.Noise(seed,2))*span*.68f;
                var at=foot+Orbit(angle,radius,.68f);
                if (!SpatialVisualEffects.IsRelevant(at,12,true)) continue;
                var tile=World.world.GetTile(FloorToInt(at.x),FloorToInt(at.y));
                if(tile==null) continue;
                bool roof=tile.hasBuilding();
                float h=8+PixelMotion.Noise(seed,3)*3-(roof?1.55f:0);
                Vector2 land=at+Vector2.up*(roof?1.55f:0);
                float age=Repeat(t*asset.falling_speed*7.5f/h+PixelMotion.Noise(seed,4),1);
                float descent=age/(1-fall.Splash);
                float alpha=power*Clamp01(age*8);
                if(descent<1)
                {
                    Vector2 pos=land+fall.Above(descent,h,h*slope,seed%149);
                    var tail=land+fall.Above(Max(0,descent-.13f*fall.Tail),h,h*slope,seed%149);
                    if(!ice)Filament(air,pos,tail,honey?.146f:.099f,Fade(tint,alpha));
                    float spin=seed%181+descent*235;
                    if(ice)
                    {
                        air.Stamp(CrystalDrop,pos,.68f,Fade(tint,alpha),spin);
                        if (Cos(spin*.07f)>.91f) air.Stamp(Star,pos,.97f,Fade(Color.white,alpha*.88f));
                    }
                    else if(honey)
                    {
                        float w=.73f+.25f*Sin(descent*PI);
                        air.Stamp(Shade,pos,2.32f*w,Fade(tint,alpha*.61f));
                        air.Stamp(Drop,pos,.82f*w,Fade(Gold,alpha));
                        air.Stamp(Pill,pos+new Vector2(-.068f,.065f),.22f,Fade(Color.white,alpha));
                    }
                    else if(frames.Length>0)
                        air.Add(frames[(seed&int.MaxValue)%frames.Length],pos,asset.default_scale,Fade(tint,alpha));
                    continue;
                }
                float uHit=Clamp01((age+fall.Splash-1)/fall.Splash);
                float strength=alpha*(1-uHit);
                var surfaceLayer=roof?air:ground;
                if (honey)
                    surfaceLayer.Stamp(Shade,land,1+2*uHit,Fade(Gold,strength*.72f));
                else surfaceLayer.Add(ThreadInk,land,new Vector2(.36f+.78f*uHit,.14f),Fade(tint,strength),Quaternion.identity);
                if(ice || honey || k%4==0)
                    for(int side=-1;side<=1;side+=2)
                    {
                        var bit=land+new Vector2(side*uHit*(ice?.94f:.56f),Precipitation.Rebound(uHit)*(honey?.56f:ice?.82f:.29f));
                        air.Stamp(ice?CrystalDrop:honey?Star:Pill,bit,ice?.37f:honey?.26f:.14f,
                            Fade(tint,strength),side*uHit*118);
                    }
            }
        }
    }

    /// <summary>冰粒用两条切面和一侧高光，旋转时仍有区别于圆露的尖角。</summary>
    private static readonly PixelImage CrystalDrop = Ink("....4....","...343...","..34432..",".3444322.","344443221",".2343321.","..23321..","...231...","....2....");

    /// <summary>只跟随原版正在运动的主滴，不用另一个计时器估算它的高度。</summary>
    private static void Drops(MapSpriteEffects air, OpportunityWorld world)
    {
        foreach (var row in world.Falling)
        {
            if (!row.Flying) continue;
            Vector2 position = row.Body.transform.position;
            if (!SpatialVisualEffects.IsRelevant(position, 3, true)) continue;
            Color hue = row.Material == Matter.Nectar ? Gold : Silver;
            var fall = Precipitation.Of(row.Material);
            var at = row.Source.Landing(row.Number);
            if (row.Material == Matter.Ice)
                air.Stamp(CrystalDrop,position,.98f,Color.white,position.y*35);
            groundShadow(air,at,hue,position);
            static void groundShadow(MapSpriteEffects canvas, Vector2 p, Color tone, Vector2 head)
            {
                float contact=Clamp01(1-(head-p).magnitude*.18f);
                if(contact>0)canvas.Stamp(Shade,p,1.64f,Fade(tone,contact*.51f));
            }
            var sprite = row.Body.GetComponent<SpriteRenderer>().sprite;
            if (sprite != null) air.Add(sprite, position, .21f, Color.white);
            air.Stamp(Shade, position, 1.96f, Fade(hue, .57f));
            Filament(air, position, position + Vector2.up * fall.Tail, .16f, hue);
        }
    }

    /// <summary>沿父部位反查由哪个云胞供给，不让另一朵无关的云跟着闪电。</summary>
    private static bool Feeds(Score plan, int parent, int child)
    {
        while (child >= 0)
        {
            if (parent == child) return true;
            child = plan[child].From;
        }
        return false;
    }

    /// <summary>云腹厚度和降水量使用同一放蓄周期。</summary>
    private static float CloudFill(float t, int i) => .5f + .5f * Sin(t * .91f + i * 2.4f);

    private static int Cells(Sky sky) => Clamp(CeilToInt(sky.Radius * .26f), 9, 32);
    private static Vector2 CloudTop(Vector2 foot, int i) => foot + new Vector2(-.47f, 1) * (2.6f + i % 5 * .55f);

    /// <summary>每个云胞独立漂移。雨幕和云影由同一组坐标产生。</summary>
    private static Vector2 CloudFoot(Sky sky, float phase, float t, int i, int count)
    {
        float seed = sky.Seed % 997 + i * 2.4f;
        float r = Sqrt((i + .5f) / count);
        return sky.At(phase, Cos(seed) * r * .92f, Sin(seed) * r * .77f + .06f * Sin(t * .46f + seed));
    }

    /// <summary>每颗流星取同一条有高度的轨迹。飞行、地面投影和碎火都收在已经选中的那一格。</summary>
    private static void Meteor(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light,
        Vector2 target, int seed, float u, Vector2? emitter)
    {
        var slope = new Vector2(14 + PixelMotion.Noise(seed, 0) * 9, -8 - PixelMotion.Noise(seed, 1) * 7);
        if (emitter.HasValue) slope = target - emitter.Value + Vector2.up * 11;
        Vector2 foot = target - slope * (1 - u);
        float height = 11 * (1 - u * u);
        Vector2 head = foot + Vector2.up * height;
        float glow = Mathf.SmoothStep(0, 1, u * 4);
        Color amber = new(1, .45f, .095f);
        light.Add(foot, Vector2.right, 7, 7, new Color(1.82f, 1.27f, .95f), glow * u);
        var shadow = new PixelShadow(new Vector3(foot.x, foot.y, height), slope, 1.55f, .78f, glow, PixelShadow.Outline.Round);
        var mark = shadow.Project();
        ground.Add(mark.Image, mark.Centre, mark.Size, mark.Tint, mark.Rotation);
        for (int k = 20; k > 0; k--)
        {
            float v = k * .05f, prev = u - v * .43f;
            if (prev < 0) continue;
            var trail = target - slope * (1 - prev) + Vector2.up * (11 * (1 - prev * prev));
            var spark = trail + new Vector2(PixelMotion.Noise(seed, k) - .5f, PixelMotion.Noise(seed, -k) - .5f) * v * 2.5f;
            air.Stamp(Shade, trail, 3.3f + v, Fade(new Color(.37f, .12f, .06f), glow * .34f * (1 - v)));
            if (k > 9)
                air.Stamp(Shade, spark + Vector2.up * (v * .7f), 2.8f * v, Fade(new Color(.22f, .17f, .24f), glow * .36f * (1 - v)));
            air.Stamp(Star, spark, .27f + .48f * (1 - v), Fade(Gold, (1 - v) * glow));
            air.Stamp(Shade, trail, (1 - v) * 1.7f, Fade(Color.Lerp(Color.white, amber, v * 2), glow));
        }
        air.Stamp(Shade, head, 7.6f, Fade(amber, .79f * glow));
        air.Stamp(Cinder, head, 2.46f, Fade(Color.white, glow), seed % 360 + u * 110);
    }

    /// <summary>接触闪光消退后只在真正产生矿物的位置溅起石屑。</summary>
    private static void Impact(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light, in SkyContact hit, float age)
    {
        Vector2 p = hit.Foot;
        float flash = Mathf.Clamp01(1 - age * 3);
        bool wet = (hit.Result & Trace.Water) != 0;
        bool mined = (hit.Result & Trace.Ore) != 0;
        var tone = wet ? new Color(.7f, .9f, 1) : Gold;
        if (wet) Ripples(ground, p, tone, age);
        light.Add(p, Vector2.right, 9, 9, new Color(2, 1.6f, 1.18f), flash);
        air.Stamp(Shade, p, 8.5f, Fade(tone, flash));
        air.Stamp(Shade, p, 2.4f, Fade(Color.white, flash));
        if (!wet && !mined) return;
        for (int k = 0; k < 18; k++)
        {
            float u = age * (1.2f + PixelMotion.Noise(hit.Seed, k));
            if (u >= 1) continue;
            var at = p + Orbit(k * 2.4f, u * (1.8f + PixelMotion.Noise(hit.Seed, -k) * 2.7f), .72f);
            var pos = at + Vector2.up * (u * (1 - u) * 9);
            ground.Stamp(Shade, at, .71f, Fade(Color.black, .34f * (1 - u)));
            air.Stamp(wet ? Star : Pill, pos, .29f + .37f * (1 - u), Fade(Color.Lerp(tone, wet ? tone : new Color(.59f, .34f, .23f), u * 2), 1 - u * u), k * 15 + u * 330);
        }
    }

    /// <summary>沿风带铺开有间隙的云团，云腹和地上半影使用同一组位置和朝向。</summary>
    private static void Banks(MapSpriteEffects air, WorldIllumination light, Sky sky, int index, float phase, float t, float opacity)
    {
        var plan = sky.Plan;
        bool storm = Feeds(plan, index, plan.Strike);
        bool raining = Feeds(plan, index, plan.Rain);
        float scale = plan[index].Scale;
        float radius = sky.Radius;
        float angle = sky.Angle * Mathf.Rad2Deg;
        int cells = Cells(sky);
        for (int i = 0; i < cells; i++)
        {
            Vector2 foot = CloudFoot(sky, phase, t, i, cells);
            float fill = CloudFill(t, i);
            float width = Min(23, radius * .31f) * scale * (.74f + .42f * fill + .19f * Sin(i * 6.94f + phase * 3));
            Vector2 top = CloudTop(foot, i);
            light.Add(foot, sky.Cross, width * .76f, width * .51f, new Color(.54f, .59f, .70f),
                opacity * (storm ? .52f : .32f));
            if (!SpatialVisualEffects.IsRelevant(top, width + 8, true)) continue;
            if (raining)
            {
                // 雨脚从云底向下渐开，同一云胞由稀疏到成幕，迎风面始终先于后缘。
                for (int k = 0; k < 9; k++)
                {
                    float spread = PixelMotion.Noise(sky.Seed + i, k) - .5f;
                    Vector2 start = top + sky.Cross * (spread * width * .81f);
                    Vector2 end = start - new Vector2(1.64f, 5.3f + 1.67f * Sin(k + phase * 5));
                    air.Add(Curtain, (start + end) * .5f, new Vector2(width * .28f, (end - start).magnitude),
                        Fade(Silver, opacity * fill * .31f), Quaternion.Euler(0, 0, 163));
                }
            }
            air.Add(StormBanks[i % StormBanks.Length], top, new Vector2(width, width * .72f),
                Fade(storm ? new Color(.8f, .86f, 1) : new Color(1, 1, 1), opacity * (storm ? .66f : raining ? .44f : .31f)),
                Quaternion.Euler(0, 0, angle + 90 + 21 * Mathf.Sin(i)));
            if (storm && fill > .69f)
            {
                Vector2 other = CloudTop(CloudFoot(sky, phase, t, (i + 3) % cells, cells), (i + 3) % cells);
                float snap = Pow(Max(0, Sin(t * 5 + i * 4.1f)), 12);
                if (snap > .08f && (other - top).sqrMagnitude < width * width * 2.75f)
                {
                    var d = other - top;
                    Fissure(air, (top + other) * .5f, d.magnitude * .5f, t, Silver, snap * opacity * .74f, true, d.normalized);
                    light.Add(foot, sky.Cross, width * .63f, width * .47f, new Color(1.35f, 1.67f, 1.9f), opacity * snap);
                }
            }
            if (storm && i % 3 == 0)
                SheetLightning(air, top, width * .64f, sky.Seed + i, t, opacity);
        }
    }

    /// <summary>云内亮起的先兆与后续放电共用空间挂点，通道两端分别落在云腹和真实格心。</summary>
    private static Vector2 SourceAbove(Vector2 p, int seed) =>
        p + new Vector2(Mathf.Sin(seed % 631 * 2.4f) * 4 - 1.9f, 5.8f + 1.6f * Mathf.Cos(seed % 943));

    /// <summary>短时回执可跨过最后一拍，暂停时年龄不变。</summary>
    private static void Echoes(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light, OpportunityWorld world)
    {
        double now = World.world.getCurWorldTime();
        foreach (var hit in world.Contacts)
        {
            if (hit.Rule == null) continue;
            float age = (float)(now - hit.Time);
            if (age < 0 || age > 1.25f) continue;
            var p = hit.Foot;
            if (hit.Source.Plan.Rain >= 0 && hit.Source.Sends(hit.Ordinal,Act.Pour) && age < .59f)
            {
                var substance = hit.Source.Plan[hit.Source.Plan.Rain].Material;
                float life = age / .59f;
                var tint = substance == Matter.Nectar ? Gold : Silver;
                Arc(ground,p,.32f+life*1.84f,.43f,.48f,5.67f,16,.10f,Fade(tint,1-life));
                if (substance == Matter.Ice)
                    for(int chip=0;chip<5;chip++)
                    {
                        var point = p+Orbit(chip*2.4f,life*1.65f,.55f)+Vector2.up*Precipitation.Rebound(life);
                        air.Stamp(CrystalDrop,point,.46f,Fade(tint,1-life),chip*31+life*240);
                    }
            }
            if ((hit.Result & (Trace.Quenched | Trace.Fed)) != 0)
            {
                bool steam = (hit.Result & Trace.Quenched) != 0;
                float u = age * .8f;
                float a = Mathf.Sin(u * Mathf.PI);
                var dot = p + new Vector2(Mathf.Sin(hit.Seed + u * 4) * .32f, u * 2.4f);
                air.Stamp(Shade, dot, steam ? 1.9f : 2.6f, Fade(steam ? Color.white : Gold, a * .54f));
                if (!steam) air.Stamp(Star, dot, .75f, Fade(Gold, a));
                continue;
            }
            if ((hit.Source.EffectsAt(hit.Ordinal) & Gift.Wet) != 0 && (hit.Result & Trace.Water) != 0) Ripples(ground, p, Color.white, age);
            if (hit.Result == Trace.Joined)
            {
                float u = age / 1.25f;
                Arc(ground, p, 1.2f + u * 3, .62f, u * 4, 5.2f, 28, .7f, Fade(Silver, 1 - u));
                Glint(air, p + Vector2.up * 2, Silver, 1 - u, 3);
                continue;
            }
            if ((hit.Source.EffectsAt(hit.Ordinal) & Gift.Impact) != 0 && (hit.Result & ~(Trace.Water | Trace.Ore)) == 0) Impact(ground, air, light, hit, age);
            if ((hit.Result & Trace.Bolt) != 0)
            {
                var sky = hit.Source;
                int port = sky.Plan.Strike;
                float phase = (float)sky.HitPhase(hit.Ordinal);
                Vector2 top = port >= 0 ? Emitter(sky, sky.Plan[port], phase, (float)(hit.Time % 4096), hit.Seed, p) ?? SourceAbove(p, hit.Seed) : SourceAbove(p, hit.Seed);
                Vector2 path = top - p;
                float flash = Mathf.Clamp01(1 - age * 2.8f);
                flash *= .65f + .35f * Mathf.Cos(age * 45);
                var ice = new Color(.56f, .74f, 1);
                if (flash > 0)
                {
                    light.Add(p, Vector2.right, 17, 17, new Color(2, 2.28f, 2.65f), flash);

                    air.Stamp(Shade, top, 12, Fade(ice, flash * .8f));
                    Fissure(air, (top + p) * .5f, path.magnitude * .5f, hit.Seed % 257 + age, ice, flash, true, path.normalized);
                    air.Stamp(Shade, p, 2.4f, Fade(Color.white, flash));
                }
                if ((hit.Result & Trace.Water) != 0) Ripples(ground, p, ice, age);
            }
        }
    }

    /// <summary>水面波纹由短弧组成，保留原版水面底色。</summary>
    private static void Ripples(MapSpriteEffects ground, Vector2 p, Color color, float age)
    {
        for (int i = 0; i < 3; i++)
        {
            float u = age - i * .13f;
            if (u <= 0 || u >= 1) continue;
            Arc(ground, p, .21f + Mathf.Sqrt(u) * 2.7f, .66f, i * 2.4f, 4.6f, 22, .32f * (1 - u * .7f), Fade(color, .85f * (1 - u)));
        }
    }

    /// <summary>只从镜头内稀疏读取可见水面和真实房屋，房屋按脚点去重。</summary>
    private static void Shore(MapSpriteEffects ground, MapSpriteEffects air, Sky sky, float phase, float t, float fade, bool map)
    {
        var camera = World.world.camera;
        Vector2 eye = camera.transform.position;
        float half = camera.orthographicSize;
        float span = half * camera.aspect;
        var rule = sky.Rule;
        bool shade = sky.Plan.Red || sky.Plan.Occult;
        bool wet = sky.Plan.Wet;
        bool open = rule.Has(Gift.Opening);
        bool heat = sky.Plan.Heat;
        bool eclipse = sky.Plan.Occult;
        bool twin = sky.Plan.Twin;
        bool red = shade && !eclipse;
        if (rule.Has(Gift.Impact) && sky.Plan.Count == 1) return;
        int stride = map ? Mathf.Max(3, Mathf.CeilToInt(span / 70)) : 1;
        int top = Mathf.Min(MapBox.height, Mathf.CeilToInt(eye.y + half + 7));
        int right = Mathf.Min(MapBox.width, Mathf.CeilToInt(eye.x + span + 7));
        int bottom = Mathf.Max(0, (int)(eye.y - half - 7)) / stride * stride;
        int left = Mathf.Max(0, (int)(eye.x - span - 7)) / stride * stride;
        Vector2 origin = sky.Center(phase), direction = sky.Direction, cross = sky.Cross;
        float r = sky.Radius;
        var tint = red ? Vermilion : heat ? Gold : open ? new Color(.76f, .59f, 1) : Silver;
        for (int y = bottom; y < top; y += stride)
            for (int x = left; x < right; x += stride)
            {
                var tile = World.world.GetTile(x, y);
                int seed = (x * 7639 ^ y * 2371) & 65535;
                var b = tile.building;
                bool rooted = !map && b != null && b.current_tile == tile;
                bool house = rooted && b.asset.city_building;
                bool tree = rooted && b.asset.flora;
                bool water = tile.Type.liquid && !tile.Type.lava;
                if (!house && !tree && !(water && !map) && seed % 7 != 0) continue;
                var p = new Vector2(x + .5f, y + .5f);
                var delta = p - origin;
                float strength = sky.StrengthAt(delta, cross, direction) * fade;
                if (strength < .01f) continue;
                float distance = delta.magnitude / r;
                float dark = eclipse ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.54f, .25f, distance)) * fade : 0;
                if (twin && (house || tree)) TwoShadows(ground, b, p, direction, phase, strength);
                if (tree && eclipse && dark > .08f && dark < .92f)
                {
                    float glow = 2.7f * dark * (1 - dark);
                    Pinhole(ground, p + new Vector2(.78f, -.48f), Vector2.Dot(direction, delta) < 0 ? 1 : -1, glow);
                }
                if (house && shade)
                {
                    float night = eclipse ? dark : Mathf.SmoothStep(0, 1, (strength - .68f) * 4);
                    if (night <= .03f) continue;
                    float glow = night * (.9f + .1f * Mathf.Sin(t * 6 + seed));
                    air.Stamp(Shade, p, 3.1f, Fade(new Color(1, .51f, .09f), glow * .38f));
                    air.Add(ThreadInk, p, new Vector2(.32f, .19f), Fade(Gold, glow), Quaternion.Euler(0, 0, 90));
                }
                if (water)
                {
                    if (twin) Reflection(ground, p, seed, origin, t, strength, Mathf.Min(12, r * .14f), Gold, -1, 0);
                    float power = eclipse ? strength * (1 - dark) : strength;
                    Reflection(ground, p, seed, origin, t, power, Mathf.Min(12, r * .14f), tint, twin ? 1 : 0, dark);
                    if (wet && seed % 8 == 0 && !map)
                    {
                        float u = Mathf.Repeat(t * 1.7f + seed * .713f, 1);
                        if (u < .5f) Arc(ground, p, u * 1.2f, .56f, seed, 5.8f, 11, .21f, Fade(Silver, (1 - 2 * u) * strength));
                    }
                }
                else if (tree && (wet || rule.Has(Gift.Growth)))
                {
                    float a = Mathf.Max(0, Mathf.Sin(t * 2 + seed));
                    air.Stamp(Star, p + Vector2.up * 1.3f, .38f, Fade(wet ? Color.white : Gold, strength * a));
                }
                if (!map && (red && tree || heat && !house && seed % 3 == 0))
                    Updraft(ground, air, p, seed, t, strength, red, water);
            }
    }
}
