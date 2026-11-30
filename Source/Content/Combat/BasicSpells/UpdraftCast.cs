using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从点选敌人的实际脚下聚风，只送一次向上的共用受力。</summary>
/// <param name="order">正式入口交付的点选人物、攻击阵营和地块许可。</param>
/// <param name="appearance">仅影响风柱画面的大小和增长时间。</param>
internal sealed class UpdraftCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.Updraft", "skills/purification_wave",
        Cost, Range, 0f, target => new UpdraftCast(target), ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#B1D8CC")
        {
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = GatherTime,
            Effect = GatherTime,
            Results = [SpellResultKind.GroundContact],
            Create = (_, aim, _, look, _) => new UpdraftCast(aim, look),
        },
    };

    /// <summary>登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.updraft";
    internal const float Cost = 5f, Range = 3.8f;

    /// <summary>默认作用量的升高上限、最低可见升高及最长起落时间。</summary>
    private const float Lift = .50f, MinLift = .06f, MaxFlight = .45f;

    /// <summary>聚风和落地余尘的世界秒数，以及风柱开始收口的起落进度。</summary>
    internal const float GatherTime = .12f, DustTime = .12f;
    private const float WindFoldsAt = .53f;

    /// <summary>远景风带从真实落地点散完，原术仍按短尘收势。</summary>
    private float LandingDustTime => appearance.Target > 1f ? .32f : DustTime;

    /// <summary>点选身份固定，防止对象池换人后跟错。</summary>
    private readonly Actor target = order.Object as Actor;
    private ActorData targetData;
    private long targetId;

    /// <summary>出手前跟随实际脚点，出手后固定在送力位置。</summary>
    private Vector2 foot;
    /// <summary>出手时从施术者指向风柱的平面方向，供实际落地接续使用。</summary>
    private Vector2 releaseDirection;
    private float width;
    private UpdraftDrawing drawing;

    /// <summary>本次时钟、预计起落时长和已经实测到的最高处。</summary>
    private float time, releasedAt = -1f, landedAt = -1f, flightTime, peak;
    private float previousSpeed;
    private bool folded;

    /// <summary>送出的风交给共用受力，即使施术者离开也沿原轨迹落地。</summary>
    protected override bool SurvivesSource => releasedAt >= 0f;

    /// <summary>供公共入口在支付前核对点选人物和实际起跳条件。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">指定人物和本次任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        TryPlan(source, request, out _, out _);

    /// <summary>先查点选和脚下支撑，再按共用重力与抗力求本次向上初速。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">指定人物和本次任务许可。</param>
    /// <param name="speed">受理后的世界竖直速度。</param>
    /// <param name="airTime">在当前重力下预计起落所需的世界秒数。</param>
    internal static bool TryPlan(Actor source, in ActiveAbilityTarget request, out float speed, out float airTime)
    {
        speed = airTime = 0f;
        if (source?.data == null || request.Object is not Actor { data: not null, asset: not null } actor ||
            actor.isRekt() || actor.under_forces || actor.position_height != 0f || IsOccupied(actor) ||
            actor.isImmovable() || actor.mustAvoidGround() || actor.asset.is_boat ||
            !actor.asset.can_be_moved_by_powers ||
            !((actor.current_position - source.current_position).sqrMagnitude <= Range * Range) ||
            !SkillTargetRelationResolver.IsHostile(source, actor, request.AttackKingdom)) return false;

        Vector2 point = actor.current_position;
        WorldTile tile = TileAt(point);
        if (!HasGround(tile) || request.WorldScope is { } scope &&
            (!scope.IsValid() || !scope.Allows(AbilityId, tile))) return false;

        float massGravity = Mathf.Min(actor.stats["mass"] * SimGlobals.m.gravity, 20f);
        if (!(massGravity > 0f)) return false;
        float gravity = .3f * massGravity * massGravity;
        float resistance = Mathf.Clamp01(actor.GetExtend().ForceResponseScale(source));
        float lift = Mathf.Min(Lift * resistance * request.RuntimeData.ResolveEffectScale(),
            gravity * MaxFlight * MaxFlight / 8f);
        if (!(lift >= MinLift)) return false;

        float ground = ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f;
        Vector3 root = new(point.x, point.y, ground);
        float bodyHeight = SpatialActorPose.Height(actor);
        float? ceiling = BodyLocomotion.CeilingHeight?.Invoke(root, bodyHeight * .16f, ground + bodyHeight * 1.04f);
        if (ceiling < ground + bodyHeight * 1.04f + lift) return false;

        speed = Mathf.Sqrt(2f * gravity * lift);
        airTime = 2f * speed / gravity;
        return true;
    }

    /// <summary>在原版足点留下聚风，留出一拍让玩家看到这次选中的人。</summary>
    /// <param name="input">共用施放入口交付的坐标。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = input.Target;
        if (!CanTarget(Source, order)) return;

        targetData = target.data;
        targetId = target.id;
        foot = SpatialActorPose.Foot(target);
        width = Mathf.Clamp(SpatialActorPose.Height(target) * .39f, .43f, .64f);
        drawing = Own(new UpdraftDrawing(Root, appearance));
        Note("升风起势", EffectEventKind.Preparing);
        drawing.Gather(foot, width, 0f, 0f);
    }

    /// <summary>在出手再次核对站稳条件，只结算一次。随后读取实际起落并收回画面。</summary>
    /// <param name="elapsed">施放后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (landedAt >= 0f)
        {
            if (time - landedAt >= LandingDustTime)
            {
                Note("升风散尽", EffectEventKind.Completed);
                Complete();
            }
            else drawing.Dust(foot, width, (time - landedAt) / LandingDustTime);
            return;
        }

        if (drawing == null || target.data != targetData || !target.isAlive() || target.isRekt())
        {
            Cancel();
            return;
        }

        if (releasedAt < 0f)
        {
            if (!TryPlan(Source, order, out float speed, out flightTime))
            {
                Cancel();
                return;
            }

            foot = SpatialActorPose.Foot(target);
            if (time < GatherTime)
            {
                drawing.Gather(foot, width, time / GatherTime, time);
                return;
            }

            ConstructedActorImpulse.BeginDirected(target, Vector3.forward * speed, 0f, ConstructedAbilityService.BodyTerrain);
            if (!ConstructedActorImpulse.Owns(target))
            {
                Cancel();
                return;
            }

            releasedAt = time;
            releaseDirection = (foot - (Vector2)Source.current_position).normalized;
            previousSpeed = speed;
            Note("升风出手", EffectEventKind.Released);
        }

        ObserveFlight();
    }

    /// <summary>只跟随这次向上的受力形状，后续接管时立即收画面。</summary>
    private void ObserveFlight()
    {
        float height = target.position_height;
        float progress = Mathf.Clamp01((time - releasedAt) / flightTime);
        if (IsOccupied(target) || !HasGround(TileAt(foot)) ||
            (target.current_position - foot).sqrMagnitude > .000001f)
        {
            Cancel();
            return;
        }

        if (!target.under_forces && height == 0f && peak > 0f)
        {
            FoldWind(0f);
            foot = SpatialActorPose.Foot(target);
            landedAt = time;
            Note("升风落地", EffectEventKind.WorldResult, strength: peak);
            ReportResult(SpellResultKind.GroundContact, foot, releaseDirection, targetId, peak);
            drawing.Dust(foot, width, 0f);
            return;
        }

        Vector3 velocity = ConstructedActorImpulse.Velocity(target);
        if (!ConstructedActorImpulse.Owns(target) || (Vector2)velocity != Vector2.zero ||
            velocity.z > previousSpeed + .001f || time - releasedAt > flightTime + .12f)
        {
            Cancel();
            return;
        }

        previousSpeed = velocity.z;
        if (peak == 0f && height > 0f) Note("升风离地", EffectEventKind.WorldResult, height);
        peak = Mathf.Max(peak, height);
        if (progress >= WindFoldsAt) FoldWind(height);
        drawing.Flight(foot, width, height, progress, time);
    }

    /// <summary>风柱先于落地收拢，投影留到实际接地。</summary>
    /// <param name="height">收风时实际脚高。</param>
    private void FoldWind(float height)
    {
        if (folded) return;
        folded = true;
        Note("升风收风", EffectEventKind.Recovering, height);
    }

    /// <summary>飞行、昏迷及已有强制身体动作都让当前法术让路。</summary>
    /// <param name="actor">正在检查的受术者。</param>
    internal static bool IsOccupied(Actor actor) =>
        actor.isInAir() || actor.isInsideSomething() || actor.is_unconscious ||
        actor.stats.hasTag(ActorControlTags.Staggered) || BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance);

    /// <summary>从实际脚点所在的世界格读取原版材质。</summary>
    /// <param name="point">人物脚点。</param>
    internal static WorldTile TileAt(Vector2 point) =>
        World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>只使用有支撑、能站立且不会因落地触发地表伤害的格子。</summary>
    /// <param name="tile">脚点所在的地块。</param>
    internal static bool HasGround(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false,
            lava: false, damage_units: false, walk_multiplier: > 0f } && !tile.isOnFire();

    /// <summary>临时画层交给共用入口回收，人物速度与后来的控制仍由其各自入口负责。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world) Note("升风中断", EffectEventKind.Interrupted, peak);
    }

    /// <summary>记录真实脚点和当时的离地高度，落地时另附本次实测峰值。</summary>
    /// <param name="phase">录像里可见的阶段名。</param>
    /// <param name="kind">阶段对应的事件类别。</param>
    /// <param name="height">脚底距地面的高度。</param>
    /// <param name="strength">落地时传入实测最高值。</param>
    private void Note(string phase, EffectEventKind kind, float height = 0f, float? strength = null) =>
        Report(phase, foot, time, Vector2.zero, targetId, kind: kind, strength: strength, height: height);
}
