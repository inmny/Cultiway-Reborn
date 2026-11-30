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

/// <summary>一枚矮火沿点选方向走短段，压过折点后转一次，遇到首个敌身或挡面就收住。</summary>
/// <param name="order">正式点选的攻击归属、伤害倍率和地块许可。</param>
/// <param name="scale">两段射程和火舌实际宽度的倍率。</param>
/// <param name="appearance">火焰在路途上长高的幅度和时间。</param>
internal sealed partial class FlameElbowCast(ActiveAbilityTarget order, float scale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FlameElbow", "element_root/fire",
        Cost, Range, 0f,
        Create, ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#ff9659")
        {
            Release = ReleaseAt,
            Sequential = true,
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, aim, part, look, _) => BodyControlState.IsBusy(input.Source.id, BodyOccupancy.Stance)
                ? null : new FlameElbowCast(aim, part.Slot.Scale, look),
            GroundContact = true,
            Results = [SpellResultKind.Damage, SpellResultKind.GroundContact]
        },
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.flame_elbow";

    /// <summary>消耗灵力、可点选距离，以及经过普通减伤前的一次火伤。</summary>
    internal const float Cost = 4f, Range = 3f, BaseDamage = 18f;

    /// <summary>从身前出焰，矮火圆头在地图上走完两段。</summary>
    internal const float Lead = .24f, Lift = .39f, Radius = .22f, InboundReach = 1.60f, OutboundReach = 1.10f;

    /// <summary>出焰、实际抵达折点、火舌重新展开和自然路尽的时间。</summary>
    internal const float ReleaseAt = .14f, TurnAt = .38f, LeaveAt = .445f, ReachAt = .62f, GrandFall = .54f;

    /// <summary>火舌在第一段收短的起点、人物回正和末端余屑散尽的时间。</summary>
    internal const float PinchAt = .33f, RecoverAt = .54f, Fade = .19f;

    /// <summary>当前和上一帧的实际敌身边界。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>人物脚位、出焰口、真实折点和自然路尽点。</summary>
    private Vector3 foot, mouth, elbow, end;

    /// <summary>起手来向、折后方向和当前真正用过的来向。</summary>
    private Vector2 inbound, outbound, direction;

    /// <summary>原版整身朝向、是否真正到折点和是否在等受击回执。</summary>
    private bool facingRight, turned, waitingForDamage, interrupted;

    /// <summary>人物控制、当前画层和实际短火舌的位置。</summary>
    private BodyControlLease stance;
    private FlameElbowDrawing drawing;
    private AbilityCapsule flame;

    /// <summary>本次选敌和一次普通火伤的资料。</summary>
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>推进过的时点及实际结束的位置、方向和时点。</summary>
    private float time, stopAt = float.PositiveInfinity;
    private Contact stop;

    /// <summary>折线两段的距离。放大的折焰仍从原来的出焰口发射。</summary>
    private float RouteScale => ScaleRoute(scale);
    internal static float ScaleRoute(float scale) => scale + 2.5f * Mathf.Pow(Mathf.Max(0f, scale - 1f), 2f);

    /// <summary>折住、继续冲出和停住时共用的实际火舌宽度。</summary>
    private float FlameRadius => ScaleRadius(scale);
    internal static float ScaleRadius(float scale) => Radius * (scale + 2f * Mathf.Clamp01(scale - 1f));

    /// <summary>大火檐要先低伏再退出，人物仍按原时点回身。</summary>
    private float FadeTime => appearance.Target > 1f ? GrandFall : Fade;

    /// <summary>供基础法术登记，受理前确认能使用原版整身动作。</summary>
    /// <param name="input">正式入口提供的施术者和选点。</param>
    /// <param name="order">本次正式点选请求。</param>
    internal static FlameElbowCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        BodyControlState.IsBusy(input.Source.id, BodyOccupancy.Stance) ? null : new FlameElbowCast(order);

    /// <summary>锁定原版脚下和两段方向，准备普通火伤及首帧身体边界。</summary>
    /// <param name="input">本次真正被受理的施放要求。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = SpatialActorPose.Foot(Source);
        Vector2 originalFacing = Source.flip ? Vector2.right : Vector2.left;
        Vector2 aim = input.Target - (Vector2)foot;
        direction = inbound = aim.sqrMagnitude > .0001f ? aim.normalized : originalFacing;
        facingRight = Mathf.Abs(inbound.x) > .02f ? inbound.x > 0f : Source.flip;
        outbound = TurnDirection(inbound, Source.flip);

        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, inbound);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();

        mouth = foot + (Vector3)(inbound * Lead) + Vector3.forward * Lift;
        elbow = mouth + (Vector3)(inbound * (InboundReach * RouteScale));
        end = elbow + (Vector3)(outbound * (OutboundReach * RouteScale));
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Fire, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new FlameElbowDrawing(Root, foot, unchecked((int)Id), appearance, scale));
        CaptureBodies();
        RememberBodies();
        Note("折焰蓄势", mouth, 0f, EffectEventKind.Preparing);
    }

    internal static Vector2 TurnDirection(Vector2 inbound, bool right)
    {
        bool facesRight = Mathf.Abs(inbound.x) > .02f ? inbound.x > 0f : right;
        float side = Mathf.Abs(inbound.y) > .02f ? Mathf.Sign((right ? 1f : -1f) * inbound.y) : facesRight ? -1f : 1f;
        return new Vector2(-inbound.y, inbound.x) * side;
    }

    /// <summary>先沿真实先后推进火舌，再归还人物控制和更新画面。</summary>
    /// <param name="elapsed">从正式受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false || time < RecoverAt &&
            (stance?.IsHeld != true || (SpatialActorPose.Foot(Source) - foot).sqrMagnitude > .0225f))
        {
            Cancel();
            return;
        }

        if (float.IsPositiveInfinity(stopAt))
        {
            CaptureBodies();
            if (elapsed >= ReleaseAt) Travel(elapsed);
            if (float.IsPositiveInfinity(stopAt)) RememberBodies();
        }

        if (time < RecoverAt && elapsed >= RecoverAt)
        {
            stance.Dispose();
            Report("折焰回身", foot, RecoverAt, inbound, kind: EffectEventKind.Recovering, height: foot.z);
        }
        time = elapsed;
        float finishAt = Mathf.Max(RecoverAt, stopAt + FadeTime);
        if (elapsed >= finishAt && !waitingForDamage)
        {
            Note("折焰散尽", stop.Point, finishAt, EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(mouth, elbow, inbound, direction, flame, turned, stop, stopAt, elapsed);
    }

    /// <summary>到达折点才换向。一帧跨过折点时，分开扫完来路、压焰和去路。</summary>
    /// <param name="elapsed">本帧的真实世界时点。</param>
    private void Travel(float elapsed)
    {
        float radius = FlameRadius;
        var folded = new AbilityCapsule(0, elbow, elbow, radius, null);
        if (time < ReleaseAt) Note("折焰出手", mouth, ReleaseAt, EffectEventKind.Released);
        if (!turned)
        {
            Vector3 nearElbow = Vector3.Lerp(mouth, elbow, Mathf.InverseLerp(ReleaseAt, TurnAt, PinchAt));
            var opened = new AbilityCapsule(0, mouth, mouth, radius, null);
            var stretchedIn = new AbilityCapsule(0, nearElbow, nearElbow - (Vector3)(inbound * (.35f * scale)), radius, null);
            Sweep(ReleaseAt, PinchAt, opened, stretchedIn, elapsed);
            Sweep(PinchAt, TurnAt, stretchedIn, folded, elapsed);
            if (!float.IsPositiveInfinity(stopAt) || elapsed < TurnAt) return;
            turned = true;
            direction = outbound;
            Note("折焰转点", elbow, TurnAt, EffectEventKind.Marker);
        }

        Sweep(TurnAt, LeaveAt, folded, folded, elapsed);
        var stretched = new AbilityCapsule(0, end, end - (Vector3)(outbound * (.39f * scale)), radius, null);
        Sweep(LeaveAt, ReachAt, folded, stretched, elapsed);
        if (elapsed >= ReachAt && float.IsPositiveInfinity(stopAt))
            Stop(new Contact(1f, end, default, End.Range), ReachAt);
    }

    /// <summary>从实际首次触点收火。只有触敌才交付普通火伤。</summary>
    /// <param name="contact">最先接触的表面或自然末点。</param>
    /// <param name="at">真正收住的施放秒数。</param>
    private void Stop(Contact contact, float at)
    {
        stop = contact;
        stopAt = at;
        if (contact.Kind == End.Enemy)
        {
            Report("折焰触敌", contact.Point, at, direction, contact.Target, kind: EffectEventKind.Contact,
                height: contact.Point.z);
            waitingForDamage = CombatDamageEffects.QueueContact(damage, contact.Target, contact.Point, 1f, Settle);
            if (!waitingForDamage) Note("折焰未结算", contact.Point, at, EffectEventKind.WorldResult);
            return;
        }

        string phase = contact.Kind switch
        {
            End.Wall => "折焰墙挡",
            End.Barrier => "折焰屏障挡",
            End.Boundary => "折焰边界挡",
            _ => "折焰路尽"
        };
        Note(phase, contact.Point, at, contact.Kind == End.Range ? EffectEventKind.WorldResult : EffectEventKind.Clash);
        if (contact.Kind == End.Range && TileAt(contact.Point) is { Type: { liquid: false, lava: false } })
        {
            // 走完两段才把末端余焰落到地上。提前碰到敌身或挡面时没有这处火种。
            Vector2 ground = contact.Point;
            ReportResult(SpellResultKind.GroundContact, ground, direction);
        }
    }

    /// <summary>用一次正式受击回执区分扣血、人物护盾吸收和未伤。</summary>
    /// <param name="result">正常受击系统的结算结果。</param>
    private void Settle(DamageSettlement result)
    {
        waitingForDamage = false;
        if (interrupted || Map != World.world) return;
        bool hurt = result.HealthLost > 0, absorbed = result.ShieldAbsorbed > 0f;
        if (hurt) ReportResult(SpellResultKind.Damage, stop.Point, direction, stop.Target, result.HealthLost, height: stop.Point.z);
        Report(hurt ? "折焰火伤" : absorbed ? "折焰护盾吸收" : "折焰触而未伤",
            stop.Point, stopAt, direction, stop.Target, result.HealthLost, result.ShieldAbsorbed,
            hurt ? EffectEventKind.Damage : absorbed ? EffectEventKind.Clash : EffectEventKind.WorldResult,
            height: stop.Point.z, strength: hurt ? result.HealthLost : result.ShieldAbsorbed);
    }

    /// <summary>沿出手方向收身、前送并回正，使用原版整身贴图和原版脚位。</summary>
    /// <param name="actor">当前绘制的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || stance?.IsHeld != true || renderer.sprite == null) return false;
        return PaintCaster(renderer, inbound, time, facingRight);
    }

    internal static bool PaintCaster(SpriteRenderer renderer, Vector2 inbound, float time, bool facingRight)
    {
        if (renderer.sprite == null) return false;
        float tuck = Mathf.SmoothStep(0f, 1f, time / ReleaseAt) *
            (1f - Mathf.InverseLerp(ReleaseAt, ReleaseAt + .06f, time));
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ReleaseAt - .025f, ReleaseAt + .055f, time)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.23f, RecoverAt, time)));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        Vector3 shift = (Vector3)inbound * (.18f * push - .10f * tuck) - Vector3.forward * (.06f * tuck);
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .59f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: facingRight);
        return true;
    }

    /// <summary>中断时记下真实停处，人物和图层由共同施放入口回收。</summary>
    protected override void OnCancel()
    {
        interrupted = !Finished;
        if (interrupted && drawing != null && Map == World.world)
            Note("折焰中断", time < ReleaseAt ? mouth : flame.A, time, EffectEventKind.Interrupted);
    }

    /// <summary>保存实录所用的坐标、时点、离地高度和方向。</summary>
    /// <param name="phase">实录事件名。</param>
    /// <param name="point">火舌或人物的实际位置。</param>
    /// <param name="at">本次施放已经经过的世界秒数。</param>
    /// <param name="kind">对应的实录事件类别。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind) =>
        Report(phase, point, at, direction, kind: kind, height: point.z);
}
