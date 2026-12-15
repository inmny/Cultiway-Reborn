using Cultiway.Core.Combat;
using System;
using Cultiway.Content.Combat;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>让法宝的一次圆面作用共用实际范围、可见形体和接触时刻。</summary>
internal static class ArtifactAreaConstruction
{
    /// <summary>原入口负责费用。一次性区域按整面结算，有传播波前的区域按真实触点结算。</summary>
    /// <param name="context">原法宝、主人和实际施法载体。</param>
    /// <param name="asset">原能力编号、名称和出手渠道。</param>
    /// <param name="target">原入口的此次调用资料。</param>
    /// <param name="origin">本次出手方式。</param>
    /// <param name="center">原先取敌的实际世界位置。</param>
    /// <param name="radius">这一击的原作用半径。</param>
    /// <param name="duration">本击的原持续时间。</param>
    /// <param name="contact">已冻结的接触结果参数。</param>
    /// <param name="form">完整作用面的显示与接触形体。</param>
    /// <param name="element">原伤害元素。</param><param name="damage">原伤害量。</param>
    /// <param name="matter">形体使用的已登记材料。</param><param name="strike">扩张到完整半径的时间。</param>
    /// <param name="selectedTargetOnly">圆面随已确认的目标移动，只接触这一人。</param>
    /// <param name="spin">圆面每秒绕中心旋转的角度。</param>
    /// <param name="commitEffect">共同施放确认受理时提交原来源的一次性消耗。</param>
    /// <param name="dissolve">这道圆面的实际退场时间，短间隔的连珠可在下一击前完整淡去。</param>
    /// <param name="drawing">接管原版器身与地面表现的画法。</param>
    internal static bool Start(ArtifactAbilityExecutionContext context, ArtifactAbilityAsset asset,
        in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin, Vector2 center, float radius, float duration,
        ArtifactAreaContact contact, string form, ElementComposition element, float damage = 0f,
        string matter = "spirit", float strike = .16f, bool selectedTargetOnly = false, float spin = 0f,
        Func<bool> commitEffect = null, float dissolve = .25f, ArtifactCombatDrawing.Motion drawing = null,
        string visualInstance = null, bool sustainVisual = false)
    {
        var area = ArtifactAreaDrawing.Prepare(context, asset, visualInstance, center, radius, sustainVisual, selectedTargetOnly, element);
        ArtifactAreaDrawing.Beat beat = area == null ? null : new(area, center, radius);
        var waves = contact.Waves;
        var reach = waves?.Fronts[0];
        float life = reach == null ? Mathf.Max(duration, strike + dissolve + .06f) :
            ArtifactAreaSector.Lifetime(radius, reach.Drawing.Material, duration);
        ActorExtend owner = context.controller.GetComponent<ActorBinder>().AE;
        var runtime = target.RuntimeData;
        runtime.Origin = origin;
        var aim = new ActiveAbilityTarget(selectedTargetOnly ? target.Object : null, center,
            runtimeData: runtime, worldScope: target.WorldScope);
        var definition = new AbilityDefinition
        {
            Id = asset.id, Name = asset.GetName(), Resource = "none", Cost = 0f, Cooldown = 0f, Lifetime = life + (waves?.Fronts[waves.Count - 1].Delay ?? 0f),
            Use = new ConstructionUse
            {
                Channels = asset.active_use.channels,
                Target = selectedTargetOnly ? ActiveAbilityTargetMode.Object : ActiveAbilityTargetMode.Point
            },
            Binding = new ConstructionBinding
            {
                Anchor = selectedTargetOnly ? AbilityAnchor.Target : AbilityAnchor.Source,
                Follow = selectedTargetOnly
            },
            Impact = new ConstructionImpact
            {
                Targets = contact.Disposition == CombatTargeting.TargetDisposition.Friendly
                    ? SkillUseTargetRelation.Friendly
                    : SkillUseTargetRelation.Hostile,
                DamageScale = 0f, SelectedTargetOnly = selectedTargetOnly
            },
            Root = Piece(0, 0f)
        };
        if (waves is { Count: > 1 })
        {
            var pieces = new ConstructionNode[waves.Count];
            for (int index = 0; index < pieces.Length; index++) pieces[index] = Piece(index, waves.Fronts[index].Delay);
            definition.Root = new ConstructionNode
            {
                Id = "waves", Form = "pivot", ContactRole = ConstructionContactRole.Decoration, Children = pieces
            };
        }

        // 各波共享施放时钟，拥有各自的部位、接触限额和退场时点。
        ConstructionNode Piece(int index, float delay)
        {
            var growth = new ConstructionOperation { Kind = ConstructionOperationKind.Grow, At = delay, Seconds = strike };
            var fade = new ConstructionOperation
            {
                Kind = ConstructionOperationKind.Animate, Clip = "dissolve", At = delay + life - dissolve, Seconds = dissolve
            };
            return new ConstructionNode
            {
                Id = index == 0 ? "reach" : "reach_" + index, Form = form, Matter = matter, Scale = radius, Volume = 0f,
                PixelPainter = drawing == null && beat == null ? null : ArtifactCombatDrawing.ExternalGroundPainter,
                ContactRole = ConstructionContactRole.Attack, ContactActorCenter = reach == null,
                ContactActorFront = reach != null, IgnoreFormClashes = true,
                AppearAt = delay, DisappearAt = delay + life, ActiveFrom = delay + strike,
                ActiveUntil = delay + (reach == null ? strike + .01f : reach.FrontEnd + .015f),
                Contact = new ConstructionContactPolicy
                {
                    Mode = reach == null ? ConstructionContactMode.Pulse : ConstructionContactMode.Once,
                    Interval = strike, MaximumPerTarget = 1
                },
                Operations = spin == 0f ? [growth, fade] :
                    [growth, new ConstructionOperation { Kind = ConstructionOperationKind.Spin, Vector = [0f, 0f, spin] }, fade]
            };
        }
        var hit = CombatDamageEffects.PrepareEffect(owner.Base, damage, element);
        // 圆面只依赖实际接触，无伤净化也会抵达实际目标。
        hit.Damage = Mathf.Max(1f, hit.Damage);
        Vector3? sourcePosition = selectedTargetOnly ? null : reach?.Mouth ?? (Vector3)center;
        Vector3? direction = reach != null ? (Vector3)reach.Direction : null;
        SpellGroundFootprint? circle = selectedTargetOnly || reach != null ? null :
            SpellGroundFootprint.Circle(center, radius, center - owner.Base.current_position);
        contact = contact.WithDamage(hit.Damage, drawing, beat, contact.Daze > 0 && contact.Force > 0 ? circle : null);
        var follow = context.Follow is { IsOpen: true } open ? open : null;
        if (waves != null && follow != null)
            foreach (var wave in waves.Fronts) wave.ConnectFollow(follow);
        Action<SpellEvent, Vector2> spellResult = beat == null && follow == null || waves != null ? null : (result, forward) =>
        {
            if (result.Kind == SpellEventKind.Damage && result.Amount > 0f) beat?.Report(result);
            if (follow == null || !ArtifactSpellFollow.Accepts(result)) return;
            var confirmed = circle is { } ground ? result.OnGround(ground) : result;
            follow.Submit(confirmed, forward, drawing, beat == null ? null : beat.Follow);
        };
        bool started = ConstructedAbilityService.StartPrepaid(owner, definition, aim, sourcePosition, damage: hit, direction: direction,
            sourceInstance: context.artifact.Id, spatialSource: context.ResolveCarrierActor(),
            selectionAlreadyChecked: true, artifactArea: contact, commitEffect: commitEffect, spellResult: spellResult);
        if (started)
        {
            beat?.Begin();
            waves?.Begin();
        }
        else waves?.Dispose();
        return started;
    }
}

/// <summary>在真实圆面接触时兑现原伤害、震退或净化；参数在本次作用开始时冻结。</summary>
internal readonly struct ArtifactAreaContact
{
    /// <summary>一次净化解除的最大数量；伤害作用不需要此参数。</summary>
    internal readonly int? CleanseCount;
    /// <summary>每位敌人的原眩晕时长。</summary>
    internal readonly float Daze;
    /// <summary>出手时冻结的水平力度，负值表示朝实际作用中心牵引。</summary>
    internal readonly float Force;
    /// <summary>取到实际施法载体倍率后的原伤害。</summary>
    internal readonly float Damage;
    /// <summary>沿用原能力先伤害、再施加控制的顺序。</summary>
    internal readonly bool DamageFirst;
    /// <summary>本次确实接触人物时沿用来源的状态和资源结算。</summary>
    internal readonly Action<Actor, Actor> ApplyEffect;
    /// <summary>将已发生的效果逐项交给画面。</summary>
    internal readonly Action<Actor, Actor, ArtifactResultWriter> ApplyConfirmed;
    /// <summary>本次可绘制的实际接触拍。</summary>
    internal readonly ArtifactAreaDrawing.Beat Beat;
    /// <summary>向扇面回报实际施加的状态。</summary>
    internal readonly Func<Actor, Actor, StatusReceipt> ApplyStatus;
    /// <summary>同一轮已确认的接触全部结算后，只提交一次的来源收益。</summary>
    internal readonly Action AfterPulse;
    /// <summary>接触继续按照原法宝的敌我关系筛选。</summary>
    internal readonly CombatTargeting.TargetDisposition Disposition;
    /// <summary>照影可接触友方与有敌意的人物，包括被隐身挡住的敌人。</summary>
    internal readonly bool RevealsConcealment;
    /// <summary>扇面额外约束实际方向，圆形粗筛仍按原半径。</summary>
    internal readonly ArtifactSectorWaves Waves;
    /// <summary>由实际作用确认后再推进的像素反馈。</summary>
    internal readonly ArtifactCombatDrawing.Motion Drawing;
    /// <summary>在起手时冻结的地面冲击范围，脱离绘制与可见性。</summary>
    internal readonly SpellGroundFootprint? Impact;
    /// <summary>本次是否净化。</summary>
    internal bool Purifies => CleanseCount.HasValue;

    /// <summary>冻结原地面打击的眩晕和震退。</summary>
    /// <param name="daze">实际眩晕时长。</param><param name="force">原震退力度。</param>
    /// <param name="damageFirst">原能力是否先处理伤害。</param>
    internal ArtifactAreaContact(float daze, float force, bool damageFirst = false)
        : this(null, daze, force, 0f, damageFirst, null) { }

    /// <summary>冻结清音对单名目标的解除上限。</summary>
    /// <param name="count">原解除上限。</param>
    internal ArtifactAreaContact(int count) : this(count, 0f, 0f, 0f, false, null) { }

    /// <summary>保存原能力已经冻结的作用参数，由真正接触的人物触发。</summary>
    internal ArtifactAreaContact(Action<Actor, Actor> applyEffect,
        CombatTargeting.TargetDisposition disposition = CombatTargeting.TargetDisposition.Hostile,
        bool revealsConcealment = false, bool damageFirst = true, float force = 0f, ArtifactAreaSector sector = null,
        Action afterPulse = null, Func<Actor, Actor, StatusReceipt> applyStatus = null)
        : this(null, 0f, force, 0f, damageFirst, applyEffect, disposition, revealsConcealment, sector == null ? null : new ArtifactSectorWaves([sector]), afterPulse,
            applyStatus: applyStatus) { }

    /// <summary>带实际效果回报的接触仍沿用同一范围和伤害顺序。</summary>
    internal ArtifactAreaContact(Action<Actor, Actor, ArtifactResultWriter> confirmed,
        CombatTargeting.TargetDisposition disposition = CombatTargeting.TargetDisposition.Hostile,
        bool revealsConcealment = false, bool damageFirst = true, float force = 0f, Action afterPulse = null)
        : this(null, 0f, force, 0f, damageFirst, null, disposition, revealsConcealment,
            afterPulse: afterPulse, applyConfirmed: confirmed) { }

    /// <summary>保存本次准备完毕的原伤害和接触资料。</summary>
    /// <param name="count">清音的解除上限。</param><param name="daze">原眩晕时长。</param>
    /// <param name="force">实际震退力度。</param><param name="damage">实际来源伤害。</param>
    /// <param name="damageFirst">原能力是否先处理伤害。</param>
    private ArtifactAreaContact(int? count, float daze, float force, float damage, bool damageFirst,
        Action<Actor, Actor> applyEffect, CombatTargeting.TargetDisposition disposition = CombatTargeting.TargetDisposition.Hostile,
        bool revealsConcealment = false, ArtifactSectorWaves waves = null, Action afterPulse = null,
        ArtifactCombatDrawing.Motion drawing = null, Func<Actor, Actor, StatusReceipt> applyStatus = null,
        Action<Actor, Actor, ArtifactResultWriter> applyConfirmed = null, ArtifactAreaDrawing.Beat beat = null,
        SpellGroundFootprint? impact = null) =>
        (Impact, CleanseCount, Daze, Force, Damage, DamageFirst, ApplyEffect, Disposition, RevealsConcealment, Waves, AfterPulse, Drawing, ApplyStatus, ApplyConfirmed, Beat) =
        (impact, count, daze, force, damage, damageFirst, applyEffect, disposition, revealsConcealment, waves, afterPulse, drawing, applyStatus, applyConfirmed, beat);

    /// <summary>保留本击实际作用，在人物中心的定时接触上增加扇角。</summary>
    internal ArtifactAreaContact WithSector(ArtifactAreaSector sector) => WithWaves(new ArtifactSectorWaves([sector]));

    /// <summary>同一次施放可以有多个互相独立的前沿。</summary>
    internal ArtifactAreaContact WithWaves(ArtifactSectorWaves waves) =>
        new(CleanseCount, Daze, Force, Damage, DamageFirst, ApplyEffect, Disposition,
            RevealsConcealment, waves, AfterPulse, Drawing, ApplyStatus, ApplyConfirmed, Beat);

    /// <summary>保存按原施法来源折算的本击伤害。</summary>
    /// <param name="damage">已准备的伤害。</param>
    /// <param name="drawing">同一次器身的画法。</param>
    internal ArtifactAreaContact WithDamage(float damage, ArtifactCombatDrawing.Motion drawing, ArtifactAreaDrawing.Beat beat, SpellGroundFootprint? impact) =>
        new(CleanseCount, Daze, Force, damage / (Waves?.Count ?? 1), DamageFirst, ApplyEffect, Disposition, RevealsConcealment, Waves, AfterPulse, drawing, ApplyStatus, ApplyConfirmed, beat, impact);
}
