using System;
using Cultiway.Core.Combat;
using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>把这次接触已发生的状态、资源变化和实际方向交给共用画法。</summary>
internal readonly struct ArtifactResultWriter(ArtifactAreaDrawing.Beat beat, Vector3 point, long target,
    Vector2 direction, Action<SpellEvent, Vector2> submit)
{
    /// <summary>把同一份实际状态结果交给画面和接续。</summary>
    internal void Status(StatusReceipt receipt, ArtifactResultMark mark)
    {
        if (!receipt.Changed) return;
        var result = receipt.ToSpellResult(point, direction);
        beat?.Report(result, mark);
        submit?.Invoke(result, direction);
    }

    /// <summary>结算状态后直接交接，返回实际结果供同一作用继续使用。</summary>
    internal void Status(Actor source, Actor recipient, StatusEffectAsset state, float seconds, ArtifactResultMark mark,
        string stat = null, float value = 0f) =>
        Status(CombatStatusEffects.ApplyStatusResult(recipient, state, seconds, source, stat, value), mark);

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
