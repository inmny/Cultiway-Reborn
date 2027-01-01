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
    private PixelWorldCanvas fieldSheet, fieldFloor;

    /// <summary>法术与驻阵共用相同的坐标、像素密度和前后画层。只为实际需要的层创建画布。</summary>
    internal PixelWorldCanvas FieldSheet => fieldSheet ??= FieldCanvas(false);
    internal PixelWorldCanvas FieldFloor => fieldFloor ??= FieldCanvas(true);

    private PixelWorldCanvas FieldCanvas(bool rear)
    {
        Rect area = ArtifactCombatDrawing.Sheet;
        var layer = new PixelWorldCanvas(root, rear ? "术式 · 地纹" : "术式 · 场域",
            rear ? RenderSortingLayerNames.Objects_4 : RenderSortingLayerNames.EffectsTop_5,
            rear ? -90 : 10, CeilToInt(area.width * Density), CeilToInt(area.height * Density), Density);
        layer.Place(area.center, false);
        return layer;
    }
}

internal sealed partial class SpellSourceRuntime
{
    /// <summary>按本次落点和实际受术点收拢同材质的光流。空放没有生效画面。</summary>
    internal static void DrawOperation(WorldSpellBrush world, in SpellFrame frame, FieldPulse pulse, string material, InkPattern feedback)
    {
        var sheet = world.FieldSheet;
        var ink = Palette(material);
        var point = Pixel(pulse.Contact);
        var skin = SpellSkin.For(material);
        var pose = new InkPose(InkPose.Project(pulse.Contact), Vector2.right * .65f, Vector2.up * .46f,
            frame.Age, Sin(PI * Clamp01(frame.Progress)), frame.DetailScale, world.Seed + frame.Seed);
        var impact = new InkPose(pose.At, pose.X, pose.Y, pose.Time, frame.Progress,
            Min(frame.DetailScale, 1.6f), pose.Seed, ground:pulse.Contact.y);
        world.Paint(feedback, impact, skin.Color, 2f);
        world.Paint(skin.Texture, pose, skin.Color, decoration: true);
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

    /// <summary>没有实物阵旗时，按本次施放提供的五个供力点画相生和归一。</summary>
    internal static void DrawConfluence(WorldSpellBrush world, in SpellFrame frame, FieldPulse pulse)
    {
        var sheet = world.FieldSheet;
        if (!pulse.Fired)
            DrawWeave(world.FieldFloor, sheet, pulse.Focus, pulse.Points, SpellConfluence.Cycle, pulse.Count,
                frame.Aim, pulse.Start, pulse.End, 5, frame.Age, frame.Age);
        else DrawRay(world.FieldFloor, sheet, pulse.Points, SpellConfluence.Cycle, pulse.Count, pulse.Start, pulse.End,
            pulse.Focus.Width, (frame.Age - pulse.Age) / 1.36f);
    }
}
