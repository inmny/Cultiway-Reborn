using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal interface ISpellDamageGuard
{
    void Absorb(ActorExtend target, BaseSimObject attacker, ref float damage);
}

/// <summary>把基础护盾接到统一的可消耗护盾阶段。</summary>
internal sealed class SpiritGuardDamageHook : ICanInit
{
    /// <summary>按受护人物查找正式生效的护盾，包含配方中的独立一拍。</summary>
    internal static readonly Dictionary<long, ISpellDamageGuard> SpiritGuards = new();

    /// <summary>按受护人物查找正式生效的陶盾，包含配方中的独立一拍。</summary>
    internal static readonly Dictionary<long, ISpellDamageGuard> ClayGuards = new();

    /// <summary>由内容初始化统一登记一次受击回调。</summary>
    public void Init() => ActorExtend.RegisterActionOnFinalDamage(FinalDamageStage.Shield, OnHit);

    /// <summary>把减伤后的正伤害交给受击者此刻的基础护盾，先查护身罡。</summary>
    /// <param name="self">实际受击人物。</param>
    /// <param name="attacker">实际攻击来源，可能为空。</param>
    /// <param name="composition">本次伤害的组成。</param>
    /// <param name="attackType">原版受击类型。</param>
    /// <param name="damage">当前待结算伤害。</param>
    private static void OnHit(ActorExtend self, BaseSimObject attacker, ElementComposition composition,
        AttackType attackType, ref float damage)
    {
        if (damage <= 0f) return;
        if (SpiritGuards.TryGetValue(self.Base.id, out var guard))
            guard.Absorb(self, attacker, ref damage);
        else if (ClayGuards.TryGetValue(self.Base.id, out var clay))
            clay.Absorb(self, attacker, ref damage);
    }
}

/// <summary>短时护持施术者，罡面随剩余容量变薄。</summary>
/// <param name="order">正式受理后的自身施放请求。</param>
internal sealed class SpiritGuardCast(ActiveAbilityTarget order) : PixelWorldCast, ISpellDamageGuard
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SpiritGuard", "skills/guard_blessing",
        6f, 0f, 0f, target => new SpiritGuardCast(target), ActiveAbilityTargetMode.Self)
    {
        AiWeight = static (_, _) => 8,
        Role = BasicSpellRole.Guard,
        Ready = static actor => !SpiritGuardDamageHook.SpiritGuards.ContainsKey(actor.id),
        Pattern = new("#F8D68C")
        {
            RepeatSelf = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = 0f,
            Effect = 0f,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Intercepted],
            Create = (_, target, part, appearance, _) => new SpiritGuardCast(target)
            {
                frontal = part.Slot.Primary,
                grandAppearance = appearance,
            },
        },
    };

    /// <summary>上游登记及事件导出使用的法术编号。</summary>
    internal const string AbilityId = "basic.spirit_guard";

    /// <summary>单次施放的固定吸收量和最长有效世界秒数。</summary>
    internal const float Capacity = 30f, Duration = 1.2f;

    /// <summary>自然收拢、破盾余势和接触痕迹的时长，单位为世界秒。</summary>
    internal const float SettleTime = .26f, ShatterTime = .32f, HitTime = .19f;

    /// <summary>破盾的主碎片抵达脚边地面所需的秒数。</summary>
    internal const float ShardFlightTime = .25f;

    /// <summary>聚锋护持的半角，命中方向与罡面轮廓使用同一边界。</summary>
    internal const float FrontHalfAngle = Mathf.PI / 3f;

    /// <summary>本次施放的起点时钟和原人物编号。</summary>
    private double startedAt;
    private long actorId;

    /// <summary>本次吸收上限、剩余容量、破盾时刻，以及自然收拢是否已经报告。</summary>
    private float capacity, remaining, brokenAt = -1f;
    private bool expiring;

    /// <summary>破盾时冻结的脚位、人物尺度和受力方向。</summary>
    private Vector3 foot;
    private float bodyHeight;
    private Vector2 breakNormal;

    /// <summary>主阵位将罡面集中到起手时所朝的一侧。</summary>
    private bool frontal;
    private Vector2 guardFacing;

    /// <summary>阵式指定的巨相大小与扩展时间，普通护身罡沿用原有画法。</summary>
    private SpellAppearance grandAppearance;

    /// <summary>主碎片的起点、预定落点及是否已处理落地。</summary>
    private Vector3 shardStart;
    private Vector2 shardEnd;
    private bool shardLanded;

    /// <summary>仍在可见时段内的真实吸收接触。</summary>
    private readonly List<GuardHit> hits = new();
    private SpiritGuardDrawing drawing;

    /// <summary>若击穿护盾的一击同时击倒人物，仍从破盾位置播放碎片。</summary>
    protected override bool SurvivesSource => brokenAt >= 0f;

    /// <summary>受理后立即立盾；首段只改变罡面的成形高度。</summary>
    /// <param name="input">上游确认的自身施放位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        startedAt = Map.getCurWorldTime();
        actorId = Source.id;
        capacity = remaining = Capacity * order.RuntimeData.ResolveEffectScale();
        bodyHeight = SpatialActorPose.Height(Source);
        foot = SpatialActorPose.Foot(Source);
        guardFacing = Source.flip ? Vector2.right : Vector2.left;
        drawing = Own(new SpiritGuardDrawing(Root, unchecked((int)Id), grandAppearance));
        Note("护身罡成盾", EffectEventKind.Active, 0f, foot, value: capacity);
        Draw(0f);
        SpiritGuardDamageHook.SpiritGuards.Add(actorId, this);
    }

    /// <summary>在真实受击时扣除盾池，读取这一击的接触资料并立即确认破盾。</summary>
    /// <param name="target">实际受击人物。</param>
    /// <param name="attacker">真实来袭者，可能为空。</param>
    /// <param name="damage">当前待结算伤害。</param>
    void ISpellDamageGuard.Absorb(ActorExtend target, BaseSimObject attacker, ref float damage)
    {
        if (Map != World.world || !SourceAlive || remaining <= 0f || expiring) return;
        float age = (float)(Map.getCurWorldTime() - startedAt);
        if (age >= Duration || !WithinScope()) return;

        foot = SpatialActorPose.Foot(Source);
        Vector3? contact = ShieldAbsorptionScope.ContactFor(target);
        Vector2 towardAttacker = attacker != null && !attacker.isRekt()
            ? (attacker.current_position - (Vector2)foot).normalized : Vector2.zero;
        Vector2 outward = contact.HasValue ? ((Vector2)(contact.Value - foot)).normalized : towardAttacker;
        if (outward == Vector2.zero) outward = towardAttacker;
        Vector3 point = contact ?? EstimateContact(foot, bodyHeight, outward);
        if (frontal && Vector2.Dot(outward, guardFacing) < Mathf.Cos(FrontHalfAngle))
        {
            Note("护身罡侧后漏击", EffectEventKind.WorldResult, age, point, -outward);
            return;
        }

        float absorbed = CombatDamageEffects.AbsorbDamage(ref damage, ref remaining, target);
        if (absorbed <= 0f) return;

        if (contact.HasValue || outward != Vector2.zero)
            hits.Add(new GuardHit(point, outward, age, absorbed));

        Note("护身罡吸收", EffectEventKind.Clash, age, point, -outward, value: absorbed, shield: absorbed);
        if (outward != Vector2.zero)
            ReportResult(SpellResultKind.Intercepted, point, outward, target.Base.id, absorbed, height: point.z);
        Note("护身罡余量", EffectEventKind.WorldResult, age, point, value: remaining);
        if (remaining > 0f) return;

        brokenAt = age;
        breakNormal = outward;
        shardStart = EstimateContact(foot, bodyHeight, outward);
        shardEnd = (Vector2)foot + outward * Mathf.Clamp(bodyHeight, .55f, 1.15f);
        Note("护身罡破盾", EffectEventKind.Recovering, age, point, -outward);
    }

    /// <summary>原版受击缺少撞点时沿来向在盾面取点；无来向时只在脚位留结算记录。</summary>
    /// <param name="outward">从人物朝实际来袭者的方向。</param>
    internal static Vector3 EstimateContact(Vector3 foot, float bodyHeight, Vector2 outward)
    {
        if (outward == Vector2.zero) return foot;
        float height = Mathf.Lerp(.52f, .28f, Mathf.Max(0f, -outward.y));
        return foot + new Vector3(outward.x * .52f, outward.y * .18f, height) * bodyHeight;
    }

    /// <summary>检查上游附带的动态任务边界，手动施放直接使用本人当前位置。</summary>
    private bool WithinScope() => order.WorldScope is not { } scope ||
        scope.IsValid() && Source.current_tile != null && scope.Allows(AbilityId, Source.current_tile);

    /// <summary>跟随人物，推进有效期或退出余势，最后一并归还画层。</summary>
    /// <param name="elapsed">从本次施放开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        bool shattered = brokenAt >= 0f;
        if (!shattered)
        {
            if (!WithinScope())
            {
                Cancel();
                return;
            }

            foot = SpatialActorPose.Foot(Source);
            if (!expiring && elapsed >= Duration)
            {
                expiring = true;
                Note("护身罡到期", EffectEventKind.Recovering, Duration, foot, value: remaining);
            }
        }

        if (shattered && !shardLanded && elapsed >= brokenAt + ShardFlightTime)
            LandShard(elapsed);

        float finish = shattered ? brokenAt + ShatterTime : Duration + SettleTime;
        if (elapsed >= finish)
        {
            Note("护身罡收尽", EffectEventKind.Completed, elapsed, foot);
            Complete();
            return;
        }

        hits.RemoveAll(hit => elapsed - hit.Time >= HitTime);
        Draw(elapsed);
    }

    /// <summary>主碎片落在开敞地面时，交给接续系统使用实际落点。</summary>
    /// <param name="age">从施放起经过的世界秒数。</param>
    private void LandShard(float age)
    {
        shardLanded = true;
        var tile = SpellPatternPlanner.Tile(shardEnd);
        if (foot.z > .05f || breakNormal == Vector2.zero || !DistrictSpellCast.OpenGround(tile) ||
            tile.building?.isAlive() == true || order.WorldScope?.IsValid() == false ||
            order.WorldScope?.Allows(AbilityId, tile) == false) return;

        Note("护身罡碎片落地", EffectEventKind.Contact, age, shardEnd, breakNormal);
        ReportResult(SpellResultKind.GroundContact, shardEnd, breakNormal);
    }

    /// <summary>提前失去人物或任务时记录中断，换世界由共用施放回收。</summary>
    protected override void OnCancel()
    {
        if (SpiritGuardDamageHook.SpiritGuards.TryGetValue(actorId, out var current) && current == this)
            SpiritGuardDamageHook.SpiritGuards.Remove(actorId);
        if (!Finished && drawing != null && Map == World.world)
            Note("护身罡中断", EffectEventKind.Interrupted, (float)(Map.getCurWorldTime() - startedAt), foot);
    }

    private void Draw(float age) => drawing.Draw(age, new SpiritGuardPicture(foot, bodyHeight, capacity, remaining,
        brokenAt, frontal, guardFacing, breakNormal, shardStart, shardEnd), hits);

    /// <summary>用同一个施放编号记录容量、接触和退出。</summary>
    /// <param name="phase">本条记录的含义。</param>
    /// <param name="kind">事件阶段。</param>
    /// <param name="age">从开始施放经过的秒数。</param>
    /// <param name="point">实际位置及相对地面的高度。</param>
    /// <param name="direction">已知的入射方向。</param>
    /// <param name="value">本条报告的容量或吸收量。</param>
    /// <param name="shield">此次实际消耗的护盾量。</param>
    private void Note(string phase, EffectEventKind kind, float age, Vector3 point, Vector2 direction = default,
        float value = 0f, float shield = 0f) =>
        Report(phase, point, age, direction, actorId, shield: shield, kind: kind, strength: value, height: point.z);

    /// <summary>保存一击的坐标、时间和实际吸收量，供局部闪光使用。</summary>
    /// <param name="point">实际接触或由来向推算的位置。</param>
    /// <param name="outward">盾面向外的方向。</param>
    /// <param name="time">受击时的施放秒数。</param>
    /// <param name="amount">本次实际吸收量。</param>
    internal readonly struct GuardHit(Vector3 point, Vector2 outward, float time, float amount)
    {
        /// <summary>本次受击的世界位置和离地高度。</summary>
        internal readonly Vector3 Point = point;

        /// <summary>从人物向受击一侧的方向。</summary>
        internal readonly Vector2 Outward = outward;

        /// <summary>受击秒数和实际吸收点数。</summary>
        internal readonly float Time = time, Amount = amount;
    }
}
