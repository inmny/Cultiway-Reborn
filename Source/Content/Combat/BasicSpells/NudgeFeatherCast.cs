using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将近身风翎送到一名离地敌人的身前，接触时接续一次原版横向受力。</summary>
/// <param name="order">本次点选的人物、阵营与地块许可。</param>
/// <param name="brake">折翎抵住来势，最多抵消一份原术作用量。</param>
/// <param name="appearance">巨翎张开的大小及所需时间。</param>
internal sealed class NudgeFeatherCast(ActiveAbilityTarget order, bool brake = false,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.NudgeFeather", "skills/purification_wave",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#A3DDD4")
        {
            Effect = Travel,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Arrived],
            Create = (input, aim, part, look, _) => CanTarget(input.Source, aim)
                ? new NudgeFeatherCast(aim, part.Slot.Primary, look) : null,
        },
    };

    /// <summary>登记编号、灵力消耗和水平点选距离。</summary>
    internal const string AbilityId = "basic.nudge_feather";
    internal const float Cost = 4f, Range = 3.4f;

    /// <summary>送翎、卷边的世界秒数，以及一次追加的水平世界速度。</summary>
    internal const float Travel = .19f, Fade = .19f, NudgeSpeed = 2.25f;
    internal const float GrandFade = .42f;

    /// <summary>记住点选身份，经过其他人物时也只认这一人。</summary>
    private readonly Actor target = (Actor)order.Object;
    private readonly ActorData targetData = ((Actor)order.Object).data;
    private readonly long targetId = ((Actor)order.Object).id;

    /// <summary>风翎离手时的原点和朝向、最后画过的位置及人物身前的接触尺度。</summary>
    private Vector3 origin, tip;
    private Vector2 direction;
    private float contactHeight, width;
    private NudgeFeatherDrawing drawing;

    /// <summary>施放时钟、唯一的结算时点及已确认的结果。</summary>
    private float time, resolvedAt = -1f;
    private bool hit;

    /// <summary>巨翎需要多留几拍，让高处的长羽逐段折落。</summary>
    private bool Grand => appearance.NeedsScaleDrawing;

    /// <summary>已经散开的卷边可自行收完。</summary>
    protected override bool SurvivesSource => resolvedAt >= 0f;

    /// <summary>支付前检查选敌、距离、地块及仍由原版推动的离地状态。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">人物及本次地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && request.Object is Actor { data: not null } actor &&
        InRange(source, actor) && SkillTargetRelationResolver.IsHostile(source, actor, request.AttackKingdom) &&
        Allows(World.world, request, actor.current_position) && CanNudge(actor);

    /// <summary>供基础法术登记使用。</summary>
    /// <param name="input">共用入口交付的施放资料。</param>
    /// <param name="request">实际点选。</param>
    internal static NudgeFeatherCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        CanTarget(input.Source, request) ? new NudgeFeatherCast(request) : null;

    /// <summary>固定从出手处向点选对象拨出的方向，收起的羽尖从身前升起。</summary>
    /// <param name="input">共用入口交付的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Vector2 offset = target.current_position - Source.current_position;
        direction = offset.sqrMagnitude > .0001f ? offset.normalized : Source.flip ? Vector2.right : Vector2.left;
        origin = ReadOrigin(Source, direction, offset.magnitude);
        tip = origin;
        float height = SpatialActorPose.Height(target);
        contactHeight = height * .36f;
        width = Mathf.Clamp(height * 1.04f, .98f, 1.42f);
        drawing = Own(new NudgeFeatherDrawing(Root, Grand));
        Note("拨翎起势", EffectEventKind.Preparing);
        DrawFlight(0f, false);
    }

    internal static Vector3 ReadOrigin(Actor source, Vector2 direction, float distance) =>
        SpatialActorPose.Hand(source, direction, Mathf.Min(.32f, distance * .3f));

    internal static Vector3 FlightPoint(Vector3 origin, Vector3 touch, float progress)
    {
        Vector3 point = Vector3.Lerp(origin, touch, progress * (2f - progress));
        point.z = Mathf.Lerp(origin.z, touch.z, Mathf.SmoothStep(0f, 1f, progress));
        return point;
    }

    /// <summary>先核实点选对象仍可触及，再推进羽尖，最后只结算一次接触。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt >= 0f)
        {
            float age = (time - resolvedAt) / (Grand ? GrandFade : Fade);
            if (age < 1f) DrawFold(age);
            else
            {
                Note("拨翎散尽", EffectEventKind.Completed);
                Complete();
            }
            return;
        }

        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }
        if (target.data != targetData || target.id != targetId || !InRange(Source, target) ||
            !SkillTargetRelationResolver.IsHostile(Source, target, order.AttackKingdom) ||
            !Allows(Map, order, target.current_position))
        {
            Resolve(tip, "拨翎目标失效空收", EffectEventKind.Recovering);
            return;
        }

        Vector3 foot = SpatialActorPose.Foot(target);
        bool grounded = OnGround(target);
        Vector3 touch = grounded ? foot : foot + Vector3.forward * contactHeight;
        float progress = Mathf.Clamp01(elapsed / Travel);
        Vector3 next = FlightPoint(origin, touch, progress);
        if (FirstWall(Map, tip, grounded ? foot : next, out Vector3 wall))
            Resolve(wall, "拨翎遇墙截住", EffectEventKind.Clash);
        else if (grounded)
            Resolve(foot, "拨翎提前落地空收", EffectEventKind.Recovering);
        else if (!CanNudge(target))
            Resolve(tip, "拨翎受力失效空收", EffectEventKind.Recovering);
        else if (progress >= 1f)
            Strike(touch);
        else
        {
            tip = next;
            DrawFlight(progress, false);
        }
    }

    /// <summary>用原版当前倍率叠加水平速度，保留竖向速度、重力、落地回调和已有控制。</summary>
    /// <param name="touch">短翎此刻的真实接触位置。</param>
    private void Strike(Vector3 touch)
    {
        float amount = Nudge(Map, target, direction, brake, out Vector2 nudged, out bool blocked);
        if (amount <= 0f)
        {
            Resolve(touch, blocked ? "拨翎横拨遇墙截住" : "拨翎无横势空收",
                blocked ? EffectEventKind.Clash : EffectEventKind.Recovering);
            return;
        }
        direction = nudged;
        Resolve(touch, brake ? "拨翎卸势" : "拨翎命中", EffectEventKind.Contact, amount);
        ReportResult(SpellResultKind.Arrived, touch, direction, targetId, amount, height: touch.z);
    }

    internal static float Nudge(MapBox map, Actor target, Vector2 direction, bool brake, out Vector2 nudged, out bool blocked)
    {
        nudged = direction;
        blocked = false;
        Vector2 before = (Vector2)target.velocity * target.velocity_speed;
        Vector2 nudge = direction * NudgeSpeed;
        if (brake)
        {
            if (before.sqrMagnitude < .01f) return 0f;
            nudge = -Vector2.ClampMagnitude(before, NudgeSpeed);
        }
        Vector2 after = before + nudge;
        blocked = WouldSkipWall(map, target, after);
        if (blocked) return 0f;

        if (target.velocity_speed == 0f) target.velocity_speed = 1f;
        target.velocity.x = after.x / target.velocity_speed;
        target.velocity.y = after.y / target.velocity_speed;
        Vector2 change = (Vector2)target.velocity * target.velocity_speed - before;
        if (brake) nudged = nudge.normalized;
        return Vector2.Dot(change, nudged);
    }

    /// <summary>检查下一原版受力步会不会越过一面墙。落点仍在阻挡格内时交给原版反弹。</summary>
    /// <param name="speed">拟叠加后的水平世界速度。</param>
    private static bool WouldSkipWall(MapBox map, Actor target, Vector2 speed)
    {
        Vector2 start = target.current_position;
        float step = map.fixed_delta_time;
        Vector2 end = start + speed * step;
        WorldTile current = target.current_tile, next = Toolbox.getTileAt(end.x, end.y);
        if (current == next) return false;
        if (next == null) return true;

        float gravity = target.stats["mass"] * SimGlobals.m.gravity;
        float height = target.getHeight() + target.velocity.z * step * Mathf.Min(gravity, 20f);
        if (target.asset.update_z) height -= Mathf.Min(target.position_height, gravity * map.elapsed);
        if (NativeBlocks(current, next, height)) return false;

        return FirstWall(map, new Vector3(start.x, start.y, height), new Vector3(end.x, end.y, height),
            out _, current);
    }

    /// <summary>复用三维接触检查，找到风翎或原版受力步最先碰到的墙面。</summary>
    /// <param name="from">上一实际位置。</param>
    /// <param name="to">本拍拟到达的位置。</param>
    /// <param name="wall">第一处墙面交点。</param>
    /// <param name="nativeFrom">检查人物位移时使用的原版起始格；风翎也会被脚下的实墙阻挡。</param>
    internal static bool FirstWall(MapBox map, Vector3 from, Vector3 to, out Vector3 wall, WorldTile nativeFrom = null)
    {
        Vector3 low = Vector3.Min(from, to), high = Vector3.Max(from, to);
        var ray = new AbilityCapsule(0, from, to, 0f, null);
        float nearest = float.PositiveInfinity;
        wall = default;
        for (int row = Mathf.FloorToInt(low.y); row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.FloorToInt(low.x); column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is not { block: true, block_height: > 0f } type ||
                nativeFrom != null && !NativeBlocks(nativeFrom, tile, from.z)) continue;
            float half = type.block_height * .5f;
            var center = new Vector3(column + .5f, row + .5f, half);
            var box = new AbilityCapsule(0, center, center, 0f, null, halfExtents: new Vector3(.5f, .5f, half));
            if (!AbilityPairSweep.RayEntry(ray, box, out float distance, out Vector3 point, out _) ||
                distance >= nearest) continue;
            nearest = distance;
            wall = point;
        }
        return nearest < float.PositiveInfinity;
    }

    /// <summary>沿用原版人物受力时的墙高和从墙格出发的例外。</summary>
    /// <param name="current">原版起始格。</param>
    /// <param name="next">检查中的地块。</param>
    /// <param name="height">下一步原版用于过墙的高度。</param>
    private static bool NativeBlocks(WorldTile current, WorldTile next, float height) =>
        current != next && next.Type.block && height <= next.Type.block_height &&
        (!current.Type.block || current.Type.mountains && !next.Type.mountains);

    /// <summary>从同一实际坐标开始收尾，接触当拍保留张开的实翎。</summary>
    /// <param name="point">真实触点或空收位置。</param>
    /// <param name="phase">导出中的结果名称。</param>
    /// <param name="kind">结果类别。</param>
    /// <param name="change">确认增加的水平世界速度。</param>
    private void Resolve(Vector3 point, string phase, EffectEventKind kind, float? change = null)
    {
        tip = point;
        resolvedAt = time;
        hit = kind == EffectEventKind.Contact;
        Note(phase, kind, change);
        if (hit)
        {
            if (Grand) Note("拨翎巨羽触身", EffectEventKind.Contact);
            DrawFlight(1f, true);
        }
        else DrawFold(0f);
    }

    /// <summary>按原术的羽尖位置画飞行，大翎梗在行进中逐段张开。</summary>
    /// <param name="progress">出手至接触的进度。</param>
    /// <param name="touching">本拍是否确认实际拨动。</param>
    private void DrawFlight(float progress, bool touching)
    {
        if (Grand)
            drawing.Grand(tip, direction, appearance.At(time, appearance.Seconds), progress, 0f, touching);
        else drawing.Flight(tip, direction, width, progress, touching);
    }

    /// <summary>从实际触点或受阻处折回羽片。</summary>
    /// <param name="age">收势进度。</param>
    private void DrawFold(float age)
    {
        if (Grand)
            drawing.Grand(tip, direction, appearance.At(resolvedAt, appearance.Seconds),
                Mathf.Clamp01(resolvedAt / Travel), age, hit);
        else drawing.Fold(tip, direction, width, hit, age);
    }

    /// <summary>已有地面或模组承托的人物均视为接地。</summary>
    /// <param name="actor">实际点选的人物。</param>
    private static bool OnGround(Actor actor) =>
        actor.position_height <= 0f || ConstructedActorImpulse.TryGetSurface(actor, out _);

    /// <summary>只接续原版正在推进的腾空，保留其他能力已经接管的动作。</summary>
    /// <param name="actor">实际点选的人物。</param>
    internal static bool CanNudge(Actor actor) =>
        !OnGround(actor) && actor.under_forces && actor.asset is { can_be_moved_by_powers: true, is_boat: false } &&
        !actor.isImmovable() && !ConstructedActorImpulse.Owns(actor) && !BodyControlState.ControlsHeight(actor.id);

    /// <summary>以当前两人的地图距离判断近身。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="actor">实际点选的人物。</param>
    private static bool InRange(Actor source, Actor actor) =>
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>核对脚下真实地块及本次世界许可。</summary>
    /// <param name="map">施放所属世界。</param>
    /// <param name="request">携带许可的请求。</param>
    /// <param name="point">对象的实际水平位置。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        request.WorldScope?.IsValid() != false && request.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>在同一世界中途退出时，记录风翎最后的位置。</summary>
    protected override void OnCancel()
    {
        if (!Finished && drawing != null && Map == World.world)
            Note("拨翎中止", EffectEventKind.Interrupted);
    }

    /// <summary>用和实翎相同的三维位置记录事件。</summary>
    /// <param name="phase">本次发生的阶段。</param>
    /// <param name="kind">录像中的事件类别。</param>
    /// <param name="change">接触时确认增加的水平世界速度。</param>
    private void Note(string phase, EffectEventKind kind, float? change = null) =>
        Report(phase, tip, time, direction, targetId, kind: kind, strength: change, height: tip.z);
}
