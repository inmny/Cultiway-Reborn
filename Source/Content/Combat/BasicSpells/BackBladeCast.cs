using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>脚位不动，收肩后沿选点的反面打出一道短刃。刃面只认第一次接触。</summary>
/// <param name="order">正式受理时的选点、伤害倍率与世界许可。</param>
/// <param name="breadth">刃背展开的宽度比例，越宽时后伸越短。</param>
/// <param name="appearance">确认扣血后抖出的巨刃余形。</param>
/// <param name="markedEnemy">词条选中的活敌。点地施放时为零。</param>
internal sealed partial class BackBladeCast(ActiveAbilityTarget order, float breadth = 1f,
    SpellAppearance appearance = default, long markedEnemy = 0) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BackBlade", "element_root/iron",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
        Pattern = new("#cfdae6")
        {
            Release = ReleaseAt,
            Sequential = true,
            Scale = true,
            Power = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, order, part, look, _) => CanStart(input.Source)
                ? new BackBladeCast(order, part.Slot.Scale, look, part.Selected) : null,
            Results = [SpellResultKind.Damage]
        },
    };

    /// <summary>基础法术编号、灵力成本、选点距离和普通金伤的基础值。</summary>
    internal const string AbilityId = "basic.back_blade";
    internal const float Cost = 4f, Range = 1.70f, BaseDamage = 20f;

    /// <summary>从收肩到出刃，以及出刃至最远处所用的世界秒数。</summary>
    internal const float ReleaseAt = .115f, Travel = .085f;

    /// <summary>第一次接触或挥空后，回正与余屑结束所用的世界秒数。</summary>
    internal const float Recovery = .115f, Fade = .215f;

    /// <summary>出手的脚位、刃根、反锋方向与原版人物朝向。</summary>
    private Vector3 foot, root;
    private Vector2 reverse;
    private bool faceRight;

    /// <summary>短暂站姿与此招拥有的像素画布。</summary>
    private BodyControlLease stance;
    private BackBladeDrawing drawing;

    /// <summary>实际扣血后才出现的巨刃余形和它开始生长的世界秒数。</summary>
    private BackBladeGrandDrawing grand;
    private float grandAt;

    /// <summary>用正式敌意判断采集人物，并保留相邻帧的身体范围。</summary>
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private readonly HashSet<long> excluded = new();
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();

    /// <summary>出手后只提交一次正式伤害，并记录等待回执的状态。</summary>
    private GetHitEvent damage;
    private bool pending, stopped;

    /// <summary>本次世界时钟、刃面以及停止时定下的接触结果。</summary>
    private double started;
    private float time, endedAt = -1f;
    private AbilityCapsule blade;
    private Contact end;

    /// <summary>供基础法术受理。人物须能站稳且可取得短暂的站姿控制。</summary>
    /// <param name="input">正式入口交来的来源与朝向。</param>
    /// <param name="order">灵力支付对应的原请求。</param>
    internal static BackBladeCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        CanStart(input.Source) ? new BackBladeCast(order) : null;

    /// <summary>检查施术者能否原地收肩。</summary>
    /// <param name="source">当前准备出手的人物。</param>
    internal static bool CanStart(Actor source) => source?.isAlive() == true && IsSteady(source) &&
        !BodyControlState.IsBusy(source.id, BodyOccupancy.Stance);

    /// <summary>让原版身体朝向所选一侧，刃只在另一侧展开。脚位和阵营由原版保留。</summary>
    /// <param name="input">实际瞄准点、来源与本次进攻阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        foot = SpatialActorPose.Foot(Source);
        Vector2 aim = (input.Target - (Vector2)foot).normalized;
        if (aim == Vector2.zero) aim = Source.flip ? Vector2.right : Vector2.left;
        else if (markedEnemy != 0) aim = -aim;
        reverse = -aim;
        faceRight = Mathf.Abs(aim.x) > .01f ? aim.x > 0f : Source.flip;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, aim);
        if (stance == null) return;

        Own(stance);
        Source.stopMovement();
        root = foot + Vector3.forward * (SpatialActorPose.Height(Source) * .52f);
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Iron, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new BackBladeDrawing(Root, foot, root.z - foot.z, reverse));
        if (appearance.Target > 1f) grand = Own(new BackBladeGrandDrawing(Root, foot, reverse, appearance));
        CaptureBodies();
        RememberBodies();
        Note("反锋收肩", root, 0f, EffectEventKind.Preparing);
        if (markedEnemy != 0)
            Note("反锋锁定来敌", input.Target, 0f, EffectEventKind.Preparing, markedEnemy);
    }

    /// <summary>先推进有效刃面，再按实际接触回身，最后收掉余势。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        bool steady = stance?.IsHeld == true && IsSteady(Source) &&
            (SpatialActorPose.Foot(Source) - foot).sqrMagnitude <= .10f * .10f;
        if (order.WorldScope?.IsValid() == false || endedAt < 0f && !steady)
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (endedAt < 0f)
        {
            CaptureBodies();
            if (elapsed >= ReleaseAt)
            {
                if (time < ReleaseAt) Note("反锋出刃", root, ReleaseAt, EffectEventKind.Released);
                Sweep(Mathf.Max(time, ReleaseAt), Mathf.Min(elapsed, ReleaseAt + Travel), elapsed);
            }
            if (endedAt < 0f) RememberBodies();
        }
        time = elapsed;

        float after = endedAt < 0f ? -1f : elapsed - endedAt;
        if (endedAt >= 0f && stance.IsHeld && (!steady || after >= Recovery))
        {
            stance.Dispose();
            Note("反锋回身", SpatialActorPose.Foot(Source), elapsed, EffectEventKind.Recovering);
        }
        bool grandAlive = grand?.Draw(elapsed - grandAt) == true;
        if (after >= Fade && !pending && !grandAlive)
        {
            Note("反锋散尽", end.Point, elapsed, EffectEventKind.Completed);
            Complete();
            return;
        }
        if (elapsed >= ReleaseAt) drawing.Draw(blade, Mathf.Clamp01((elapsed - ReleaseAt) / Travel), after, end);
    }

    /// <summary>用原版整身贴图收肩、反手抖出再回正，变形从脚下向肩部逐步加重。</summary>
    /// <param name="actor">原版当前绘制的人物。</param>
    /// <param name="renderer">人物当前的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true || renderer.sprite == null) return false;
        float age = (float)(Map.getCurWorldTime() - started);
        return PaintPose(renderer, reverse, faceRight, age, endedAt);
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 reverse, bool faceRight, float age, float endedAt)
    {
        if (renderer.sprite == null) return false;
        float load = age < ReleaseAt ? Mathf.SmoothStep(0f, 1f, age / ReleaseAt) : 0f;
        float drive = age < ReleaseAt ? 0f : 1f - Mathf.SmoothStep(0f, 1f,
            endedAt < 0f ? 0f : (age - endedAt) / Recovery);
        Vector2 lean = reverse * (.17f * drive - .12f * load);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.08f * load - .035f * drive),
            renderer.sprite.bounds.size.y * scale * .64f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: faceRight);
        return true;
    }

    /// <summary>按实际第一次接触结束推进，只有触到人物才提交伤害。</summary>
    /// <param name="contact">第一个挡面或人物，挥空时为最远刃尖。</param>
    /// <param name="at">同一帧内实际达到该点的时间。</param>
    private void StopAt(Contact contact, float at)
    {
        endedAt = at;
        end = contact;
        if (contact.Target == 0)
        {
            Note(contact.Phase ?? "反锋落空", contact.Point, at,
                contact.Phase == null ? EffectEventKind.WorldResult : EffectEventKind.Clash);
            return;
        }

        Note("反锋触身", contact.Point, at, EffectEventKind.Contact, contact.Target);
        pending = CombatDamageEffects.QueueContact(damage, contact.Target, contact.Point, 1f, ResolveDamage);
        if (!pending) ResolveDamage(default);
    }

    /// <summary>扣血和吸盾各按正式受击回执记录。</summary>
    /// <param name="result">引擎返回的实际扣血及吸收量。</param>
    private void ResolveDamage(DamageSettlement result)
    {
        pending = false;
        if (stopped || Map != World.world) return;
        bool wounded = result.HealthLost > 0, shielded = result.ShieldAbsorbed > 0f;
        if (wounded) ReportResult(SpellResultKind.Damage, end.Point, reverse, end.Target, result.HealthLost, height: end.Point.z);
        if (wounded && end.Target == markedEnemy)
            Note("反锋锁定者受伤", end.Point, (float)(Map.getCurWorldTime() - started), EffectEventKind.WorldResult, end.Target);
        if (wounded && grand != null)
        {
            grandAt = (float)(Map.getCurWorldTime() - started);
            grand.Open(end.Point);
            Note("反锋立刃影", end.Point, grandAt, EffectEventKind.Active, end.Target);
        }
        Report(wounded ? "反锋金伤" : shielded ? "反锋护盾吸收" : "反锋触而未伤", end.Point,
            (float)(Map.getCurWorldTime() - started), reverse, end.Target, result.HealthLost, result.ShieldAbsorbed,
            wounded ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult,
            strength: wounded ? result.HealthLost : result.ShieldAbsorbed, height: end.Point.z);
    }

    /// <summary>中断时由共用生命周期回收站姿和画面。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && drawing != null && Map == World.world)
            Note("反锋中断", endedAt < 0f ? root : end.Point,
                (float)(Map.getCurWorldTime() - started), EffectEventKind.Interrupted);
    }

    /// <summary>人物仍在原地能脚踏实地发力。</summary>
    /// <param name="source">实际施术者。</param>
    internal static bool IsSteady(Actor source) => !source.isInAir() && source.position_height <= .03f &&
        !source.under_forces && !source.isInsideSomething() && !source.isInMagnet();

    /// <summary>把本次算出的实点、实际刃向和阶段交给实录。</summary>
    /// <param name="phase">已经发生的招式阶段。</param>
    /// <param name="point">实际位置及离地高度。</param>
    /// <param name="at">施放内的时间。</param>
    /// <param name="kind">正式事件类型。</param>
    /// <param name="target">发生接触的人物编号，没有人物时为零。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, reverse, target, kind: kind, height: point.z);
}
