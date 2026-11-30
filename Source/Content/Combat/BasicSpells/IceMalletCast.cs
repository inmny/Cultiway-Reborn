using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在身旁凝成厚冰，沿地面推出，先碰到谁就在哪里收槌。</summary>
/// <param name="order">正式受理交来的选点、倍率和世界许可。</param>
/// <param name="widthScale">冰槌横向宽度的倍率。</param>
/// <param name="appearance">冰槌巨相的外形及生长时长。</param>
/// <param name="targets">阵中可以限制同一敌人重复受伤的记录。</param>
internal sealed partial class IceMalletCast(ActiveAbilityTarget order, float widthScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.IceMallet", "skill_modifiers/freeze",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#aeecff")
        {
            Release = ReleaseAt,
            Sequential = true,
            Scale = true,
            Power = true,
            Once = true,
            AimAtEnemies = true,
            CanSelectActor = IsGrounded,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (_, target, part, form, shared) => new IceMalletCast(target, part.Slot.Scale, form, shared),
        },
    };

    /// <summary>基础法术的编号、灵力消耗和最远选点距离。</summary>
    internal const string AbilityId = "basic.ice_mallet";
    internal const float Cost = 4f, Range = 3.4f;

    /// <summary>凝冰、推槌、回身和碎片收完的时间，以世界秒计。</summary>
    internal const float ReleaseAt = .22f, TravelTime = .21f, RecoverAfter = .16f, FinishAfter = .39f;

    /// <summary>推出时的冰槌中心行程，以及普通冰伤和贴地余量。</summary>
    internal const float StartDepth = .85f, EndDepth = 2.88f, BaseDamage = 22f, GroundTolerance = .03f;

    /// <summary>冰身、地影和碎片共用的横向宽度倍率。</summary>
    private readonly float headWidthScale = widthScale;

    /// <summary>巨相扩大画面并延长行进和碎裂供远景辨读，接触始终沿原路线逐帧求取。</summary>
    private readonly SpellAppearance malletAppearance = appearance;
    private bool IsGrand => malletAppearance.Target > 1f;
    private float FlightTime => IsGrand ? .54f : TravelTime;
    private float DebrisTime => IsGrand ? .68f : FinishAfter;

    /// <summary>原版脚点、前方和横向，分别用于固定路线、求接触和绘制。</summary>
    private Vector2 foot, forward, side;

    /// <summary>共用站姿凭据、实际敌我关系和普通伤害资料。</summary>
    private BodyControlLease stance;
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private GetHitEvent damage;

    /// <summary>当前时间、实际停止时点、停止那一帧的时间，以及最后的真实接触。</summary>
    private float time, stopAt = -1f, stopFrame;
    private AbilityCapsule stoppedShape;
    private Vector3 contact;
    private bool broken, pendingDamage;
    private IceMalletDrawing drawing;

    /// <summary>选点定向，来源须站在允许施放的地面。可以瞄向墙格。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">共用入口提交的实际选点。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !IsGrounded(source) ||
            target.Object != null || target.WorldScope?.IsValid() == false) return false;

        Vector2 aim = target.Position;
        float distance = (aim - source.current_position).sqrMagnitude;
        if (!(distance > .000001f && distance <= Range * Range)) return false;

        WorldTile start = TileAt(map, source.current_position);
        return Allows(start, target.WorldScope) && OpenGround(start) && Allows(TileAt(map, aim), target.WorldScope);
    }

    /// <summary>基础法术登记用的创建入口，拒绝时沿用共用入口的退款。</summary>
    /// <param name="input">实际施术者和瞄准方向。</param>
    /// <param name="target">原版选点及其范围许可。</param>
    internal static IceMalletCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAim(input.Source, target) ? new IceMalletCast(target) : null;

    /// <summary>锁定脚下和实际出手方向，保留原版整身贴图。</summary>
    /// <param name="input">来源、地图选点与可选攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = Source.current_position;
        forward = (input.Target - foot).normalized;
        side = new Vector2(-forward.y, forward.x);
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;

        Own(stance);
        Source.stopMovement();
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Ice, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new IceMalletDrawing(Root, (int)Id, malletAppearance));
        CaptureBodies();
        Vector3 start = ShapeAt(0f).A;
        Report("冰槌凝成", start, 0f, forward, kind: EffectEventKind.Preparing, height: start.z);
    }

    /// <summary>先推进凝冰与一次扫掠，再回身、等待普通受击结算并收尽画面。</summary>
    /// <param name="elapsed">本次施放已经经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stopAt < 0f)
        {
            if (stance?.IsHeld != true || !IsGrounded(Source) || order.WorldScope?.IsValid() == false ||
                (Source.current_position - foot).sqrMagnitude > .15f * .15f)
            {
                Report("冰槌中断", foot, elapsed, forward, kind: EffectEventKind.Interrupted);
                Cancel();
                return;
            }

            CaptureBodies();
            if (time < ReleaseAt)
                CheckFormingIce(time, Mathf.Min(elapsed, ReleaseAt), elapsed);

            if (stopAt < 0f && elapsed >= ReleaseAt)
            {
                if (time < ReleaseAt)
                {
                    Vector3 release = ShapeAt(ReleaseAt).A;
                    Report("冰槌推出", release, ReleaseAt, forward, kind: EffectEventKind.Released, height: release.z);
                }
                float end = Mathf.Min(elapsed, ReleaseAt + FlightTime);
                Sweep(Mathf.Max(time, ReleaseAt), end, elapsed);
                if (stopAt < 0f && end >= ReleaseAt + FlightTime)
                {
                    var shape = ShapeAt(end);
                    Stop(shape, shape.A, end, elapsed, "冰槌挥空", EffectEventKind.Recovering);
                }
            }
        }
        time = elapsed;

        float after = stopAt >= 0f ? elapsed - stopFrame : -1f;
        if (after >= RecoverAfter && stance.IsHeld)
        {
            stance.Dispose();
            Report("冰槌回身", foot, elapsed, forward, kind: EffectEventKind.Recovering);
        }
        if (after >= DebrisTime && !pendingDamage)
        {
            Report("冰槌散尽", contact, elapsed, forward, kind: EffectEventKind.Completed, height: contact.z);
            Complete();
            return;
        }
        var painted = after < 0f ? ShapeAt(elapsed) : stoppedShape;
        drawing.Draw(foot, forward, headWidthScale, painted, elapsed, after, stopAt, contact, broken,
            FlightTime, DebrisTime);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && stance?.IsHeld == true &&
        IceMalletDrawing.PaintCaster(renderer, forward, time, stopAt < 0f ? 0f : time - stopFrame);

    /// <summary>在实际触面停住冰槌。结算和破裂余形共用这一处坐标。</summary>
    /// <param name="shape">停止时的完整冰槌边界。</param>
    /// <param name="point">实际接触点，挥空时为停止位置。</param>
    /// <param name="at">扫掠求得的实际时点。</param>
    /// <param name="elapsed">原版确认结果的这一帧。</param>
    /// <param name="phase">游戏实录中的停止原因。</param>
    /// <param name="kind">实录事件类别。</param>
    /// <param name="target">实际碰到的人物或墙格编号。</param>
    private void Stop(in AbilityCapsule shape, Vector3 point, float at, float elapsed, string phase,
        EffectEventKind kind, long target = 0)
    {
        stoppedShape = shape;
        contact = point;
        stopAt = at;
        stopFrame = elapsed;
        broken = kind is EffectEventKind.Contact or EffectEventKind.Clash;
        Report(phase, point, at, forward, target, kind: kind, height: point.z);
    }

    /// <summary>唯一接触人进入普通冰伤队列，并从正式回执取得实际扣血或护盾量。</summary>
    /// <param name="target">第一个有效敌人。</param>
    private void Strike(long target)
    {
        if (targets?.CanAffect(target) == false)
        {
            Report("冰槌同阵免伤", contact, stopAt, forward, target, kind: EffectEventKind.Clash, height: contact.z);
            return;
        }
        pendingDamage = CombatDamageEffects.QueueContact(damage, target, contact, 1f, result =>
        {
            pendingDamage = false;
            if (World.world != Map) return;
            if (result.HealthLost > 0)
            {
                targets?.Mark(target);
                ReportResult(SpellResultKind.Damage, contact, forward, target, result.HealthLost, height: contact.z);
                Report("冰槌受伤", contact, stopAt, forward, target, result.HealthLost, result.ShieldAbsorbed,
                    EffectEventKind.Damage, height: contact.z);
            }
            else if (result.ShieldAbsorbed > 0f)
                Report("冰槌护盾吸收", contact, stopAt, forward, target, shield: result.ShieldAbsorbed,
                    kind: EffectEventKind.Clash, height: contact.z);
        });
    }

    /// <summary>排除飞行、离地、乘船与藏在物体内的原版人物。</summary>
    /// <param name="actor">实际施术者或候选敌人。</param>
    internal static bool IsGrounded(Actor actor) =>
        actor.position_height <= GroundTolerance && !actor.isInAir() && !actor.asset.is_boat && !actor.isInsideSomething();

    /// <summary>从世界坐标取原版格子。</summary>
    /// <param name="map">本次施放所在的原版地图。</param>
    /// <param name="point">需要检查的脚点或触点。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>格子须存在并属于本次任务许可。</summary>
    /// <param name="tile">实际格子。</param>
    /// <param name="scope">可选的任务范围。</param>
    private static bool Allows(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && scope?.Allows(AbilityId, tile) != false;

    /// <summary>只允许原版可通行的地面承载冰槌行程。</summary>
    /// <param name="tile">脚下或扫过的地图格。</param>
    internal static bool OpenGround(WorldTile tile) =>
        tile?.Type is { ground: true, liquid: false, lava: false, block: false, wall: false, mountains: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) && tile.building?.isAlive() != true;
}
