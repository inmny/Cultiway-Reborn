using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>只在触地一刻生效的落区。预兆、卷入、余浪共用落脚半径，不因画面拔高吃掉更大的地盘。</summary>
internal sealed class BasinShape(float radius, float ebb, InkPattern draw, Pigment ink) : SpellShape
{
    public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, radius);

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Trace(frame, brush, -1);
    public override void Draw(in SpellFrame frame, ISpellBrush brush) => Trace(frame, brush, 0);

    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if (result.Kind == SpellEventKind.Ground) Trace(frame, brush, 1);
    }

    /// <summary>余势从已确认的那一拍开始。离地失效或越界时不在地上补一轮。</summary>
    private void Trace(in SpellFrame frame, ISpellBrush brush, int phase)
    {
        if (brush is not WorldSpellBrush layer) return;
        float reach = radius * WorldSpellEffects.GroundScale(frame.ContactSize);
        float strength = phase < 0 ? Brushwork.Wind(frame.Progress, frame.Tension) : 1;
        var pose = new InkPose(InkPose.Project(frame.Position), frame.Forward, frame.Side, frame.Age,
            phase == 0 ? frame.Progress : 0, reach, frame.Seed, new(frame.Size.z, frame.DetailScale),
            ground: frame.Position.y, contents: phase, working: strength, tension: frame.Tension);
        float sight = reach + 3;
        if (phase > 0) layer.After(draw, pose, ink, ebb, sight, layer.FeedbackAge);
        else layer.Paint(draw, pose, ink, sight);
    }
}
