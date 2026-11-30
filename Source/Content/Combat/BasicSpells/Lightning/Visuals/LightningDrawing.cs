using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

/// <summary>原画法使用的主闪时点、真实触点和地表回执。</summary>
internal class LightningImpact
{
    /// <summary>主闪碰到的屏障位置，按从高到低的接触顺序记录。</summary>
    internal readonly List<Vector3> Shields = new();
    /// <summary>原版地块变化及收到回执的时点。</summary>
    internal readonly List<(SurfaceScorch Result, float At)> Scorches = new();
    /// <summary>原版建筑损伤及收到回执的时点。</summary>
    internal readonly List<(BuildingStrikeResult Result, float At)> DamagedBuildings = new();
    /// <summary>主闪接通的时点和抵达地面的雷力比例。</summary>
    internal float Flashed = -1f, GroundFraction;
}

/// <summary>一处落点的地面受光和空中主闪分别提交到原版画层。</summary>
internal sealed partial class LightningDrawing : IDisposable
{
    private const float Density = 12f;
    private readonly PixelWorldCanvas ground, air;
    private readonly Vector2 centre;
    private readonly Vector2 anchor;
    /// <summary>云口高度。巨相的高处雷脊仍连到原有的真实触点。</summary>
    internal float Height { get; }
    private readonly SpellAppearance appearance;
    private readonly int width, rows;
    /// <summary>接通后的稳定放电路径，在同一通道上改变亮度。</summary>
    private readonly Vector2[] joints = new Vector2[25];
    /// <summary>每条侧弧从主干的哪个拐点分出。</summary>
    private static readonly int[] ForkRoots = [8, 17];
    private static Sprite icon;

    internal static Sprite Icon => icon ??= CreateIcon();

    internal LightningDrawing(Transform parent, Vector2 centre, float height, float radius, int waterReach,
        SpellAppearance appearance)
    {
        this.centre = centre;
        this.appearance = appearance;
        Height = height + 4f * GrandAmount(appearance.Target);
        float reach = waterReach > 0 ? waterReach + 1.5f : Max(3.7f, radius + .6f);
        float sky = Max(reach, Height * .83f + 1f);
        anchor = centre + Vector2.up * ((sky - reach) * .5f);
        float halfWidth = Max(reach, 5.65f * Sqrt(radius / 2f), 2f + 3.25f * GrandAmount(appearance.Target));
        width = CeilToInt(halfWidth * 2f * Density);
        rows = CeilToInt((reach + sky) * Density);
        ground = new PixelWorldCanvas(parent, "落雷 · 地表", RenderSortingLayerNames.Objects_4, -108, width, rows, Density);
        air = new PixelWorldCanvas(parent, "落雷 · 放电", RenderSortingLayerNames.EffectsTop_5, 1, width, rows, Density);
        ground.Place(anchor, false);
        air.Place(anchor, false);
    }

    /// <summary>根据真实阶段画预告、一次接触或余电。每个落点都有自己的时钟。</summary>
    internal void Draw(LightningPoint point, float time, float radius, float interruptedAt, bool finalWave)
    {
        if (point.Flashed < 0f)
        {
            float strength = interruptedAt >= 0f ? 1f - Clamp01((time - interruptedAt) / .17f) : 1f;
            float progress = Clamp01(1f - (point.At - time) / .45f);
            DrawWarning(time, radius, progress, point.Seed, strength, point.Water);
        }
        else
        {
            DrawImpact(point, time, radius, point.Seed, point.Water, finalWave);
        }
    }

    /// <summary>在已锁定的落点画出蓄势，亮度跟随实际准备进度。</summary>
    /// <param name="time">本次画面的世界时钟。</param>
    /// <param name="radius">预告的落点半径。</param>
    /// <param name="progress">蓄势进度。</param>
    /// <param name="seed">本落点的固定种子。</param>
    /// <param name="strength">预告亮度。</param>
    /// <param name="water">已预告的水路。</param>
    internal void DrawWarning(float time, float radius, float progress, int seed, float strength = 1f,
        LightningWater water = null)
    {
        ground.Clear();
        air.Clear();
        Vector2 foot = Pixel(centre);
        float grand = GrandAmount(appearance.At(time, appearance.Seconds));
        Warning(foot, radius * Density, progress, strength, seed);
        DrawGrandWarning(foot, radius * Density, progress, strength, grand, seed);
        WaterLight(water, time, strength * .78f, false);
        ground.Publish();
        air.Publish();
    }

    /// <summary>按屏障接触、接地和原版地表回执画出主闪与余势。</summary>
    /// <param name="contact">本次已确认的实际触点和地表变化。</param>
    /// <param name="time">本次画面的世界时钟。</param>
    /// <param name="radius">落点半径。</param>
    /// <param name="seed">本落点的固定种子。</param>
    /// <param name="water">接地后真正导通的水路。</param>
    /// <param name="finalWave">这一闪是否属于第二波。</param>
    internal void DrawImpact(LightningImpact contact, float time, float radius, int seed, LightningWater water = null,
        bool finalWave = false)
    {
        ground.Clear();
        air.Clear();
        Vector2 foot = Pixel(centre);
        float age = time - contact.Flashed;
        float grand = GrandAmount(appearance.At(time, appearance.Seconds));
        bool grounded = contact.GroundFraction > 0f;
        float impact = Sqrt(contact.GroundFraction);
        if (age < .30f && (grounded || contact.Shields.Count > 0))
        {
            Vector3 end = grounded ? (Vector3)centre : contact.Shields[contact.Shields.Count - 1];
            Vector2 sky = Air(new Vector3(centre.x, centre.y, Height));
            DrawChannel(Air(end), sky, radius, age, grounded ? impact : 1f, seed, finalWave);
            DrawGrandCrown(sky, Air(end), age, grand, seed);
            foreach (Vector3 shield in contact.Shields) ShieldLight(Air(shield), age, seed);
        }

        if (grounded)
        {
            if (age < .38f)
            {
                float span = radius * Density;
                GroundContact(foot, span, age, impact, seed);
                DrawGrandRoots(foot, span, age, impact, grand, seed);
                ContactSplash(foot, span, age, impact);
            }
            if (water?.Advancing == true) WaterLight(water, age, impact, true);
            foreach (var mark in contact.Scorches) ScorchGrit(mark.Result, time - mark.At, seed);
            foreach (var hit in contact.DamagedBuildings) BuildingImpact(hit.Result, time - hit.At, seed);
        }

        ground.Publish();
        air.Publish();
    }

    /// <summary>稳定的可躲避边界，收向中心的冷亮碎片预示何时接通。</summary>
    private void Warning(Vector2 at, float span, float charge, float strength, int seed)
    {
        WarningSurface(at, span, Lerp(.37f, .50f, charge) * strength, seed);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * 2.3999f + Noise(seed, i) * .4f;
            float reach = span * Lerp(.75f + Noise(seed, i + 14) * .15f, .14f, charge);
            Vector2 p = at + new Vector2(Cos(angle), Sin(angle)) * reach;
            ground.Box(p.x, p.y, i % 2 == 0 ? 3f : 2f, 1f, "#9dc8f0", strength * Lerp(.22f, .75f, charge));
        }

        float seedLight = InverseLerp(.77f, 1f, charge);
        ground.Disc(at, 2f + seedLight * 2f, 1.5f, "#dceefe", seedLight * strength * .59f);
    }

    /// <summary>沿固定拐点画侧弧和主干，把最宽的短白芯压到真实接触处。</summary>
    /// <param name="end">确认接触点在画布上的位置。</param>
    /// <param name="start">锁点正上方的起点。</param>
    /// <param name="radius">实际作用半径，用于确定电弧粗细。</param>
    /// <param name="age">接通后经过的世界秒数。</param>
    /// <param name="strength">抵达这个接触点的亮度。</param>
    /// <param name="seed">同一个落点的固定种子。</param>
    /// <param name="finalWave">是否为第二波。</param>
    private void DrawChannel(Vector2 end, Vector2 start, float radius, float age, float strength, int seed, bool finalWave)
    {
        float length = end.y - start.y;
        if (length <= .5f) return;
        float size = Sqrt(radius / 2f) * (finalWave ? 1.13f : 1f);
        float bendScale = Min(size, length / 72f);
        float sway = Noise(seed, 7) < .5f ? -1f : 1f;
        joints[0] = end;
        joints[joints.Length - 1] = start;
        for (int index = 1; index < joints.Length - 1; index++)
        {
            float along = index / (float)(joints.Length - 1);
            float broad = Lerp(Noise(seed, index / 4 + 8), Noise(seed, index / 4 + 9), index % 4 * .25f) - .5f;
            float kink = (Noise(seed, index + 47) - .5f) * 12f;
            float bend = (broad * 44f + kink + sway * 15f * Sin(along * 5.6f)) * Sin(PI * along);
            joints[index] = Vector2.Lerp(end, start, along) + new Vector2(bend * bendScale, 0f);
        }

        if (age < .119f) DrawForks(length, bendScale, age, sway, seed);

        float flash = 1f - Smooth(.026f, .116f, age);
        float contact = strength * (1f - Smooth(.053f, .097f, age));
        float shift = .046f * Smooth(.016f, .116f, age);
        float fromBand = ChannelBand(0f, shift);
        float fromFoot = 1f;
        float thin = Lerp(.52f, Max(.8f, size * .90f), flash);
        float swelling = size * 1.65f * flash;
        float footWidth = size * 4.3f * contact;
        for (int index = 0; index < joints.Length - 1; index++)
        {
            float toBand = ChannelBand((index + 1f) / (joints.Length - 1), shift);
            float toFoot = 1f - Smooth(3f * size, 24f * size, end.y - joints[index + 1].y);
            float band = (fromBand + toBand) * .5f;
            float foot = contact * (fromFoot + toFoot) * .5f;
            float linger = Noise(seed, index / 3 + 409);
            float duration = Lerp(.168f, .258f, linger);
            float light = 1f - Smooth(.071f, duration, age);
            float gap = Smooth(Lerp(.088f, .137f, linger), duration, age);
            float hot = Max(foot, flash * .56f * Smooth(.33f, .75f, band));
            Vector2 from = Vector2.Lerp(joints[index], joints[index + 1], gap * .39f);
            Vector2 to = Vector2.Lerp(joints[index], joints[index + 1], 1f - gap * .32f);
            DrawArc(air, from, to, thin + swelling * fromBand + footWidth * fromFoot,
                thin + swelling * toBand + footWidth * toFoot,
                light * Lerp(Lerp(.77f, .91f, band), 1f, foot), hot, flash * band,
                coreLimit: Lerp(1.94f, 3.75f, foot));
            fromBand = toBand;
            fromFoot = toFoot;
        }
    }

    /// <summary>空中两处折角稍宽，中间保持纤细。</summary>
    /// <param name="along">从接触点到主干顶端的比例。</param>
    /// <param name="shift">亮段向接触点移动的距离。</param>
    private static float ChannelBand(float along, float shift)
    {
        float middle = 1f - Smooth(.055f, .15f, Abs(along - .43f + shift));
        float upper = 1f - Smooth(.035f, .13f, Abs(along - .76f + shift));
        return Max(middle, upper);
    }

    /// <summary>两条侧弧错开暗下，各在同一次短余闪里掠过。</summary>
    /// <param name="length">主干在画布上的高度。</param>
    /// <param name="size">侧弧随主干高度调整的比例。</param>
    /// <param name="age">接通后经过的世界秒数。</param>
    /// <param name="sway">主干偏向画布的左侧或右侧。</param>
    /// <param name="seed">同一个落点的固定种子。</param>
    private void DrawForks(float length, float size, float age, float sway, int seed)
    {
        for (int branch = 0; branch < ForkRoots.Length; branch++)
        {
            float offset = branch * .012f;
            float first = (1f - Smooth(.022f + offset, .059f + offset, age)) * (.66f - branch * .17f);
            float afterglow = Smooth(.062f + offset, .079f + offset, age) *
                (1f - Smooth(.088f + offset, .107f + offset, age)) * (.33f - branch * .09f);
            float pulse = first + afterglow;
            if (pulse < .025f) continue;

            int root = ForkRoots[branch];
            Vector2 origin = joints[root];
            float side = branch == 0 ? sway : -sway;
            float room = (side > 0f ? width - origin.x : origin.x) - 8f;
            float span = Min(Lerp(18f, 31f, Noise(seed, root + 63)) * size, room);
            float drop = length * Lerp(.13f, .21f, Noise(seed, root + 82));
            float half = Max(.78f, 1.18f * size) * Lerp(.60f, 1f, pulse);
            Vector2 previous = origin;
            for (int section = 1; section <= 3; section++)
            {
                float along = section / 3f;
                float kink = (Noise(seed, root * 7 + section + 113) - .5f) * 6f;
                Vector2 next = origin + new Vector2(side * (span * Sqrt(along) + kink), drop * along);
                float nextHalf = Lerp(Max(.75f, size), .39f, along) * Lerp(.60f, 1f, pulse);
                DrawArc(air, previous, next, half, nextHalf, pulse * Lerp(1f, .56f, along));
                previous = next;
                half = nextHalf;
            }
        }
    }

    /// <summary>从亮芯向外铺蓝白底光，只有粗亮段的一侧短暂带暗缘。</summary>
    /// <param name="canvas">当前电弧所在的画层。</param>
    /// <param name="from">电弧起点。</param>
    /// <param name="to">电弧终点。</param>
    /// <param name="fromHalf">起点的半宽，单位为画布像素。</param>
    /// <param name="toHalf">终点的半宽，单位为画布像素。</param>
    /// <param name="intensity">整段亮度。</param>
    /// <param name="heat">局部白芯和外侧光的强度。</param>
    /// <param name="edge">单侧暗缘的强度。</param>
    /// <param name="material">贴地的电弧只画在实际接触区的同类地块。</param>
    /// <param name="coreLimit">白芯的最大半宽，单位为画布像素。</param>
    private void DrawArc(PixelWorldCanvas canvas, Vector2 from, Vector2 to, float fromHalf, float toHalf,
        float intensity, float heat = 0f, float edge = 0f, SurfaceKind material = SurfaceKind.Hidden, float coreLimit = 1.94f)
    {
        if (intensity < .025f) return;
        var state = new Vector4(fromHalf, toHalf, intensity, heat);
        if (material == SurfaceKind.Hidden)
            canvas.Lightning(from, to, state, new Vector4(edge, coreLimit), false);
        else
        {
            float reach = Max(fromHalf, toHalf) + Lerp(.85f, 3.45f, heat);
            DrawSurfaceArc(canvas, from, to, reach, state, new Vector4(edge, coreLimit, (int)material));
        }
    }

    /// <summary>以像素为单位铺出靛色暗缘、蓝紫中层和可选的短白芯。</summary>
    /// <param name="canvas">按实际高度选用的地面或空中画布。</param>
    /// <param name="from">电弧的起点。</param>
    /// <param name="to">电弧的终点。</param>
    /// <param name="half">蓝紫中层的半宽，单位为画布像素。</param>
    /// <param name="intensity">这段电弧的亮度。</param>
    /// <param name="white">最亮一拍的局部亮芯强度。</param>
    /// <param name="material">传入地表材质时，只在实际接触区的同类格子上绘制。</param>
    private void Trace(PixelWorldCanvas canvas, Vector2 from, Vector2 to, float half, float intensity,
        float white = 0f, SurfaceKind material = SurfaceKind.Hidden)
    {
        if (intensity < .025f) return;
        var state = new Vector4(half, half, intensity, white);
        if (material == SurfaceKind.Hidden)
            canvas.Lightning(from, to, state, default, true);
        else
        {
            float halo = half + Lerp(.55f, 1.45f, intensity) + Lerp(.6f, 3.2f, intensity);
            DrawSurfaceArc(canvas, from, to, halo, state, new Vector4(0f, 0f, (int)material, 1f));
        }
    }

    /// <summary>沿原来的电弧轮廓绘制，只让它在同种接地材质上通过。</summary>
    private void DrawSurfaceArc(PixelWorldCanvas canvas, Vector2 from, Vector2 to, float radius, Vector4 state, Vector4 ink)
    {
        Vector2 span = Vector2.one * radius;
        Vector2 min = Vector2.Min(from, to) - span, max = Vector2.Max(from, to) + span;
        canvas.SpellInk(PixelSpellInk.LightningGroundArc, Rect.MinMaxRect(min.x, min.y, max.x, max.y),
            new Vector4(from.x, from.y, to.x, to.y), state, ink, surfaceData);
    }

    /// <summary>盾面接触只在确认的高度局部回闪。</summary>
    /// <param name="at">盾面接触点在画布上的位置。</param>
    /// <param name="age">挡雷后的世界秒数。</param>
    /// <param name="seed">同一个落点的固定种子。</param>
    private void ShieldLight(Vector2 at, float age, int seed)
    {
        float flash = 1f - Smooth(.044f, .112f, age);
        float hot = 1f - Smooth(.044f, .084f, age);
        float reach = Lerp(4f, 16f, Smooth(0f, .09f, age));
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 crest = at + new Vector2(side * reach * .59f, -1f - Noise(seed, side + 4) * 3f);
            Vector2 tip = at + new Vector2(side * reach, -1f);
            DrawArc(air, at, crest, Lerp(1f, 4.5f, hot), .94f, flash, hot, coreLimit: 3.25f);
            DrawArc(air, crest, tip, .94f, .42f, flash * .84f);
            float spark = Smooth(.035f, .10f, age) * (1f - Smooth(.12f, .23f, age));
            DrawArc(air, tip + new Vector2(side * 2f, -3f), tip + new Vector2(side * 4f, -4f), .66f, .40f, spark * .8f);
        }
    }

    private Vector2 Pixel(Vector2 point) => new(width * .5f + (point.x - anchor.x) * Density, rows * .5f - (point.y - anchor.y) * Density);
    private Vector2 Air(Vector3 point) => Pixel(new Vector2(point.x, point.y + point.z * .83f));
    private static float Noise(int seed, int sample) => PixelMotion.Noise(seed, sample);

    private static float Smooth(float from, float to, float value)
    {
        float t = InverseLerp(from, to, value);
        return t * t * (3f - 2f * t);
    }

    private static Sprite CreateIcon()
    {
        var surface = new PixelRaster(24, 24);
        Vector2[] flash = [new(13, 2), new(21, 2), new(14, 10), new(18, 10), new(6, 22), new(9, 13), new(4, 13)];
        surface.Polygon(new Rgba32(131, 149, 243), flash, static p => p.x, static p => p.y);
        Vector2[] inner = [new(14, 4), new(17, 4), new(12, 11), new(15, 11), new(8, 19), new(11, 12), new(8, 12)];
        surface.Polygon(new Rgba32(229, 248, 255), inner, static p => p.x, static p => p.y);
        var texture = new Texture2D(24, 24, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixelData(surface.Pixels, 0);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, 24f, 24f), new Vector2(.5f, .5f), 1f);
    }

    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
