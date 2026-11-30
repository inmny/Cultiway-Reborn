using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一只小光萤送到另一名友人身侧，实际触碰时只恢复一次生命。</summary>
internal sealed class GleamMendCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GleamMend", "element_root/pos",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#F9D894")
        {
            Release = GatherTime,
            Power = true,
            PayOnEffect = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Healed],
            Create = (input, aim, part, look, _) => CanTarget(input.Source, aim)
                ? new GleamMendCast(aim, (Actor)aim.Object, part.Slot.Power, Cost * part.Slot.Power, look)
                : null,
        },
    };

    /// <summary>登记编号、灵力消耗、点选距离及一次最多恢复的生命。</summary>
    internal const string AbilityId = "basic.gleam_mend";
    internal const float Cost = 4f, Range = 4.5f;
    internal const int Heal = 9;

    /// <summary>聚萤、最长飞行各用的世界秒数，以及光萤前端半径。</summary>
    internal const float GatherTime = .12f, FlightTime = .40f, Radius = .11f;

    /// <summary>受理时点选的原版人物、原始身份和动态许可。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>成功触身时最多补的生命及阵法应付的灵力。</summary>
    private readonly int healAmount;
    private readonly float paymentCost;

    /// <summary>两层巨翼的尺寸和展开时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>本次施放的双翼和余光画稿。</summary>
    private GleamMendDrawing drawing;

    /// <summary>实际离手点、当前萤身、来向和确认后的触点，包含离地高度。</summary>
    private Vector3 launch, gleam, forward, touch;

    /// <summary>受术者上一帧的真实身体范围。</summary>
    private AbilityCapsule previousBody;

    /// <summary>已经过的时间、实际离手和停止时点，以及实际恢复量。</summary>
    private float time, released = -1f, stopped = -1f;
    private int healed;

    /// <summary>记住原人物，途中始终只认这次点选。</summary>
    /// <param name="order">正式施放请求。</param>
    /// <param name="recipient">已通过检查的活友人。</param>
    /// <param name="power">该阵位的恢复量倍率，单独施放时为一。</param>
    /// <param name="paymentCost">分位应付的灵力，原术已预付。</param>
    /// <param name="appearance">巨翼绘制设置。</param>
    private GleamMendCast(in ActiveAbilityTarget order, Actor recipient, float power = 1f,
        float paymentCost = 0f, SpellAppearance appearance = default)
    {
        this.order = order;
        this.recipient = recipient;
        recipientData = recipient.data;
        recipientId = recipientData.id;
        healAmount = Mathf.RoundToInt(Heal * power);
        this.paymentCost = paymentCost;
        this.appearance = appearance;
    }

    /// <summary>支付前检查目标是真实在场、尚缺血的另一名近处友人。</summary>
    /// <param name="caster">准备施术的人。</param>
    /// <param name="target">点选对象、阵营和本次许可。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && !caster.isRekt() &&
        target.Object is Actor receiver && receiver.data != null &&
        World.world?.units.get(receiver.data.id) == receiver && CanReach(caster, receiver, target) &&
        receiver.getHealth() < receiver.getMaxHealth();

    /// <summary>从基础法术登记入口创建本次施放，再核对一次受理条件。</summary>
    /// <param name="input">实际施术者所在的原版世界。</param>
    /// <param name="target">本次点选请求。</param>
    internal static GleamMendCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target) ? new GleamMendCast(target, (Actor)target.Object) : null;

    /// <summary>核对现在的敌我、距离和许可，藏在物件里或被抓起的人没有可接触的身位。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">原版目标人物。</param>
    /// <param name="target">本次使用的阵营和许可。</param>
    /// <param name="ability">用于核对世界许可的法术编号。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target, string ability = AbilityId) =>
        receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        !receiver.isInsideSomething() && !receiver.isInMagnet() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(ability, tile));

    /// <summary>在实际施术者身前聚起两翼，整身仍由原版绘制。</summary>
    /// <param name="input">原版受理时的施术者和方向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        forward = input.Right ? Vector3.right : Vector3.left;
        previousBody = ReadBody(recipient);
        Aim();
        drawing = Own(new GleamMendDrawing(Root));
        Note("萤合聚翼", gleam, 0f, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>从上一帧已到的位置推进，成功和空收均在本次施放结束后回收画布。</summary>
    /// <param name="elapsed">自受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float previousTime = time;
        time = elapsed;
        if (stopped < 0f) AdvanceFlight(previousTime);

        if (stopped >= 0f && time - stopped >= GleamMendDrawing.Fade(healed > 0, appearance.Target))
        {
            Note("萤合散尽", touch, time, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>每帧确认原目标，取真实飞行段与同期身体、当前挡面的最早接触。</summary>
    /// <param name="previousTime">上一帧已经画出的位置所处的世界时点。</param>
    private void AdvanceFlight(float previousTime)
    {
        if (recipient.data != recipientData || recipientData.id != recipientId || Map.units.get(recipientId) != recipient ||
            !CanReach(Source, recipient, order))
        {
            Stop("萤合失去目标", gleam, time, EffectEventKind.Interrupted);
            return;
        }
        if (recipient.getHealth() >= recipient.getMaxHealth())
        {
            Stop("萤合提前满血", gleam, time, EffectEventKind.Interrupted);
            return;
        }

        AbilityCapsule body = ReadBody(recipient);
        if (released < 0f)
        {
            Aim();
            previousBody = body;
            if (time < GatherTime) return;
            released = previousTime = time;
            Note("萤合离手", gleam, time, EffectEventKind.Released);
        }

        float travel = Mathf.Clamp01((time - released) / FlightTime);
        Vector3 next = FlightPoint(launch, body, travel);
        Vector3 movement = next - gleam;
        if (movement.sqrMagnitude > .000001f) forward = movement.normalized;
        var from = new AbilityCapsule(0, gleam, gleam, Radius, null);
        var to = new AbilityCapsule(0, next, next, Radius, null);
        float wall = FirstObstruction(from, to, out Vector3 wallPoint, out string wallPhase);

        if (AbilityPairSweep.Find(from, to, previousBody, body, out float hit, out Vector3 point, out _) && hit < wall)
        {
            gleam = Vector3.Lerp(gleam, next, hit);
            Restore(point, Mathf.Lerp(previousTime, time, hit));
        }
        else if (wall <= 1f)
        {
            gleam = Vector3.Lerp(gleam, next, wall);
            Stop(wallPhase, wallPoint, Mathf.Lerp(previousTime, time, wall), EffectEventKind.Clash);
        }
        else
        {
            gleam = next;
            if (travel >= 1f) Stop("萤合飞尽", gleam, time, EffectEventKind.Interrupted);
        }
        previousBody = body;
    }

    /// <summary>从实际脚点和原版体型读这一帧的身体范围。</summary>
    /// <param name="actor">本次点选的人物。</param>
    internal static AbilityCapsule ReadBody(Actor actor) =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);

    /// <summary>朝身体中段飞行，去程向一侧拱起一小段。</summary>
    /// <param name="origin">已经固定的离手点。</param>
    /// <param name="body">此刻受术者的身体边界。</param>
    /// <param name="travel">飞行已经完成的比例。</param>
    internal static Vector3 FlightPoint(Vector3 origin, in AbilityCapsule body, float travel)
    {
        Vector3 centre = Vector3.Lerp(body.A, body.B, .54f);
        Vector2 lead = centre - origin;
        Vector3 side = new Vector3(lead.y, -lead.x, 0f).normalized;
        float bend = Mathf.Sin(Mathf.PI * travel) * Mathf.Min(.34f, lead.magnitude * .24f);
        return Vector3.Lerp(origin, centre, travel) + side * bend + Vector3.forward * bend * .44f;
    }

    /// <summary>离手前取掌侧挂点，距离过近时缩短前伸。</summary>
    private void Aim()
    {
        Vector2 toward = recipient.current_position - Source.current_position;
        if (toward.sqrMagnitude > .0001f) forward = toward.normalized;
        gleam = launch = SpatialActorPose.Hand(Source, forward, Mathf.Min(.34f, toward.magnitude * .33f));
    }

    /// <summary>把原术已经确认的姿态与时点交给双翼画法。</summary>
    private void Draw()
    {
        float clock = stopped < 0f ? time : stopped;
        float travel = released < 0f ? -1f : Mathf.Clamp01((clock - released) / FlightTime);
        drawing.Launch = launch;
        drawing.Draw(gleam, forward, clock, time / GatherTime, travel,
            Mathf.Max(1f, appearance.At(clock, appearance.Seconds)), stopped < 0f ? -1f : time - stopped,
            healed > 0, touch);
    }

    /// <summary>沿实际飞行段检查原版挡格、有效屏障和禁止经过的地块。</summary>
    /// <param name="from">本帧起始萤身。</param>
    /// <param name="to">本帧原定的末态萤身。</param>
    /// <param name="point">最早触及的挡面。</param>
    /// <param name="phase">对应原版地物、屏障或许可的事件名。</param>
    private float FirstObstruction(in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string phase)
    {
        float nearest = ConstructedAbilityService.TryClipCrossBlades(from, to, order.AttackKingdom ?? Source.kingdom,
            Source.id, out float barrier, out point) ? barrier : float.PositiveInfinity;
        phase = "萤合遇屏障";
        float tile = FirstTileObstruction(Map, from, to, TileAllowed, out Vector3 tilePoint, out bool solid);
        if (tile >= nearest) return nearest;
        point = tilePoint;
        phase = solid ? "萤合遇挡面" : "萤合越出许可";
        return tile;
    }

    /// <summary>检查原术编号在该格的作用许可。</summary>
    /// <param name="tile">飞行经过的地块。</param>
    private bool TileAllowed(WorldTile tile) => order.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>在飞行扫过的格子内找最早碰到的实墙、建筑或禁止经过的地块。</summary>
    /// <param name="map">本次施放所在的地图。</param>
    /// <param name="from">本步起始萤身。</param>
    /// <param name="to">本步预计到达的萤身。</param>
    /// <param name="allows">本次法术的地块许可。</param>
    /// <param name="point">首次碰到的真实挡面。</param>
    /// <param name="solid">挡住去路的是地物或地图边缘。</param>
    internal static float FirstTileObstruction(MapBox map, in AbilityCapsule from, in AbilityCapsule to,
        Func<WorldTile, bool> allows, out Vector3 point, out bool solid)
    {
        float nearest = float.PositiveInfinity;
        point = default;
        solid = false;
        Bounds area = AbilityContactIndex.Swept(from, to);
        for (int row = Mathf.CeilToInt(area.min.y) - 1; row <= Mathf.FloorToInt(area.max.y); row++)
        for (int column = Mathf.CeilToInt(area.min.x) - 1; column <= Mathf.FloorToInt(area.max.x); column++)
        {
            WorldTile tile = map.GetTileSimple(column, row);
            bool wall = tile?.Type is not { block: false, wall: false, mountains: false } ||
                tile.top_type is { block: true } or { wall: true } || tile.building?.isAlive() == true;
            if (!wall && allows(tile)) continue;

            Vector3 centre = new(column + .5f, row + .5f, area.center.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, area.extents.z + .01f));
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float at, out _, out _) || at >= nearest) continue;
            nearest = at;
            AbilityBoxContact.Distance(from, to, cell, cell, at, out _, out point);
            solid = wall;
        }
        return nearest;
    }

    /// <summary>只在实际碰身的一拍调用原版生命恢复，按回读增量决定是否亮起触点。</summary>
    /// <param name="point">萤身和友人身体的实际接触点。</param>
    /// <param name="at">本帧内首次接触的世界时点。</param>
    private void Restore(Vector3 point, float at)
    {
        Stop("萤合触身", point, at, EffectEventKind.Contact);
        int before = recipient.getHealth();
        int amount = Mathf.Min(healAmount, recipient.getMaxHealth() - before);
        using var payment = paymentCost > 0f && amount > 0
            ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
        if (amount > 0 && (paymentCost == 0f || payment != null)) recipient.restoreHealth(amount);
        healed = recipient.getHealth() - before;
        if (healed > 0) payment?.Commit();
        Note(healed > 0 ? "萤合实际回血" : "萤合空收", point, at, EffectEventKind.WorldResult, healed);
        if (healed > 0)
            ReportResult(SpellResultKind.Healed, point, forward, recipientId, healed, height: point.z);
    }

    /// <summary>记下已经确认的最后位置，此后只推进余势。</summary>
    /// <param name="phase">停止原因。</param>
    /// <param name="point">实际停下的表面或最后有效位置。</param>
    /// <param name="at">停止的世界时点。</param>
    /// <param name="kind">实录中的事件类别。</param>
    private void Stop(string phase, Vector3 point, float at, EffectEventKind kind)
    {
        stopped = time;
        touch = point;
        Note(phase, point, at, kind);
    }

    /// <summary>实录随原目标编号记录真实触点、离地高度及实际回血量。</summary>
    /// <param name="phase">阶段名。</param>
    /// <param name="point">实际地图位置。</param>
    /// <param name="at">本次施放中的相对时点。</param>
    /// <param name="kind">实录类别。</param>
    /// <param name="amount">原版实际增加的生命。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, int amount = 0) =>
        Report(phase, point, at, forward, recipientId, kind: kind, strength: amount, height: point.z);
}
