using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellBrush
{
    private PixelWorldCanvas fieldSheet;

    /// <summary>共享阵纹的画稿单位，按当前法体的像素密度发布。随本场画笔回收。</summary>
    internal PixelWorldCanvas FieldSheet
    {
        get
        {
            if (fieldSheet != null) return fieldSheet;
            Rect area = ArtifactCombatDrawing.Sheet;
            fieldSheet = new PixelWorldCanvas(root, "术式 · 场域", RenderSortingLayerNames.EffectsTop_5,
                10, CeilToInt(area.width * Density), CeilToInt(area.height * Density), Density);
            fieldSheet.Place(area.center, false);
            return fieldSheet;
        }
    }
}

internal sealed partial class SpellSourceRuntime
{
    /// <summary>按本次落点和实际受术点收拢同材质的光流。空放没有生效画面。</summary>
    internal static void DrawOperation(WorldSpellBrush world, in SpellFrame frame, FieldPulse pulse, string material)
    {
        var sheet = world.FieldSheet;
        var ink = Palette(material);
        var point = Pixel(pulse.Contact);
        float t = Clamp01(frame.Progress);
        float fade = Sin(PI * t);
        for (int i = 0; i < 6; i++)
        {
            var dir = Radial(i * PI / 3 + t * 1.7f);
            var head = point + dir * (2 + 15 * (1 - t) * frame.DetailScale);
            sheet.Bar(head, head + dir * 5, 2, ink.Ridge, fade);
            sheet.Box(head.x, head.y, 2, 2, ink.Flash, fade);
        }
        if (((Vector2)frame.Position - (Vector2)pulse.Contact).sqrMagnitude > .04f)
            DrawStream(sheet, Pixel(frame.Position), point, ink, frame.Age);
    }

    /// <summary>光流只从这一拍实际扣到净灵的地格发出。</summary>
    internal static void DrawIntake(WorldSpellBrush world, in SpellFrame frame, FieldPulse pulse)
    {
        var sheet = world.FieldSheet;
        float age = frame.Age - pulse.Age;
        var centre = pulse.Points[0];
        float fade = 1 - SmoothStep(0, 1, InverseLerp(.78f, 1, frame.Progress));
        for (int i = 1; i < pulse.Points.Length; i++)
        {
            if ((pulse.Mask & 1 << i) == 0) continue;
            var foot = pulse.Points[i];
            DrawLane(sheet, sheet, foot, centre, i, age, frame.Age);
            DrawStream(sheet, Pixel(foot), Pixel(centre), Palette(SpellV4Decorations.Wood), age);
        }
        DrawIntakeCore(sheet, centre, 2.4f, fade, frame.Age);
    }

    /// <summary>画面范围从本次承伤的碰撞面读出。</summary>
    internal static void DrawScreen(WorldSpellBrush world, in SpellFrame frame, SpellVolume volume, FieldPulse pulse)
    {
        var sheet = world.FieldSheet;
        Vector2 half = frame.Side * volume.Half.x;
        var a = (Vector2)frame.Position - half;
        var b = (Vector2)frame.Position + half;
        float shock = pulse == null ? 0 : Clamp01(1 - (frame.Age - pulse.Age) * 2);
        float at = pulse == null ? .5f : Clamp01(Vector2.Dot((Vector2)pulse.Contact - a, b - a) / (b - a).sqrMagnitude);
        float fade = 1 - SmoothStep(0, 1, InverseLerp(.91f, 1, frame.Progress));
        DrawPane(sheet, sheet, a, b, volume.Half.z * 2, fade, at, shock, 0, frame.Age);
        DrawEdge(sheet, Pixel(a), Pixel(b), Pixel(frame.Position - (Vector3)frame.Forward),
            Palette(SpellV4Decorations.Water), fade, true, shock, frame.Age);
    }

    /// <summary>没有实物阵旗时，按本次施放提供的五个供力点画相生和归一。</summary>
    internal static void DrawConfluence(WorldSpellBrush world, in SpellFrame frame, FieldPulse pulse)
    {
        var sheet = world.FieldSheet;
        if (!pulse.Fired)
            DrawWeave(sheet, sheet, pulse.Focus, pulse.Points, SpellConfluence.Cycle, pulse.Count,
                frame.Aim, pulse.Start, pulse.End, 5, frame.Age, frame.Age);
        else DrawRay(sheet, sheet, pulse.Points, SpellConfluence.Cycle, pulse.Count, pulse.Start, pulse.End,
            pulse.Focus.Width, (frame.Age - pulse.Age) / 1.36f);
    }
}
