using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短铁剑从固定刃线上方直落，只在真正触地的一拍结算金伤。</summary>
/// <param name="order">正式点选、施放倍率和地块许可。</param>
/// <param name="appearance">阵位的外观大小和生长时间。</param>
/// <param name="targets">整阵只结算一次时共享的受术名单。</param>
/// <param name="gateFace">巨相阵位的刃面朝向。零为中阙，两翼分别向外倾。</param>
internal sealed class HangingBladeCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    SpellPatternTargets targets = null, int gateFace = 0) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HangingBlade", "element_root/iron",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#c5d6e9")
        {
            Release = FallAt, Power = true, GroundContact = true, Once = true,
            VisualScale = true, VisualGrowth = true,
            Create = (input, target, part, look, shared) =>
                CanTarget(input.Source, target) ? new HangingBladeCast(target, look, shared,
                    part.Slot.Primary ? 0 : part.Slot.Index == 0 ? 1 : -1) : null,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
        },
    };

    /// <summary>基础法术编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.hanging_blade";
    internal const float Cost = 4f, Range = 3.5f;

    /// <summary>接地线以东西展开，半长、半宽和剑身高度均以地块计。剑肩比刃口略收窄。</summary>
    internal const float HalfSpan = .58f, HalfWidth = .18f, BladeHeight = 1.48f, ShoulderRatio = .68f;

    /// <summary>空中成形、自由落下和收走余势的世界秒数。</summary>
    internal const float FallAt = .15f, FallFor = .34f, RecoverFor = .24f;

    /// <summary>空地起坠高度、贴地脚位上限和基础金伤。</summary>
    internal const float DropHeight = 3.55f, FootHeight = .15f, BaseDamage = 16f;

    /// <summary>始终固定的地面刃线和初次接触的位置。</summary>
    private Vector2 centre;
    private Vector3 contact;

    /// <summary>起坠和本帧剑尖的绝对高度，事件记录使用相对地面的高度。</summary>
    private float sky, edgeHeight, time, impactAt = -1f;

    /// <summary>落剑只用起手时确定的攻击归属和伤害倍率。</summary>
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private long sourceId;
    private GetHitEvent damage;

    /// <summary>本次画层、挡面结果和等待中的实际受击回报。</summary>
    private HangingBladeDrawing drawing;
    /// <summary>巨相的外层铁影，与实际剑刃使用同一个接触时点。</summary>
    private HangingBladeGrandDrawing grandDrawing;
    private bool blocked, stopped;
    private int pending;

    /// <summary>剑离手后可独立落完，换世界仍由共用入口回收。</summary>
    protected override bool SurvivesSource => time >= FallAt;

    /// <summary>付费前确认短刃覆盖的格子、射程和点选位置。</summary>
    /// <param name="source">实际施术人物。</param>
    /// <param name="target">本次固定点选和地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        source != null && target.Object == null && target.WorldScope?.IsValid() != false &&
        ((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range &&
        HangingBladeContact.Allows(World.world, target.Position, target.WorldScope);

    /// <summary>供基础法术登记的入口，目标无效时由共用入口退回支付。</summary>
    /// <param name="input">施放入口交付的来源和点选位置。</param>
    /// <param name="target">本次正式点选。</param>
    internal static HangingBladeCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target) ? new HangingBladeCast(target) : null;

    /// <summary>固定刃线与攻击归属，立即显示地面投影。</summary>
    /// <param name="input">正式施放入口交付的点位和来源。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        sourceId = Source.id;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Iron, damageOrigin: order.RuntimeData.DamageOrigin);
        Vector3 floor = HangingBladeContact.Surface(Map, centre, out _);
        float ground = HangingBladeContact.GroundAt(centre);
        float height = appearance.Target > 1f ? DropHeight + Mathf.Min(8f, appearance.Target * 1.3f) : DropHeight;
        sky = edgeHeight = Mathf.Max(ground + height, floor.z + .65f);
        float side = centre.x == Source.current_position.x ? (Source.flip ? 1f : -1f) :
            Mathf.Sign(centre.x - Source.current_position.x);
        drawing = Own(new HangingBladeDrawing(Root, centre, side, unchecked((int)Id)));
        if (appearance.Target > 1f)
            grandDrawing = Own(new HangingBladeGrandDrawing(Root, centre, gateFace, appearance, unchecked((int)Id)));
        Note("悬剑预告", centre, 0f, EffectEventKind.Preparing, HalfSpan * 2f);
        drawing.Draw(0f, sky - ground, -1f, default, false);
    }

    /// <summary>推进自由落体，只在第一次挡住或触地时结算，再收走剑身与余屑。</summary>
    /// <param name="elapsed">自受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false ||
            impactAt < 0f && !HangingBladeContact.Allows(Map, centre, order.WorldScope))
        {
            Cancel();
            return;
        }

        float ground = HangingBladeContact.GroundAt(centre);
        if (time < FallAt && elapsed >= FallAt)
            Note("悬剑起坠", new Vector3(centre.x, centre.y, sky - ground), FallAt, EffectEventKind.Released);
        time = elapsed;
        bool inFlight = impactAt < 0f;
        if (inFlight && time >= FallAt) Descend(ground);

        float age = impactAt < 0f ? -1f : inFlight ? 0f : time - impactAt;
        if (age >= (grandDrawing == null ? RecoverFor : HangingBladeGrandDrawing.RecoverFor) && pending == 0)
        {
            Note("悬剑收尽", contact, time, EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(time, edgeHeight - ground, age, contact, blocked);
        grandDrawing?.Draw(time, edgeHeight - ground, age, contact, blocked);
    }

    /// <summary>从上一拍的剑尖向下扫到挡面，共同屏障仍按这段行程判定。</summary>
    /// <param name="ground">当前刃线中点的绝对地面高度。</param>
    private void Descend(float ground)
    {
        Vector3 surface = HangingBladeContact.Surface(Map, centre, out bool wall);
        float progress = Mathf.Clamp01((time - FallAt) / FallFor);
        float next = Mathf.Lerp(sky, ground, progress * progress);
        float from = edgeHeight;
        bool alreadyTouching = surface.z >= from;
        float limit = Mathf.Min(from, Mathf.Max(next, surface.z));
        if (ConstructedAbilityService.TryStopHangingBlade(HangingBladeContact.Blade(centre, from),
                HangingBladeContact.Blade(centre, limit), kingdom, sourceId, damage.Damage,
                out float at, out Vector3 point))
        {
            edgeHeight = Mathf.Lerp(from, limit, at);
            Stop(point, "悬剑屏障挡", ground, true, alreadyTouching);
            return;
        }

        edgeHeight = limit;
        if (limit > surface.z) return;
        surface.z = edgeHeight - HangingBladeContact.GroundAt(surface);
        Stop(surface, wall ? "悬剑撞墙" : "悬剑触地", ground, wall, alreadyTouching);
        if (!wall) Land();
    }

    /// <summary>保存实际触点，用下坠轨迹计算到达时点，已重叠时用发现时点。</summary>
    /// <param name="point">真实接触位置及离地高度。</param>
    /// <param name="phase">接触地面、墙顶或屏障。</param>
    /// <param name="ground">刃线中点的绝对地面高度。</param>
    /// <param name="isBlocked">是否被物体接住。</param>
    /// <param name="alreadyTouching">本步开始的位置已碰到当前挡面。</param>
    private void Stop(Vector3 point, string phase, float ground, bool isBlocked, bool alreadyTouching)
    {
        contact = point;
        blocked = isBlocked;
        float fraction = Mathf.InverseLerp(sky, ground, edgeHeight);
        impactAt = alreadyTouching ? time : Mathf.Clamp(FallAt + FallFor * Mathf.Sqrt(fraction), FallAt, time);
        Note(phase, contact, impactAt, blocked ? EffectEventKind.Clash : EffectEventKind.Active);
    }

    /// <summary>只读取落地当拍落在线内的敌方脚位，逐人排入同一次金伤。</summary>
    private void Land()
    {
        ReportResult(SpellResultKind.GroundContact, contact, Vector2.right);
        Rect strip = HangingBladeContact.Footprint(centre);
        float reach = new Vector2(HalfSpan, HalfWidth).magnitude;
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, reach, enemies).Distinct().Where(CanHit).ToArray())
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            long target = actor.id;
            if (targets?.CanAffect(target) == false) continue;
            if (!CombatDamageEffects.QueueContact(damage, target, foot, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    ReportResult(SpellResultKind.Damage, foot, Vector2.right, target, result.HealthLost, height: foot.z);
                    Report("悬剑受伤", foot, impactAt, Vector2.right, target, result.HealthLost,
                        result.ShieldAbsorbed, EffectEventKind.Damage, height: foot.z);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("悬剑护盾吸收", foot, impactAt, Vector2.right, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: foot.z);
            })) continue;

            pending++;
            targets?.Mark(target);
            Report("悬剑触敌", foot, impactAt, Vector2.right, target, kind: EffectEventKind.Contact, height: foot.z);
        }
        if (pending == 0) Note("悬剑落空", contact, impactAt, EffectEventKind.Marker);

        /// <summary>剑刃只碰到短线中的真实地面脚位。</summary>
        /// <param name="actor">已经通过敌我筛选的人物。</param>
        bool CanHit(Actor actor)
        {
            Vector2 foot = actor.current_position;
            return foot.x >= strip.xMin && foot.x <= strip.xMax && foot.y >= strip.yMin && foot.y <= strip.yMax &&
                actor.position_height <= FootHeight && !actor.isInAir() && !actor.isAffectedByLiquid() &&
                !actor.asset.is_boat && !actor.isInsideSomething() && HangingBladeContact.IsOpenGround(Map, foot);
        }
    }

    /// <summary>给游戏内观测记录真实坐标及阶段。</summary>
    /// <param name="phase">观测事件名。</param>
    /// <param name="point">世界平面坐标及相对地面高度。</param>
    /// <param name="at">本次施放的阶段时点。</param>
    /// <param name="kind">观测事件类型。</param>
    /// <param name="strength">需要记录的阶段尺寸。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, float? strength = null) =>
        Report(phase, point, at, Vector2.right, kind: kind, strength: strength, height: point.z);

    /// <summary>同世界中途结束时留下中止记录。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Note("悬剑中止", centre, time, EffectEventKind.Interrupted);
    }
}
