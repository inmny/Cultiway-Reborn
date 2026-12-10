using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtifactAreaDrawing
{
    private static readonly Vector2[] triangle = new Vector2[3];
    private static readonly Vector2[] panel = new Vector2[4];
    private static readonly ArtPalette Glass = new("#123044", "#377dab", "#7beffa", "#e2fffc");
    private static readonly ArtPalette Brass = new("#43312c", "#995234", "#f3a95d", "#fff1bd");
    private static readonly ArtPalette Jade = new("#213a32", "#378c67", "#83e2ae", "#e1ffb9");
    private static readonly ArtPalette Ash = new("#33252a", "#984037", "#ed7357", "#ffd88e");
    private static readonly ArtPalette Indigo = new("#272741", "#5754a4", "#a899fb", "#f0ddff");
    private static readonly ArtPalette Fire = new("#442321", "#ab492b", "#ff9a3d", "#fff2a0");

    /// <summary>由材料和轮廓选色，珠光取本轮实际材料的主色。</summary>
    private static ArtPalette Colors(ArtifactAreaLook look, ElementComposition element = default) => look switch
    {
        ArtifactAreaLook.Seal or ArtifactAreaLook.Canopy => Brass,
        ArtifactAreaLook.Furnace => Fire,
        ArtifactAreaLook.Inward => Jade,
        ArtifactAreaLook.Rampart => Ash,
        ArtifactAreaLook.Shadow or ArtifactAreaLook.Souls or ArtifactAreaLook.Veil => Indigo,
        ArtifactAreaLook.Banner => new("#492a24", "#b84136", "#ff8263", "#ffeeb3"),
        ArtifactAreaLook.Pearl when element.fire > Max(Max(element.water, element.wood), Max(element.earth, element.iron)) => Fire,
        ArtifactAreaLook.Pearl when element.earth > Max(Max(element.water, element.wood), element.iron) => Brass,
        ArtifactAreaLook.Pearl when element.wood > Max(element.water, element.iron) => Jade,
        _ => Glass
    };

    /// <summary>法域共用实际半径和时钟，各材质按自身的形体展开。</summary>
    private static bool PaintField(PixelWorldCanvas ground, PixelWorldCanvas behind, PixelWorldCanvas air, Area area, double now)
    {
        float age = (float)(now - area.Started);
        float end = area.Closing ? 1f - Clamp01((float)(now - area.Ended) / FieldTail) : 1f;
        float beat = (1f - Clamp01((float)(now - area.LastPulse) / .32f)) * end;
        var emission = area.BodyProfile?.Motion?.Emission;
        if (emission != null)
        {
            // 地纹先预示范围，确认第一拍后才从器身铺出材料。
            age = area.TimeSinceRelease(now);
            if (age < 0f)
            {
                ground.Disc(Pixel(area.Center), area.Radius * Density, area.Radius * Density, area.Palette.Dark, .06f * end);
                return false;
            }
            if (area.Frame.Sampled)
                PaintEmission(behind, area, emission, age, beat, end);
            air = behind;
        }
        float opacity = SmoothStep(.16f, 1f, Clamp01(age / .22f)) * end;
        float radius = area.Radius * Density;
        ground.Disc(Pixel(area.Center), radius, radius, area.Palette.Dark, opacity * (.073f + beat * .045f));
        switch (area.Look)
        {
            case ArtifactAreaLook.Mirror: PaintMirror(ground, area, age, opacity, beat); break;
            case ArtifactAreaLook.Seal: PaintSeal(ground, area, age, opacity, beat); break;
            case ArtifactAreaLook.Inward:
                PaintIntake(ground, behind, air, area, area.DrawAnchor, age, opacity);
                return true;
            case ArtifactAreaLook.Furnace:
                PaintFurnace(ground, behind, air, area, area.DrawAnchor, age, opacity, beat);
                return true;
            case ArtifactAreaLook.Rampart: PaintRampart(ground, air, area, age, opacity, beat, ward: false); break;
            case ArtifactAreaLook.Canopy: PaintRampart(ground, air, area, age, opacity, beat, ward: true); break;
            case ArtifactAreaLook.Shadow: PaintShadow(ground, area, area.DrawAnchor, age, opacity, beat); break;
            case ArtifactAreaLook.Souls: PaintBanners(ground, air, area, age, opacity, beat, souls: true); break;
            case ArtifactAreaLook.Banner: PaintBanners(ground, air, area, age, opacity, beat, souls: false); break;
        }
        return emission != null;
    }

    private static void Triangle(PixelWorldCanvas canvas, Vector3 a, Vector3 b, Vector3 c, string color, float alpha)
    {
        triangle[0] = Pixel(a);
        triangle[1] = Pixel(b);
        triangle[2] = Pixel(c);
        canvas.Poly(color, alpha, triangle);
    }

    private static void Spark(PixelWorldCanvas canvas, Vector3 at, float radius, string color, float alpha) =>
        canvas.Disc(Pixel(at), radius * Density, radius * .68f * Density, color, alpha);

    /// <summary>人物、储量与撞点都从已确认的事件定位。</summary>
    private static bool PaintFlash(PixelWorldCanvas ground, PixelWorldCanvas behind, PixelWorldCanvas air,
        in Flash flash, float phase)
    {
        bool protectedBody = flash.Body?.Profile.Motion != null;
        PixelWorldCanvas front = air;
        if (protectedBody) air = behind;
        var result = flash.Result;
        var colors = flash.Palette;
        Vector3 point = result.Point;
        float fade = Pow(1f - phase, .68f);
        if (flash.Mark == ArtifactResultMark.Follow)
        {
            Stream(air, result.From ?? point, point, phase, colors, 4f);
            Spark(air, point, .26f * fade, colors.Core, fade);
            return protectedBody;
        }
        if (flash.Mark == ArtifactResultMark.Store)
        {
            if (flash.Mounted is { Frame.Sampled: true } mounted) point = mounted.DrawAnchor;
            Spark(air, point, .23f * fade, colors.Bright, .60f * fade);
            Spark(air, point, .105f * fade, colors.Core, fade);
            return protectedBody;
        }
        if (flash.Mark is ArtifactResultMark.GuardBroken or ArtifactResultMark.GuardRecovered || result.GuardHeld.HasValue)
        {
            PaintGuard(behind, front, flash, phase);
            return true;
        }
        if (flash.Mark is ArtifactResultMark.Project or ArtifactResultMark.Summon)
        {
            PaintPacket(behind, flash.Outlet, point, phase, flash.Mark == ArtifactResultMark.Project ? .73f : .45f,
                flash.Mark == ArtifactResultMark.Project ? 1.1f : 1.72f, colors, fade);
            if (flash.Mark == ArtifactResultMark.Summon)
            {
                PaintVeil(behind, point, 1f - phase, fade, colors);
                Particles(front, point, colors, flash.Seed, phase, 9, 1.0f, Vector3.forward * .8f);
            }
            return true;
        }
        switch (result.Kind)
        {
            case SpellEventKind.Travelled:
            case SpellEventKind.ResourceDrained:
            case SpellEventKind.ResourceRestored:
            case SpellEventKind.Healed:
                if (result.Kind == SpellEventKind.Healed && flash.Mark == ArtifactResultMark.Heal)
                    Mist(air, point + Vector3.forward * phase, Vector3.forward, .78f, .61f, phase * 4f, Jade, fade * .83f);
                Vector3 from = result.From ?? flash.Outlet;
                if (protectedBody && flash.Look is ArtifactAreaLook.Pearl or ArtifactAreaLook.Veil or ArtifactAreaLook.Mirror
                    or ArtifactAreaLook.Seal or ArtifactAreaLook.Souls)
                {
                    if (result.Kind == SpellEventKind.ResourceDrained && result.From == null) (from, point) = (point, from);
                    if (result.Kind == SpellEventKind.ResourceRestored && flash.Look == ArtifactAreaLook.Mirror && result.From != null)
                        PaintPacket(air, result.From.Value, flash.Outlet, phase, .32f, .42f, colors, fade);
                    PaintPacket(air, result.Kind == SpellEventKind.ResourceRestored ? flash.Outlet : from, point, phase,
                        Clamp(.28f + Sqrt(Max(0f, result.Amount)) * .04f, .28f, .62f), .68f, colors, fade);
                    break;
                }
                if (result.Kind == SpellEventKind.ResourceDrained && result.From == null) (from, point) = (point, from);
                if (result.Kind == SpellEventKind.ResourceDrained && flash.Look == ArtifactAreaLook.Inward)
                {
                    if (result.From == null && flash.Mounted is { Frame.Sampled: true } mounted)
                        point = mounted.DrawAnchor;
                    PaintIntakeDrain(behind, from, point, phase, colors, result.Amount);
                    return true;
                }
                Stream(air, from, point, phase, flash.Mark == ArtifactResultMark.Heal ? Jade : colors, result.Amount);
                break;
            case SpellEventKind.Reflected:
                Vector3 reflectFrom = result.From ?? flash.Anchor;
                if (protectedBody)
                {
                    Vector3 fold = flash.Look == ArtifactAreaLook.Veil && point.x >= reflectFrom.x ? flash.ReverseOutlet : flash.Outlet;
                    PaintPacket(behind, reflectFrom, fold, phase, .34f, .28f, colors, fade);
                    PaintPacket(behind, fold, point, phase, .44f, .74f, colors, fade);
                    Particles(front, point, colors, flash.Seed, phase, 12, 1.28f, (Vector3)result.DirectionOr(Vector2.right) * .6f);
                    break;
                }
                Lens(air, reflectFrom + Vector3.forward * .79f, new Vector2(.93f, 1.08f), new Vector2(.16f, .987f),
                    Glass, fade, 1f - phase);
                Stream(air, reflectFrom, point, phase, Glass, result.Amount);
                break;
            case SpellEventKind.StatusApplied when flash.Mark is ArtifactResultMark.Bind or ArtifactResultMark.Ward:
                ShapesOnActor(ground, air, point, result.DirectionOr(Vector2.right), flash.Look, colors, phase, fade);
                break;
            case SpellEventKind.StatusApplied when flash.Mark == ArtifactResultMark.Burn:
                Flame(air, point, .30f * fade, (1.68f + phase * .48f) * fade, .24f * fade, phase, fade);
                Particles(air, point, Fire, flash.Seed, phase, 8, 1.2f, Vector3.forward * .70f);
                break;
            case SpellEventKind.StatusCleared:
                float rise = flash.Mark == ArtifactResultMark.Cleanse ? .84f : flash.Mark == ArtifactResultMark.Reveal ? .42f : .06f;
                ShapesOnActor(ground, air, point, Vector2.right, flash.Look, colors, 1f - phase, fade * .66f);
                Particles(air, point, colors, flash.Seed, phase, 13, 1.12f, Vector3.forward * rise);
                break;
            case SpellEventKind.Pulse:
                if (protectedBody) PaintPacket(behind, flash.Outlet, point, phase, .58f, .74f, colors, fade);
                PearlBurst(ground, air, point, flash.Radius, colors, phase, flash.Seed);
                break;
            case SpellEventKind.Arrived:
            case SpellEventKind.Expired:
                if (protectedBody && flash.Look == ArtifactAreaLook.Veil)
                {
                    bool closing = result.Kind == SpellEventKind.Arrived;
                    Vector3 root = Vector3.Lerp(flash.Outlet, point + Vector3.forward, closing ? phase : 1f - phase);
                    PaintVeil(air, root - Vector3.forward, closing ? phase : 1f - phase, fade, colors);
                }
                else ShapesOnActor(ground, air, point, Vector2.right, flash.Look, colors,
                    result.Kind == SpellEventKind.Arrived ? phase : 1f - phase, fade);
                Particles(air, point, colors, flash.Seed, phase, 10, .90f, Vector3.forward * .64f);
                break;
            case SpellEventKind.Pulled:
                Vector3 catchPoint = point + (Vector3)result.Direction * .90f;
                Stream(air, (Vector2)point, catchPoint, phase, colors, result.Amount);
                break;
            case SpellEventKind.Intercepted:
            case SpellEventKind.Blocked:
                Vector2 edge = Vector2.Perpendicular(result.DirectionOr(Vector2.right)) * .73f;
                if (protectedBody && flash.Look == ArtifactAreaLook.Veil)
                {
                    Vector3 sleeve = result.Direction.x >= 0f ? flash.Outlet : flash.ReverseOutlet;
                    PaintPacket(behind, point, sleeve, phase, .48f, .38f, colors, fade);
                    Drapery(front, point, edge.normalized, 1.52f * fade, .85f * fade, phase * 8f, colors, fade);
                    Particles(front, point, colors, flash.Seed, phase, 9, 1.18f, edge * .44f);
                    break;
                }
                Lens(air, point + Vector3.forward * .29f, new Vector2(.53f, .69f) * fade,
                    new Vector2(edge.x * .35f, 1f).normalized, colors, fade, fade);
                Particles(air, point, colors, flash.Seed, phase, 11, 1.05f, edge * .28f);
                break;
            default:
                Particles(air, point, colors, flash.Seed, phase, 6, .66f, (Vector3)result.Direction * .43f);
                break;
        }
        return protectedBody;
    }

    /// <summary>从当前可见挂点铺出带暗背、亮折面和碎光的材料束，停在本次法域以内。</summary>
    private static void PaintEmission(PixelWorldCanvas behind, Area area, ArtifactAreaEmission art, float age,
        float beat, float end)
    {
        float opening = 1f - InverseLerp(.22f, .59f, age);
        float strength = Max(opening, beat * .38f) * end;
        if (strength <= .005f) return;
        Vector3 outlet = area.DrawAnchor;
        ArtPalette colors = area.Palette;
        for (int index = 0; index < art.Count; index++)
        {
            float grain = PixelMotion.Noise((int)area.Id, index + 371);
            float step = (index + .5f) / art.Count - .5f;
            Vector2 direction = Polar(art.Angle + step * art.Spread, 1f);
            Vector3 across = Vector2.Perpendicular(direction);
            Vector3 foot = area.Center + direction * (area.Radius * art.Reach * (.81f + grain * .19f));
            float reach = Lerp(.29f, 1f, Clamp01((age - Abs(step) * .13f) / .28f));
            float width = area.Frame.Height * art.Width * (.71f + grain * .39f);
            float curl = art.Curl * (.41f + grain * .59f);
            float alpha = strength * (.73f + grain * .26f);

            Vector3 Position(float t) => Vector3.Lerp(outlet, foot, t) +
                (across * (curl * Cos(t * 5f - age * 7.2f)) + Vector3.forward * (.13f + curl)) * Sin(t * PI);
            Vector3 last = outlet;
            Vector3 edge = across * width * .49f;
            for (int segment = 1; segment <= 4; segment++)
            {
                float t = reach * segment / 4f;
                Vector3 next = Position(t);
                Vector3 wing = across * width * (segment == 4 ? .11f : Lerp(1f, .40f, t));
                Quad(behind, last - edge, last + edge, next + wing, next - wing, colors.Dark, alpha * .82f);
                Quad(behind, last - edge * .62f, last + edge * .28f, next + wing * .60f, next - wing * .27f,
                    colors.Mid, alpha * .88f);
                Quad(behind, last + edge * .30f, last + edge * .80f, next + wing * .71f, next - wing * .05f,
                    segment % 2 == 0 ? colors.Bright : colors.Mid, alpha * .88f);
                if (segment < 3)
                    Line(behind, last + edge * .57f, next + wing * .65f, .055f, colors.Core, alpha * .79f);
                last = next;
                edge = wing;
            }
            float mote = Repeat(age * 1.91f + grain, 1f) * reach;
            Spark(behind, Position(mote) + across * width, .070f + .045f * grain, colors.Core, alpha);
        }
    }

    /// <summary>同一个状态触点按材质合拢、落印或展开衣褶。</summary>
    private static void ShapesOnActor(PixelWorldCanvas ground, PixelWorldCanvas air, Vector3 point, Vector2 direction,
        ArtifactAreaLook look, ArtPalette colors, float phase, float alpha)
    {
        float close = SmoothStep(0f, 1f, phase * 2f);
        float spread = Lerp(1.12f, .49f, close);
        switch (look)
        {
            case ArtifactAreaLook.Mirror:
                for (int sign = -1; sign <= 1; sign += 2)
                    Lens(air, point + new Vector3(sign * spread, 0f, .84f),
                        new Vector2(Lerp(.56f, .34f, close), .87f), new Vector2(sign * -.26f, .965f), colors, alpha, 1f - phase);
                break;
            case ArtifactAreaLook.Seal:
                Stamp(ground, point, .96f, colors, alpha);
                Stamp(air, point + Vector3.forward * Lerp(1.46f, .32f, close), .53f, colors, alpha * .86f);
                break;
            case ArtifactAreaLook.Rampart:
            case ArtifactAreaLook.Shadow:
                for (int sign = -1; sign <= 1; sign += 2)
                    StoneBlock(air, point + Vector3.right * (sign * spread), Vector2.right, Vector2.up, .33f,
                        .36f + close * .84f, colors, alpha * .84f);
                break;
            case ArtifactAreaLook.Canopy:
                Roof(air, point + Vector3.forward * .52f, Vector2.right, Vector2.up, 1.15f, .32f + .69f * close, colors, alpha);
                break;
            case ArtifactAreaLook.Veil: PaintVeil(air, point, phase, alpha, colors); break;
            case ArtifactAreaLook.Banner:
                Drapery(air, point + Vector3.forward * 1.42f, direction, 1.33f, .78f, phase * 7f, colors, alpha);
                break;
            default:
                Mist(air, point + Vector3.forward * .72f, Vector3.forward, 1.10f, spread, phase * 2.6f, colors, alpha);
                break;
        }
    }

    /// <summary>连珠按每笔实际爆点翻出彩色晶片，再落回暗色的尘面。</summary>
    private static void PearlBurst(PixelWorldCanvas ground, PixelWorldCanvas air, Vector3 point, float radius,
        ArtPalette colors, float phase, long seed)
    {
        float fade = Pow(1f - phase, .7f);
        float distance = PixelMotion.EaseOut(phase);
        Mist(ground, point, Vector3.right, radius * .92f, radius * .77f, phase * 3f, colors, .72f * fade);
        for (int index = 0; index < 12; index++)
        {
            float grain = PixelMotion.Noise((int)seed, index * 11 + 23);
            Vector2 axis = Polar(index * 2.399963f + grain * .74f, 1f);
            float size = Lerp(.23f, .61f, grain) * fade;
            Vector3 root = point + (Vector3)axis * (radius * (.23f + (.46f + grain * .22f) * distance));
            root.z += Sin(phase * PI) * (.26f + .96f * grain);
            Lens(air, root, new Vector2(.53f * size, size), axis, colors, fade * .91f, 1f - phase);
        }
        Spark(air, point + Vector3.forward * .33f, .57f * fade, colors.Bright, fade);
        Spark(air, point + Vector3.forward * .41f, .29f * fade, colors.Core, fade);
    }

    /// <summary>分束的流光逐段沿两端移动，强度取真实数额。</summary>
    private static void Stream(PixelWorldCanvas air, Vector3 from, Vector3 to, float phase, ArtPalette colors, float amount)
    {
        float weak = Clamp(.62f + .10f * Sqrt(Max(0f, amount)), .62f, 1f);
        float fade = 1f - phase;
        for (int index = 0; index < 5; index++)
        {
            float t = Clamp01(phase * 1.43f - index * .108f);
            if (t <= 0f) continue;
            Vector3 tip = Vector3.Lerp(from, to, t) + Vector3.forward * (Sin(t * PI) * (.29f + index * .12f));
            float prev = Max(0f, t - .135f);
            Vector3 tail = Vector3.Lerp(from, to, prev) + Vector3.forward * (Sin(prev * PI) * (.29f + index * .12f));
            Line(air, tail, tip, .08f * weak, colors.Bright, weak * fade);
            Spark(air, tip, .11f * weak, colors.Core, weak * fade);
        }
        Spark(air, to, .16f * weak, colors.Bright, weak * fade * SmoothStep(0f, 1f, phase * 2f));
    }

    private static void Particles(PixelWorldCanvas air, Vector3 origin, ArtPalette colors, long seed,
        float phase, int count, float reach, Vector3 drift)
    {
        float travel = PixelMotion.EaseOut(phase);
        for (int index = 0; index < count; index++)
        {
            float random = PixelMotion.Noise(unchecked((int)seed), index * 17 + 3);
            Vector3 point = origin + (Vector3)Polar(index * 2.4f + random, reach * (.32f + .54f * random) * travel);
            point += drift * travel + Vector3.forward * (Sin(phase * PI) * (.1f + .44f * random));
            Spark(air, point, .055f + .088f * (1f - phase) * random,
                index % 3 == 0 ? colors.Core : colors.Bright, (1f - phase) * (.50f + .48f * random));
        }
    }
}
