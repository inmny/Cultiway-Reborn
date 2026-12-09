using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>把这次接触已发生的状态、资源变化和实际方向交给共用画法。</summary>
internal readonly struct ArtifactResultWriter(ArtifactAreaDrawing.Beat beat, Vector3 point, long target,
    Vector2 direction)
{
    /// <summary>只有实际施加或刷新才绘制确认结果。</summary>
    internal void Status(bool applied, ArtifactResultMark mark)
    {
        if (applied) Report(SpellEventKind.StatusApplied, 1f, mark);
    }

    /// <summary>用共享状态入口结算。带属性覆盖的状态同样按返回的实例确认。</summary>
    internal bool Status(Actor source, Actor recipient, StatusEffectAsset state, float seconds) =>
        CombatStatusEffects.TryApplyStatus(recipient, state, seconds, source);

    internal bool Status(Actor source, Actor recipient, StatusEffectAsset state, float seconds, string stat, float value) =>
        !CombatStatusEffects.ApplyStatusWithStat(recipient, state, seconds, stat, value, source).IsNull;

    /// <summary>记录这次接触的实际数值。可指定被改变的人物、实际终点和转移起点。</summary>
    internal void Report(SpellEventKind kind, float value, ArtifactResultMark mark = ArtifactResultMark.Ordinary,
        Vector3? at = null, Vector3? from = null, long? recipient = null)
    {
        if (value <= 0f || beat == null) return;
        beat.Report(new SpellEvent(kind, at ?? point, recipient ?? target, value, direction, from: from), mark);
    }

    /// <summary>人物当前脉络中心，给离地资源和状态表现取点。</summary>
    internal static Vector3 Body(Actor actor) => SpatialActorPose.Foot(actor) + Vector3.forward * (SpatialActorPose.Height(actor) * .47f);
}
