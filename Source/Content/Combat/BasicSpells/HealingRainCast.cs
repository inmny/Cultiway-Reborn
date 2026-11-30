using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在固定的小圈落一阵短雨，只在落地时为圈内友方恢复一次生命。</summary>
/// <param name="order">正式入口确认的阵营和任务边界。</param>
/// <param name="widthScale">按阵位确定的实际雨区大小。</param>
/// <param name="sharedTargets">整阵已经实际恢复过的人物。</param>
/// <param name="recoveryScale">当前阵位的回血倍率。</param>
/// <param name="appearance">当前阵位的巨相高度与成形速度。</param>
internal sealed partial class HealingRainCast(ActiveAbilityTarget order, float widthScale = 1f,
    SpellPatternTargets sharedTargets = null, float recoveryScale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HealingRain", "skills/healing_light",
        Cost, Range, Radius,
        target => new HealingRainCast(target), ActiveAbilityTargetMode.Point)
    {
        Role = BasicSpellRole.Support,
        Pattern = new BasicSpellPattern("#81d4bf")
        {
            Scale = true,
            Power = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            TransferReach = Range,
            CanTransfer = CanCentreOnAlly,
            Release = 0f,
            Effect = WindupTime,
            Results = [SpellResultKind.Healed],
            Create = (_, aim, part, look, targets) => new HealingRainCast(aim, part.Slot.Scale,
                targets, aim.RuntimeData.ResolveEffectScale(), look)
        }
    };

    /// <summary>供公共入口登记和实录识别的编号。</summary>
    internal const string AbilityId = "basic.healing_rain";

    /// <summary>受理时消耗的灵力、瞄准射程和落雨半径。</summary>
    internal const float Cost = 6f, Range = 5f, Radius = 1.8f;

    /// <summary>从起手到结算的时间，以及结算后雨丝散开和画面结束的时间。</summary>
    internal const float WindupTime = .30f;
    private const float RecoverAfter = .14f;
    internal const float FinishAfter = .34f;

    /// <summary>单次恢复占生命上限的比例。</summary>
    internal const float HealRatio = .07f;

    /// <summary>本次固定的地面落点。</summary>
    private Vector2 centre;

    /// <summary>由出手位置指向雨区，给确认恢复后的浅渠定方向。</summary>
    private Vector2 rainDirection;

    /// <summary>经过的时间、实际结算时间，以及是否已进入收尾。</summary>
    private float time, settledAt = -1f;
    private bool recovering;
    private float EffectRadius => Radius * widthScale;
    private float WidthScale => widthScale;

    /// <summary>有显式外观倍率的阵位进入独立的云幕画法。</summary>
    private bool IsGrand => appearance.Target > 1f;

    /// <summary>锁定正式入口提供的选点，先亮出本次的雨区。</summary>
    /// <param name="input">受理时确认的世界坐标。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        rainDirection = (centre - (Vector2)Source.current_position).normalized;
        if (IsGrand) CreateGrandDrawing();
        else CreateDrawing();
        Report("润雨起手", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: EffectRadius);
        DrawRain(-WindupTime);
    }

    /// <summary>先检查落点，到时结算一次，随后只推进画面直到收尽。</summary>
    /// <param name="elapsed">从开始施法到当前帧的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;

        if (settledAt < 0f)
        {
            if (order.WorldScope is { } scope && (!scope.IsValid() ||
                Map.GetTileSimple(Mathf.FloorToInt(centre.x), Mathf.FloorToInt(centre.y)) is not { } tile ||
                !scope.Allows(AbilityId, tile)))
            {
                Cancel();
                return;
            }

            if (time >= WindupTime)
            {
                settledAt = time;
                Settle();
            }
        }

        float age = time - (settledAt < 0f ? WindupTime : settledAt);
        if (!recovering && age >= RecoverAfter)
        {
            recovering = true;
            Report("润雨收尾", centre, time, Vector2.zero, kind: EffectEventKind.Recovering);
        }
        if (age >= (IsGrand ? GrandFinishAfter : FinishAfter))
        {
            Report("润雨收尽", centre, time, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        DrawRain(age);
    }

    /// <summary>按实际结算时间推进原术或云幕画法。</summary>
    /// <param name="age">从实际落地时点算起的秒数。</param>
    private void DrawRain(float age)
    {
        if (IsGrand) DrawGrand(age);
        else Draw(age);
    }

    /// <summary>按结算这一刻的坐标与原版关系采集角色，再逐个调用回春的生命读写。</summary>
    private void Settle()
    {
        Report("润雨落地", centre, time, Vector2.zero, kind: EffectEventKind.Active, strength: EffectRadius);
        var recipients = new HashSet<Actor>();
        if (CanReceive(Source)) recipients.Add(Source);
        CombatTargeting.ForEachActor(Source, centre, EffectRadius, CombatTargeting.TargetDisposition.Any, actor =>
        {
            if (CanReceive(actor)) recipients.Add(actor);
        });

        bool healed = false;
        foreach (Actor actor in recipients)
        {
            var before = SpringHealCast.ReadLife(actor);
            float requested = Mathf.Min(before.Maximum * HealRatio * recoveryScale, before.Maximum - before.Current);
            if (requested <= 0f) continue;

            Vector3 foot = SpatialActorPose.Foot(actor);
            CombatResourceEffects.RestoreHealth(actor, requested);
            float restored = SpringHealCast.ReadLife(actor).Current - before.Current;
            if (restored <= 0f) continue;

            sharedTargets?.Mark(actor.id);
            healed = true;
            MarkRecovery(foot);
            Report("润雨实际恢复", foot, time, Vector2.zero, actor.id, kind: EffectEventKind.WorldResult,
                strength: restored, height: foot.z);
            ReportResult(SpellResultKind.Healed, foot, rainDirection, actor.id, restored, height: foot.z);
        }
        if (!healed)
            Report("润雨空落", centre, time, Vector2.zero, kind: EffectEventKind.WorldResult);
    }

    /// <summary>检查受术者当前是否在圆内、存活、友好且允许在脚下地块恢复。</summary>
    /// <param name="actor">本次落点附近的候选角色。</param>
    private bool CanReceive(Actor actor) =>
        actor.data != null && actor.isAlive() &&
        sharedTargets?.CanAffect(actor.id) != false &&
        (actor.current_position - centre).sqrMagnitude <= EffectRadius * EffectRadius &&
        SkillTargetRelationResolver.IsFriendly(Source, actor, order.AttackKingdom) &&
        (order.WorldScope == null ||
            actor.current_tile is { } tile && order.WorldScope.Allows(AbilityId, tile));

    /// <summary>选人词条只在伤员开拍时仍能作为合法落点，才把普通雨圈放到其脚下。</summary>
    /// <param name="source">画出雨区的施术者。</param>
    /// <param name="ally">阵位预选或临场核对的友军。</param>
    /// <param name="aim">本次施放使用的阵营和世界许可。</param>
    private static bool CanCentreOnAlly(Actor source, Actor ally, ActiveAbilityTarget aim)
    {
        if (ally == source || ally?.data == null || !ally.isAlive() ||
            ((Vector2)ally.current_position - (Vector2)source.current_position).sqrMagnitude > Range * Range ||
            !SkillTargetRelationResolver.IsFriendly(source, ally, aim.AttackKingdom) ||
            ally.current_tile is not { } tile || aim.WorldScope?.IsValid() == false ||
            aim.WorldScope?.Allows(AbilityId, tile) == false)
            return false;

        var life = SpringHealCast.ReadLife(ally);
        return life.Current < life.Maximum;
    }

    /// <summary>记录提前中止的时点，画层随本次施法回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive)
            Report("润雨中止", centre, time, Vector2.zero, kind: EffectEventKind.Interrupted);
    }
}
