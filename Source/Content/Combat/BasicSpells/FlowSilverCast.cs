using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚边送出一片贴地流银，沿选定的方向滑到第一个触点。</summary>
/// <param name="order">施放的选点、伤害倍率和地块许可。</param>
/// <param name="spread">银带横向的铺开倍数。铺得越宽，滑行越短。</param>
/// <param name="appearance">随行程增长的银带外观。</param>
/// <param name="targets">同阵去重时，各路共享的人物选择记录。</param>
internal sealed partial class FlowSilverCast(ActiveAbilityTarget order, float spread = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FlowSilver", "element_root/iron",
        Cost, Range, 0f, Create)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#B8D3DB")
        {
            Release = 0f,
            Scale = true,
            Power = true,
            Once = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
            CanPlace = (caster, target, _) => CanPlacePattern(caster, target),
            Create = (input, target, part, look, seen) => Create(input, target, part.Slot.Scale, look, seen),
        },
    };

    /// <summary>正式登记用的编号、灵力费用、最大射程和基础金伤。</summary>
    internal const string AbilityId = "basic.flow_silver";
    internal const float Cost = 5f, Range = 7f, BaseDamage = 22f;

    /// <summary>第一段从脚边展开，第二段以固定速度贴地滑行。</summary>
    internal const float OpenAt = .21f, LaunchLead = .06f, OpenLead = 1.84f, Speed = 9.2f;

    /// <summary>碰撞和作画共用的横向铺开倍数。</summary>
    private readonly float ribbonSpread = spread;

    /// <summary>巨相使用单独的银潮画法，宽度和高度只反映外观。</summary>
    private readonly SpellAppearance ribbonAppearance = appearance;
    private readonly SpellPatternTargets ribbonTargets = targets;
    private bool IsGrand => ribbonAppearance.Target > 1f;

    /// <summary>宽带在原有成形距离外更早力尽，窄带仍受最大射程限制。</summary>
    private float ReachAt => OpenAt + (Range - OpenLead) / (Speed * Mathf.Max(1f, ribbonSpread));

    /// <summary>碰上地块后多留一拍让银带压折和银屑散开。</summary>
    internal const float ObstacleFade = .37f, FoldFade = .22f;

    /// <summary>出手时固定的脚点、朝向和横向，供接触和画面共同使用。</summary>
    private Vector2 origin, forward;

    /// <summary>共用敌我规则和一次普通受击所需的资料。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>施放时钟、最后一个推进时点，以及已确认的停止资料。</summary>
    private double started;
    private float advanced, stoppedAt = -1f;
    private Vector3 contact;
    private Vector2 rebound;
    private bool waitingForDamage, cancelled, confirmedHit;
    private FlowSilverDrawing picture;

    /// <summary>落到干地上的流银可自行走完。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>检查能否从当前脚点出手。点在范围内即可瞄准岸外或墙后。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选或用于定向的对象。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !HasFeet(source) ||
            FootHeight(source) > .16f || target.WorldScope?.IsValid() == false) return false;

        Vector2 aim = target.Object?.current_position ?? (Vector2)target.Position;
        float distance = (aim - source.current_position).sqrMagnitude;
        if (!(distance > .000001f && distance <= Range * Range)) return false;
        WorldTile aimTile = TileAt(map, aim);
        return aimTile != null && target.WorldScope?.Allows(AbilityId, aimTile) != false &&
            IsDry(TileAt(map, source.current_position), target.WorldScope);
    }

    /// <summary>寻敌阵位要求受选人物有能接触的脚点，普通点地阵位仍允许瞄向岸外或墙后。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">阵位当前的地面瞄点或人物。</param>
    private static bool CanPlacePattern(Actor source, in ActiveAbilityTarget target) =>
        CanAim(source, target) && (target.Object is not Actor actor ||
            HasFeet(actor) && FootHeight(actor) <= HalfThickness * 2f &&
            IsDry(TileAt(World.world, actor.current_position), target.WorldScope));

    /// <summary>供基础法术登记使用，在实际出手前复核脚下。</summary>
    /// <param name="input">正式入口交付的施术者和定向资料。</param>
    /// <param name="target">正式受理的目标与许可。</param>
    internal static FlowSilverCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f, default, null);

    /// <summary>阵位沿用原术选点条件，再按约定的宽度铺开银带。</summary>
    /// <param name="input">实际施术者。</param>
    /// <param name="target">阵位的目标与许可。</param>
    /// <param name="spread">横向铺开倍率。</param>
    /// <param name="appearance">银带外观。</param>
    /// <param name="targets">同阵已受理的人物。</param>
    private static FlowSilverCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float spread,
        SpellAppearance appearance, SpellPatternTargets targets) =>
        CanAim(input.Source, target) ? new FlowSilverCast(target, spread, appearance, targets) : null;

    /// <summary>冻结原版脚点和选定方向，采集人物前态并放下银团。</summary>
    /// <param name="input">实际来源、方向及攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = SpatialActorPose.Foot(Source);
        forward = (input.Target - origin).normalized;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Iron, damageOrigin: order.RuntimeData.DamageOrigin);
        started = Map.getCurWorldTime();
        CaptureBodies();
        RememberBodies();
        picture = Own(new FlowSilverDrawing(Root, unchecked((int)Id), ribbonAppearance));
        picture.Place(origin, forward);
        Report("流银出手", origin, 0f, forward, kind: EffectEventKind.Released);
        Draw(0f);
    }

    /// <summary>沿两段运动分别找最早接触，停止后仅播放余势并等候受击回执。</summary>
    /// <param name="elapsed">自出手以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= advanced) return;
        if (stoppedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            CaptureBodies();
            float until = Mathf.Min(elapsed, ReachAt);
            if (advanced < OpenAt) Sweep(advanced, Mathf.Min(until, OpenAt), elapsed);
            if (stoppedAt < 0f && until > OpenAt) Sweep(Mathf.Max(advanced, OpenAt), until, elapsed);
            if (stoppedAt < 0f && until >= ReachAt)
                Stop(ReachAt, PoseAt(ReachAt).Tip, "流银力尽", EffectEventKind.Recovering);
            RememberBodies();
        }

        advanced = elapsed;
        float fade = IsGrand ? FlowSilverDrawing.GrandFade : rebound == Vector2.zero ? FoldFade : ObstacleFade;
        if (stoppedAt >= 0f && elapsed >= stoppedAt + fade && !waitingForDamage)
        {
            Report("流银收尽", contact, elapsed, forward, kind: EffectEventKind.Completed, height: contact.z);
            Complete();
            return;
        }
        Draw(elapsed);
    }

    private void Draw(float elapsed) =>
        picture.Draw(PoseAt(stoppedAt >= 0f ? stoppedAt : elapsed), elapsed, stoppedAt, contact, rebound, confirmedHit);

    /// <summary>记录实际停止的时点和位置，使余势与真实接触对齐。</summary>
    /// <param name="at">实际停止时点。</param>
    /// <param name="point">接触面上的实际位置或跑满时的前缘。</param>
    /// <param name="phase">实录中使用的事件名。</param>
    /// <param name="kind">实录事件类型。</param>
    /// <param name="target">发生接触的人物编号。</param>
    private void Stop(float at, Vector3 point, string phase, EffectEventKind kind, long target = 0)
    {
        stoppedAt = at;
        contact = point;
        Report(phase, point, at, forward, target, kind: kind, height: point.z);
    }

    /// <summary>只在首个真实触点排一次普通金伤。</summary>
    /// <param name="id">实际碰到的人物。</param>
    /// <param name="at">首次碰到的时点。</param>
    /// <param name="point">银带实际接触的面。</param>
    private void Strike(long id, float at, Vector3 point)
    {
        Stop(at, point, "流银触足", EffectEventKind.Contact, id);
        waitingForDamage = CombatDamageEffects.QueueContact(damage, id, point, 1f, result =>
        {
            waitingForDamage = false;
            if (cancelled || Map != World.world) return;
            bool hurt = result.HealthLost > 0;
            if (!hurt && result.ShieldAbsorbed <= 0f) return;
            float settledAt = (float)(Map.getCurWorldTime() - started);
            Report(hurt ? "流银受伤" : "流银护盾吸收", point, settledAt, forward, id,
                result.HealthLost, result.ShieldAbsorbed, hurt ? EffectEventKind.Damage : EffectEventKind.Clash,
                strength: hurt ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
            if (!hurt) return;
            confirmedHit = true;
            ReportResult(SpellResultKind.Damage, point, forward, id, result.HealthLost, height: point.z);
        });
        if (waitingForDamage) ribbonTargets?.Mark(id);
    }

    /// <summary>退出后丢弃迟到的受击回执，画布由共用施放回收。</summary>
    protected override void OnCancel() => cancelled = true;
}
