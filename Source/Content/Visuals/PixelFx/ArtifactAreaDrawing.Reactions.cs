using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtifactAreaDrawing
{
    /// <summary>用实色折面画出挂点传出的材料包。较亮的头部沿路线移动，尾部逐段剥落。</summary>
    private static void PaintPacket(PixelWorldCanvas air, Vector3 from, Vector3 to, float phase, float width,
        float height, ArtPalette colors, float opacity)
    {
        Vector2 delta = new(to.x - from.x, to.y + to.z - from.y - from.z);
        Vector3 side = Vector2.Perpendicular(delta.normalized) * width;
        if (delta.sqrMagnitude < .02f) return;
        float head = Lerp(.22f, 1f, PixelMotion.EaseOut(Clamp01(phase * 1.7f)));
        Vector3 At(float t) => Vector3.Lerp(from, to, t) + Vector3.forward * (height * Sin(t * PI));
        float tail = Max(0f, head - Lerp(.56f, .22f, phase));
        Vector3 start = At(tail), mid = At(Lerp(tail, head, .63f)), end = At(head);
        Quad(air, start, mid + side * .84f, end, mid - side, colors.Dark, opacity);
        Triangle(air, start, mid + side * .63f, end, colors.Mid, opacity);
        Triangle(air, mid - side * .46f, mid + side * .38f, end, colors.Bright, opacity);
        Line(air, mid + side * .12f, Vector3.Lerp(mid, end, .88f), .065f, colors.Core, opacity);
        Spark(air, end, width * .33f, colors.Core, opacity);
        for (int index = 0; index < 3; index++)
        {
            float t = Max(0f, tail - (.045f + phase * .085f) * (index + 1));
            Spark(air, At(t) + side * (index % 2 == 0 ? .49f : -.63f), width * (.23f - index * .042f),
                index == 0 ? colors.Bright : colors.Mid, opacity * (.84f - .15f * index));
        }
    }

    /// <summary>盾的消耗量、剩余和回充来自同一个真实护盾池。布与珠共用触点，采用各自材料。</summary>
    private static void PaintGuard(PixelWorldCanvas behind, PixelWorldCanvas front, in Flash flash, float phase)
    {
        var colors = flash.Palette;
        Vector3 point = flash.Result.Point;
        float fade = Pow(1f - phase, .64f);
        bool fabric = flash.Look == ArtifactAreaLook.Veil;
        if (flash.Mark == ArtifactResultMark.GuardRecovered)
        {
            float size = Clamp(.32f + Sqrt(flash.Result.Amount) * .18f, .40f, .85f);
            Vector3 rise = point + Vector3.forward * (1.15f * PixelMotion.EaseOut(phase));
            if (fabric) Drapery(behind, rise, new Vector2(.94f, -.34f), size * 1.45f, size, phase * 8f, colors, fade);
            else Lens(behind, rise, new Vector2(size * .42f, size * .68f), Vector2.up, colors, fade, 1f - phase);
            PaintPacket(behind, point, flash.Outlet, phase, size * .27f, .33f, colors, fade);
            return;
        }
        float power = Clamp(.43f + Sqrt(flash.Result.Amount) * .095f, .48f, 1.12f);
        bool broken = flash.Mark == ArtifactResultMark.GuardBroken;
        Vector2 toward = flash.Result.DirectionOr(Vector2.right);
        Vector2 edge = Vector2.Perpendicular(toward);
        Vector3 sleeve = toward.x >= 0f ? flash.Outlet : flash.ReverseOutlet;
        PaintPacket(behind, sleeve, point, phase, power * .37f, .23f, colors, fade);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 fold = point + (Vector3)edge * (sign * power * phase * (broken ? 1.44f : .64f));
            fold.z += broken ? .42f * Sin(phase * PI) : .29f * fade;
            if (fabric)
                Drapery(behind, fold, (new Vector2(sign * .82f, -.57f) - toward * .36f).normalized,
                    power * (broken ? 1.15f : 1.52f) * fade, power * (1.06f - .62f * phase),
                    phase * 9f + sign, colors, fade * .90f);
            else
                Lens(behind, fold, new Vector2(.45f, .61f) * (power * fade),
                    new Vector2(sign * (.32f + phase * .44f), .87f).normalized, colors, fade, fade);
        }
        Particles(front, point, colors, flash.Seed, phase, broken ? 13 : 7, power * (broken ? 1.9f : .78f),
            (Vector3)edge * (broken ? .73f : .32f));
    }
}
