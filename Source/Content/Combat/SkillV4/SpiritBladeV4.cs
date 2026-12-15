using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>可离身的金行剑光。每一刃只提供自己的接触轮廓、伤害和画稿。</summary>
internal sealed class SpiritBladeV4 : SpellShape, IWorldSpellDirectionalFollow, ISpellPenetratingProjectile, IFlightRemnant, IRadialLanding
{
    public float Radius => .95f;

    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked | SpellEventKind.Arrived;
    /// <summary>从身前凝剑，指向地面上方的受击位置。</summary>
    internal static SpellRecipe Recipe { get; } = new(new SpiritBladeV4())
    {
        Origin = SpellOrigins.AboveSource(1.1f), Windup = .22f, Duration = .62f,
        Trajectory = SpellTrajectories.ToAim(.62f), Contact = new ContactRule(Stops, Stops, force: 3f),
        ContactEvents =
        [
            new(SpellEventKind.Expired | SpellEventKind.Arrived, WorldSpellEffects.LandProjectile,
                SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, WorldSpellEffects.RadialImpact, emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(16f, ElementComposition.Static.Iron, scaleWithShape: true)]
    };

    /// <inheritdoc />
    public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position,
        Vector3.Scale(new Vector3(.12f, .87f, .19f), frame.Size), frame.Forward, false);

    /// <inheritdoc />
    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
        Paint(frame, frame.Behind && brush is WorldSpellBrush world ? world.BehindActors : brush, frame.Progress, false);

    /// <inheritdoc />
    public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, 1f, true);

    /// <summary>余光沿原刃脊收拢，剑柄先抬起，再从护手向剑尖消散。</summary>
    void IFlightRemnant.DrawRemnant(ISpellBrush brush, Vector3 point, Vector2 forward, Vector3 size, float remaining)
    {
        var frame = new SpellFrame(point, forward, size, 0f, 1f, 0);
        Paint(frame, brush, remaining, false, 1f - remaining);
    }

    /// <summary>轮廓随实际刃面转动，拖尾取真实速度，刃脊和护手压在尾迹前。</summary>
    private static void Paint(in SpellFrame frame, ISpellBrush brush, float scale, bool flying, float collapse = 0f)
    {
        if (scale < .03f) return;
        var axis = (Vector3)frame.Forward * (frame.Size.y * scale);
        axis.z -= collapse * scale * frame.Size.y;
        var across = (Vector3)frame.Side * (frame.Size.x * scale);
        var hilt = frame.Position - axis * .58f;
        var tip = frame.Position + axis * .87f;
        if (collapse > 0f) tip.z = Mathf.Max(0f, tip.z);
        if (flying)
        {
            var wake = Vector3.ClampMagnitude(frame.Velocity * .18f, 3.8f);
            for (int i = 4; i > 0; i--)
            {
                var end = hilt - wake * (i * .25f);
                brush.Line(end, end + wake * .26f, .28f - .045f * i, "#56cbe7", .68f - .14f * i);
                brush.Line(end, end + wake * .26f, .066f, "#edfff7", .9f - .2f * i);
            }
        }
        brush.Line(hilt, tip - axis * .25f, .42f * scale, "#6dd6f9", .37f);
        brush.Line(hilt - axis * .34f, tip - axis * .14f, .23f * scale, "#233452");
        brush.Line(hilt, tip - axis * .12f, .16f * scale, "#77dae3");
        brush.Line(hilt + across * .035f, tip, .09f * scale, "#ffffef");
        brush.Line(hilt - across * .27f, hilt + across * .27f, .13f * scale, "#703f28");
        brush.Line(hilt - across * .23f, hilt + across * .23f, .08f * scale, "#ffd778");
        brush.Disc(hilt - axis * .32f, Vector2.one * (.08f * scale), "#ffe8aa");
        brush.Disc(hilt, Vector2.one * (.07f * scale), "#ffffff");
    }
}
