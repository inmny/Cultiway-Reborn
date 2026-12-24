using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>可离身的金行剑光。每一刃只提供自己的接触轮廓、伤害和画稿。</summary>
internal sealed class SpiritBladeV4 : SpellShape, ISpellShadowArt, IWorldSpellDirectionalFollow, ISpellPenetratingProjectile, IFlightRemnant, IRadialLanding
{
    public float Radius => .95f;

    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked | SpellEventKind.Arrived;
    /// <summary>从身前凝剑，指向地面上方的受击位置。</summary>
    internal static SpellRecipe Recipe { get; } = new(new SpiritBladeV4())
    {
        Gesture = SpellGesture.Blade,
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
        Paint(frame, brush, frame.Progress, false);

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
        float thickness = scale * frame.Size.x;
        if (brush is WorldSpellBrush world)
        {
            world.Shade.ShadowEdge(hilt - axis * .34f, tip, .32f * thickness, scale, blade: true);
            if (!flying && frame.Behind) brush = world.BehindActors;
        }
        if (flying)
        {
            var wake = Vector3.ClampMagnitude(frame.Velocity * .18f, 3.8f);
            for (int i = 4; i > 0; i--)
            {
                var end = hilt - wake * (i * .25f);
                brush.Line(end, end + wake * .26f, (.28f - .045f * i) * thickness, "#56cbe7", .68f - .14f * i);
                brush.Line(end, end + wake * .26f, .066f * thickness, "#edfff7", .9f - .2f * i);
            }
        }
        if (thickness > 1.2f)
        {
            // 锋尖逐渐收窄，保留暗脊与两侧刃面。护手、握柄和收势使用同一局部坐标。
            brush.Line(hilt - axis * .34f, hilt, .079f * thickness, "#34253a");
            brush.Line(hilt - axis * .31f, hilt, .044f * thickness, "#a56743");
            for (int i = 0; i < 5; i++)
            {
                Vector3 grip = hilt - axis * (.05f + .052f * i);
                brush.Line(grip - across * .045f, grip + across * .045f, .019f * thickness, "#ffce7a");
            }
            for (int i = 0; i < 14; i++)
            {
                float from = i / 14f, to = (i + 1f) / 14f;
                Vector3 a = Vector3.Lerp(hilt, tip, from), b = Vector3.Lerp(hilt, tip, to);
                float width = thickness * Mathf.Min(1f, (1f - from) * 3.5f);
                brush.Line(a, b, .237f * width, "#182944");
                brush.Line(a, b, .19f * width, "#3477a1");
                Vector3 offset = across * (.042f * width / thickness);
                brush.Line(a + offset, b + offset, .089f * width, "#b9ffff");
                brush.Line(a - offset, b - offset, .055f * width, "#66cbdd");
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 wing = hilt + across * (.21f * sign) + axis * .03f;
                Vector3 hook = wing + across * (.07f * sign) + axis * .11f;
                brush.Line(hilt, wing, .112f * thickness, "#4a2f2c");
                brush.Line(wing, hook, .072f * thickness, "#6b4232");
                brush.Line(hilt, wing, .065f * thickness, "#e89843");
                brush.Line(wing, hook, .04f * thickness, "#ffdc7b");
            }
            brush.Disc(hilt, Vector2.one * (.104f * thickness), "#ffdf91");
            brush.Disc(hilt, Vector2.one * (.064f * thickness), "#155279");
            brush.Disc(hilt, Vector2.one * (.032f * thickness), "#afffff");
            return;
        }
        brush.Line(hilt, tip - axis * .25f, .42f * thickness, "#6dd6f9", .37f);
        brush.Line(hilt - axis * .34f, tip - axis * .14f, .23f * thickness, "#233452");
        brush.Line(hilt, tip - axis * .12f, .16f * thickness, "#77dae3");
        brush.Line(hilt + across * .035f, tip, .09f * thickness, "#ffffef");
        brush.Line(hilt - across * .27f, hilt + across * .27f, .13f * thickness, "#703f28");
        brush.Line(hilt - across * .23f, hilt + across * .23f, .08f * thickness, "#ffd778");
        brush.Disc(hilt - axis * .32f, Vector2.one * (.08f * thickness), "#ffe8aa");
        brush.Disc(hilt, Vector2.one * (.07f * thickness), "#ffffff");
    }
}
