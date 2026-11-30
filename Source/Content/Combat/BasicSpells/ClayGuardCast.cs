using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>为本人短时挡住定量的直接伤害，陶片随真实吸收和退场变化。</summary>
/// <param name="order">正式受理后的自身施放请求。</param>
/// <param name="appearance">巨相外观的目标大小和生长时间。</param>
internal sealed class ClayGuardCast(ActiveAbilityTarget order, SpellAppearance appearance = default)
    : PixelWorldCast, ISpellDamageGuard
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ClayGuard", "element_root/earth",
        Cost, 0f, 0f, target => new ClayGuardCast(target), ActiveAbilityTargetMode.Self)
    {
        AiWeight = static (_, _) => 8,
        Role = BasicSpellRole.Guard,
        Pattern = new("#C7AE8A")
        {
            RepeatSelf = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = 0f,
            Effect = 0f,
            Results = [SpellResultKind.Arrived, SpellResultKind.GroundContact],
            Create = (_, aim, _, look, _) => new ClayGuardCast(aim, look),
        },
    };

    /// <summary>基础法术登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.clay_guard";

    /// <summary>施放消耗的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>吸收上限与生效的世界秒数。</summary>
    internal const float Capacity = 10f, Duration = .8f;

    /// <summary>开始施放时的世界时钟和本次受护人物编号。</summary>
    private double startedAt;
    private long actorId;

    /// <summary>本次吸收上限、剩余伤害额度、退场时刻和碎落结束时刻。</summary>
    private float capacity, remaining, releasedAt = -1f, finishAt;

    /// <summary>自然到期后，中片陶尚未落地。</summary>
    private bool waitingForLanding;

    /// <summary>仅保存有真实触点的吸收，用于局部陶屑。</summary>
    private readonly List<ClayHit> hits = new();
    private ClayGuardDrawing drawing;
    private Vector3 foot;
    private bool grandFormed;

    /// <summary>盾碎后，已脱离人物的陶片可以继续落完。</summary>
    protected override bool SurvivesSource => releasedAt >= 0f;

    /// <summary>盾立即有吸收能力，身前短暂合拢的陶片显示本次护持。</summary>
    /// <param name="input">上游确认的自身施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        startedAt = Map.getCurWorldTime();
        actorId = Source.id;
        capacity = remaining = Capacity * order.RuntimeData.ResolveEffectScale();
        drawing = Own(new ClayGuardDrawing(Root, appearance));
        foot = drawing.Fit(Source);
        Note("陶盾成盾", EffectEventKind.Active, 0f, foot, value: capacity);
        Draw(0f);
        SpiritGuardDamageHook.ClayGuards.Add(actorId, this);
    }

    /// <summary>交给原有护盾结算。只有实际消耗了容量才记录吸收，有触点才画脆屑。</summary>
    /// <param name="target">实际受击人物。</param>
    /// <param name="damage">减伤后仍待结算的伤害。</param>
    void ISpellDamageGuard.Absorb(ActorExtend target, BaseSimObject attacker, ref float damage)
    {
        if (Map != World.world || !SourceAlive || releasedAt >= 0f || CombatDamageEffects.IsResolvingReaction) return;
        float age = (float)(Map.getCurWorldTime() - startedAt);
        if (age >= Duration || !WithinScope()) return;

        float absorbed = CombatDamageEffects.AbsorbDamage(ref damage, ref remaining, target);
        if (absorbed <= 0f) return;

        foot = drawing.Fit(Source);
        Vector3? contact = ShieldAbsorptionScope.ContactFor(target);
        Vector2 outward = contact.HasValue ? ((Vector2)(contact.Value - foot)).normalized : Vector2.zero;
        if (contact is { } point)
            hits.Add(new ClayHit(point, outward, age, absorbed, unchecked((int)Id + Facts.Count)));

        Note("陶盾吸收", EffectEventKind.Clash, age, contact ?? foot, -outward, absorbed, absorbed);
        if (contact is { } touch && foot.z <= .05f)
            ReportResult(SpellResultKind.Arrived, touch, outward, actorId, absorbed, height: touch.z);
        if (remaining <= 0f)
            Release("陶盾破盾", age, contact ?? foot, -outward);
    }

    /// <summary>盾面跟随人物至到期，退场后的陶片留在脱离时的世界位置。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (releasedAt < 0f)
        {
            if (!WithinScope())
            {
                Cancel();
                return;
            }

            foot = drawing.Fit(Source);
            if (elapsed >= Duration)
            {
                Release("陶盾到期", Duration, foot);
                waitingForLanding = true;
            }
        }

        float landsAt = releasedAt + drawing.MiddlePlateTime;
        if (waitingForLanding && elapsed >= landsAt)
            LandMiddlePlate(landsAt);

        if (releasedAt >= 0f && elapsed >= finishAt)
        {
            Note("陶盾收尽", EffectEventKind.Completed, elapsed, foot);
            Complete();
            return;
        }

        hits.RemoveAll(hit => elapsed - hit.Time >= ClayGuardDrawing.ChipTime);
        Draw(elapsed);
    }

    /// <summary>中片自然落到开敞地面后，从实际落点接续。</summary>
    private void LandMiddlePlate(float age)
    {
        waitingForLanding = false;
        Vector2 point = drawing.MiddlePlateLanding();
        var tile = SpellPatternPlanner.Tile(point);
        if (foot.z > .05f || !DistrictSpellCast.OpenGround(tile) ||
            tile.building?.isAlive() == true || order.WorldScope?.IsValid() == false ||
            order.WorldScope?.Allows(AbilityId, tile) == false) return;

        Note("陶盾中片落地", EffectEventKind.Contact, age, point, Vector2.down);
        ReportResult(SpellResultKind.GroundContact, point, Vector2.down);
    }

    /// <summary>确认退场时冻结位置，并留足碎片落地的时间。</summary>
    /// <param name="phase">容量耗尽或时间到期。</param>
    /// <param name="age">结束吸收时的实际施放秒数。</param>
    /// <param name="point">本次退场的实际触点或人物脚位。</param>
    /// <param name="direction">实际触点存在时，朝人物的受力方向。</param>
    private void Release(string phase, float age, Vector3 point, Vector2 direction = default)
    {
        releasedAt = age;
        finishAt = age + drawing.DetachTime;
        Note(phase, EffectEventKind.Recovering, age, point, direction, remaining);
    }

    /// <summary>使用上游任务附带的实际世界边界。</summary>
    private bool WithinScope() => order.WorldScope is not { } scope ||
        scope.IsValid() && Source.current_tile != null && scope.Allows(AbilityId, Source.current_tile);

    /// <summary>仍在同一世界时记录实际中断，画布由共用施放收回。</summary>
    protected override void OnCancel()
    {
        if (SpiritGuardDamageHook.ClayGuards.TryGetValue(actorId, out var current) && current == this)
            SpiritGuardDamageHook.ClayGuards.Remove(actorId);
        if (!Finished && drawing != null && Map == World.world)
            Note("陶盾中断", EffectEventKind.Interrupted, (float)(Map.getCurWorldTime() - startedAt), foot);
    }

    private void Draw(float age)
    {
        float formedAt = releasedAt < 0f ? age : releasedAt;
        if (appearance.Target > 1f && !grandFormed && formedAt >= Mathf.Max(.30f, appearance.Seconds))
        {
            grandFormed = true;
            Note("陶岭成形", EffectEventKind.Active, age, foot,
                value: Mathf.Clamp(appearance.At(formedAt, appearance.Seconds), 1f, 17f));
        }
        drawing.Draw(age, releasedAt, capacity, hits);
    }

    /// <summary>将状态和实际吸收写入同一次施放的事件记录。</summary>
    /// <param name="phase">本条记录的含义。</param>
    /// <param name="kind">事件所属阶段。</param>
    /// <param name="age">从开始施放经过的秒数。</param>
    /// <param name="point">实际位置和高度。</param>
    /// <param name="direction">由触点指向人物的方向。</param>
    /// <param name="value">本条事件的容量或吸收量。</param>
    /// <param name="shield">本次真实吸收量，其他阶段留零。</param>
    private void Note(string phase, EffectEventKind kind, float age, Vector3 point, Vector2 direction = default,
        float value = 0f, float shield = 0f) =>
        Report(phase, point, age, direction, actorId, shield: shield, kind: kind, strength: value, height: point.z);

    /// <summary>一次实际吸收留下的触点、方向、时刻、吸收量和碎屑种子。</summary>
    /// <param name="point">实际触点和离地高度。</param>
    /// <param name="outward">从人物朝触点的方向。</param>
    /// <param name="time">受击时的施放秒数。</param>
    /// <param name="amount">此次实际吸收量。</param>
    /// <param name="seed">从施放和触点次序取得的种子。</param>
    internal readonly struct ClayHit(Vector3 point, Vector2 outward, float time, float amount, int seed)
    {
        /// <summary>实际触点和离地高度。</summary>
        internal readonly Vector3 Point = point;

        /// <summary>从人物朝触点的方向。</summary>
        internal readonly Vector2 Outward = outward;

        /// <summary>受击时的施放秒数和实际吸收量。</summary>
        internal readonly float Time = time, Amount = amount;

        /// <summary>让同一枚碎屑每帧沿稳定的轨迹运动。</summary>
        internal readonly int Seed = seed;
    }
}
