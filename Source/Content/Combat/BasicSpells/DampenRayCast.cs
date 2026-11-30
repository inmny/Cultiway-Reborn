using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>向点选的敌人送出一截短光签，实际碰到时才尝试施加一次衰弱。</summary>
/// <param name="order">正式入口确认的点选人物、敌我关系和地块许可。</param>
/// <param name="appearance">光签外侧折片的大小和展开时间。</param>
internal sealed partial class DampenRayCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DampenRay", "element_root/pos",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#edc783")
        {
            Release = Windup,
            Results = [SpellResultKind.Arrived],
            VisualScale = true,
            VisualGrowth = true,
            Create = (_, aim, _, look, _) => new DampenRayCast(aim, look),
        },
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.dampen_ray";

    /// <summary>受理花费及双方脚点间的最大距离。</summary>
    internal const float Cost = 4f, Range = 3.4f;

    /// <summary>普通接触时交给共用入口的衰弱时长，按原规则接受战力压制。</summary>
    internal const float Duration = 1.1f;

    /// <summary>这次衰弱使原版普攻的伤害倍率下降二成。</summary>
    internal const float DamageMultiplierDelta = -.2f;

    /// <summary>光签碰撞半宽、轴长和每世界秒前进的距离。</summary>
    internal const float Radius = .14f, ShaftLength = .64f, Speed = 15.5f;

    /// <summary>蓄势、人物回正、成功收光和空收的世界秒数。</summary>
    internal const float Windup = .14f, Recovery = .16f, HitFade = .19f, EmptyFade = .13f;

    /// <summary>巨相折页自然倒下和熄灭所需的世界秒数。</summary>
    private const float GrandHitFade = .92f, GrandEmptyFade = .40f;

    /// <summary>唯一目标和受理时的原版身份。</summary>
    private readonly Actor target = (Actor)order.Object;
    private readonly ActorData identity = ((Actor)order.Object).data;

    /// <summary>蓄势处、离手后的实际直线、截停位置和贴身亮片的相对位置。</summary>
    private Vector3 launch, aim, travel, stop, flashOffset;
    private Vector2 heading, origin;

    /// <summary>保存前一拍的光签和已选人物的真实身体边界。</summary>
    private AbilityCapsule blade, previousBody;

    /// <summary>世界时钟、离手与截停时点，以及最远飞行所需时间。</summary>
    private float time, releasedAt = -1f, stoppedAt = -1f, flightTime;

    /// <summary>只在共用状态入口确认后才亮起贴身反馈。</summary>
    private bool weakened, blocked;
    private float sourcePower;
    private DampenRayDrawing drawing;
    /// <summary>巨相独立绘制地面折痕和离地的金签外壳。</summary>
    private DampenRayGrandDrawing grandDrawing;

    /// <summary>支付前检查真实点选、敌我、脚点距离及任意来源的有效衰弱。</summary>
    /// <param name="source">准备施放的人物。</param>
    /// <param name="request">点选对象与本次任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        CanChooseTarget(source, request) &&
        !CombatStatusEffects.TryGetActiveStatus(request.Object.a, StatusEffects.Weaken, out _);

    /// <summary>检查光签能点选的敌人；当前衰弱状态由衰弱效果自行检查。</summary>
    internal static bool CanChooseTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && request.Object is Actor { data: not null } receiver &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        CanReach(source, receiver, World.world, request);

    /// <summary>指定已经衰弱的人物时拒绝受理，交由共用支付入口处理。</summary>
    /// <param name="input">正式入口交来的施术者。</param>
    /// <param name="request">实际点选对象与本次任务许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        CanTarget(input.Source, request) ? new DampenRayCast(request) : null;

    /// <summary>检查人物仍在本地图、保持敌对并且允许在脚下作用。</summary>
    /// <param name="source">本次施术者。</param><param name="receiver">真正选中的人物。</param>
    /// <param name="map">本次施放所在的地图。</param><param name="request">攻击归属与地块许可。</param>
    internal static bool CanReach(Actor source, Actor receiver, MapBox map, in ActiveAbilityTarget request) =>
        map != null && map.units.get(receiver.data.id) == receiver &&
        SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) &&
        request.WorldScope?.IsValid() != false && Allows(TileAt(map, receiver.current_position), request);

    /// <summary>只有实际地图格和任务允许的落点才能生效。</summary>
    /// <param name="tile">对应的原版地块。</param><param name="request">本次法术的任务许可。</param>
    private static bool Allows(WorldTile tile, in ActiveAbilityTarget request) =>
        tile != null && request.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>用实际地图坐标取得下方的原版格子。</summary>
    /// <param name="map">本次施放所在地图。</param><param name="point">待检查地点。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>结果既定后，余形可继续在原触点收掉。</summary>
    protected override bool SurvivesSource => stoppedAt >= 0f;

    /// <summary>冻结来源战力，从原版施术者身前起势。</summary>
    /// <param name="input">正式受理输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        sourcePower = Source.GetExtend().GetPowerLevel();
        heading = input.Right ? Vector2.right : Vector2.left;
        FaceTarget();
        if (appearance.Target > 1f)
            grandDrawing = Own(new DampenRayGrandDrawing(Root));
        else
            drawing = Own(new DampenRayDrawing(Root));
        Note("折锋蓄光", EffectEventKind.Preparing, launch, time, identity.id);
        Draw();
    }

    /// <summary>短蓄后锁定直线路径，遇到首个有效触点就停止扫掠。</summary>
    /// <param name="elapsed">从受理到当前帧的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float lastTime = time;
        time = elapsed;
        if (stoppedAt < 0f)
        {
            if (target.data != identity || !CanReach(Source, target, Map, order))
                End(releasedAt < 0f ? launch : Front(blade), time, "折锋失去目标", EffectEventKind.Recovering);
            else if (releasedAt >= 0f)
                Fly(lastTime);
            else
            {
                FaceTarget();
                if ((target.current_position - origin).sqrMagnitude > Range * Range)
                    End(launch, time, "折锋离距", EffectEventKind.Recovering);
                else if (time >= Windup)
                    Release();
            }
        }

        if (stoppedAt >= 0f && time - stoppedAt >= FadeLength)
        {
            Note("折锋收尽", EffectEventKind.Completed, stop, time);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>用实际脚点和身高决定出光点，蓄势期间跟随施术方向。</summary>
    private void FaceTarget()
    {
        Vector3 foot = SpatialActorPose.Foot(Source);
        origin = foot;
        Vector2 offset = target.current_position - origin;
        if (offset.sqrMagnitude > .000001f) heading = offset.normalized;
        launch = foot + Vector3.forward * (SpatialActorPose.Height(Source) * .46f);
    }

    /// <summary>离手时锁定位置和高度，贴身也走同一套扫掠。</summary>
    private void Release()
    {
        Vector3 foot = SpatialActorPose.Foot(target);
        float height = SpatialActorPose.Height(target);
        previousBody = ActorHitBoundary.Create(foot, height, Vector3.zero);
        aim = foot + Vector3.forward * (height * .46f);
        travel = (aim - launch).normalized;
        flightTime = Mathf.Max(.001f, Vector3.Distance(launch, aim) / Speed);
        releasedAt = time;
        blade = At(time);
        Note("折锋离手", EffectEventKind.Released, launch, time, identity.id);
        Sweep(blade, previousBody, time, time);
    }

    /// <summary>按实际帧时间推进，签尾刚离开起点时将两段直线分开扫掠。</summary>
    /// <param name="lastTime">上一帧已经推进到的世界秒数。</param>
    private void Fly(float lastTime)
    {
        float end = Mathf.Min(time, releasedAt + flightTime);
        float fullLengthAt = releasedAt + ShaftLength / Speed;
        AbilityCapsule bodyNow = ActorHitBoundary.Create(SpatialActorPose.Foot(target), SpatialActorPose.Height(target), Vector3.zero);
        AbilityCapsule bodyEnd = previousBody.At(bodyNow, Mathf.InverseLerp(lastTime, time, end));
        if (lastTime < fullLengthAt && fullLengthAt < end)
        {
            AbilityCapsule bodyAtLength = previousBody.At(bodyNow, Mathf.InverseLerp(lastTime, time, fullLengthAt));
            Sweep(At(fullLengthAt), bodyAtLength, lastTime, fullLengthAt);
            lastTime = fullLengthAt;
        }

        if (stoppedAt < 0f) Sweep(At(end), bodyEnd, lastTime, end);
        if (stoppedAt < 0f && time >= releasedAt + flightTime)
            End(Front(blade), end, "折锋落空", EffectEventKind.Recovering);
    }

    /// <summary>取实际前端与签尾。在签身完全离手前，签尾留在原出光点。</summary>
    /// <param name="at">本次施放经过的世界秒数。</param>
    private AbilityCapsule At(float at)
    {
        float age = at - releasedAt;
        return new AbilityCapsule(0, Vector3.Lerp(launch, aim, (age - ShaftLength / Speed) / flightTime),
            Vector3.Lerp(launch, aim, age / flightTime), Radius, null);
    }

    /// <summary>以屏障、墙格和离距中最早的时点为界，只有之前触及点选人才会结算。</summary>
    /// <param name="next">该段末端的光签。</param><param name="body">该段末端的目标身体。</param>
    /// <param name="from">实际子段起始时点。</param><param name="to">实际子段结束时点。</param>
    private void Sweep(in AbilityCapsule next, in AbilityCapsule body, float from, float to)
    {
        float wallAt = FirstObstruction(blade, next, out Vector3 wall, out string obstruction);
        float exitAt = FirstRangeExit(previousBody.A, body.A);
        if (AbilityPairSweep.FindWithin(blade, next, previousBody, body, 0f, 1f, Mathf.Min(exitAt, wallAt),
                out float hitAt, out Vector3 hit, out _) && Allows(TileAt(Map, hit), order))
            Settle(hit, previousBody.At(body, hitAt), Mathf.Lerp(from, to, hitAt));
        else if (wallAt <= 1f && wallAt <= exitAt)
            End(wall, Mathf.Lerp(from, to, wallAt), obstruction, EffectEventKind.Clash);
        else if (exitAt <= 1f)
            End(Front(blade.At(next, exitAt)), Mathf.Lerp(from, to, exitAt), "折锋离距", EffectEventKind.Recovering);
        else
        {
            blade = next;
            previousBody = body;
        }
    }

    /// <summary>从离手脚点量距，求目标迈出射程那一刻在本段的位置。</summary>
    /// <param name="from">目标上个位置。</param><param name="to">目标本段末端位置。</param>
    private float FirstRangeExit(Vector2 from, Vector2 to)
    {
        Vector2 start = from - origin;
        if (start.sqrMagnitude > Range * Range) return 0f;
        if ((to - origin).sqrMagnitude <= Range * Range) return float.PositiveInfinity;
        Vector2 delta = to - from;
        float distance = delta.sqrMagnitude;
        float along = Vector2.Dot(start, delta);
        return Mathf.Clamp01((-along + Mathf.Sqrt(along * along + distance * (Range * Range - start.sqrMagnitude))) /
            distance);
    }

    /// <summary>触及时已有有效衰弱就保留原状态。否则经共用接触入口加入一份衰弱并核对结果。</summary>
    /// <param name="point">光签与目标的实际接触位置。</param>
    /// <param name="body">接触当时插值得到的目标身体。</param><param name="at">实际接触时点。</param>
    private void Settle(Vector3 point, in AbilityCapsule body, float at)
    {
        End(point, at, "折锋触及", EffectEventKind.Contact, identity.id);
        if (CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Weaken, out _))
        {
            Note("折锋已有衰弱", EffectEventKind.WorldResult, point, at, identity.id);
            return;
        }

        var applied = CombatStatusEffects.ApplyContactStatus(target, StatusEffects.Weaken, Duration, Source, sourcePower,
            ConstructionStatusApplication.Stack, new BaseStats { [S.multiplier_damage] = DamageMultiplierDelta });
        if (applied.IsNull || !CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Weaken, out var active) ||
            active != applied)
        {
            Note("折锋衰弱抵抗", EffectEventKind.WorldResult, point, at, identity.id);
            return;
        }

        weakened = true;
        flashOffset = point - (body.A - Vector3.forward * body.Radius);
        Note("折锋衰弱生效", EffectEventKind.WorldResult, point, at, identity.id,
            active.GetComponent<AliveTimeLimit>().value);
        // 接续从光签实际抵达并留下衰弱的位置发出。
        ReportResult(SpellResultKind.Arrived, point, heading, identity.id, height: point.z);
    }

    /// <summary>在实际结束点停掉光签，后续只余画面。</summary>
    /// <param name="point">最后的真实触点或离距时的签尖。</param><param name="at">实际停止时点。</param>
    /// <param name="phase">事件名。</param><param name="kind">事件类别。</param><param name="actor">被触及人物编号。</param>
    private void End(Vector3 point, float at, string phase, EffectEventKind kind, long actor = 0)
    {
        stop = point;
        stoppedAt = at;
        blocked = kind == EffectEventKind.Clash;
        Note(phase, kind, point, at, actor);
    }

    /// <summary>包含前端半径的实际签尖。</summary>
    /// <param name="shape">当前光签的边界。</param>
    private Vector3 Front(in AbilityCapsule shape) => shape.B + travel * Radius;

    /// <summary>成功时贴身的亮片可多停一小拍。</summary>
    private float FadeLength => weakened
        ? grandDrawing != null ? GrandHitFade : HitFade
        : grandDrawing != null ? GrandEmptyFade : EmptyFade;

    /// <summary>绘制原版整身的收身、送力和回正，位置与身体控制仍交给原版。</summary>
    /// <param name="actor">正在绘制的人物。</param><param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || renderer.sprite == null ||
            (releasedAt < 0f ? stoppedAt >= 0f : time - releasedAt >= Recovery)) return false;

        float pull = releasedAt < 0f ? Mathf.Sin(Mathf.Clamp01(time / Windup) * 2.45f) : 0f;
        float send = releasedAt < 0f ? 0f : 1f - PixelMotion.EaseOut((time - releasedAt) / Recovery);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .58f;
        bool right = Mathf.Abs(heading.x) > .01f ? heading.x > 0f : Source.flip;
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)heading * (.16f * send - .10f * pull), shoulder,
            renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>把实际轨迹和确认结果交给画层，贴身亮片随目标，断开的余形留在原触点。</summary>
    private void Draw()
    {
        Vector3 direction = travel.sqrMagnitude > 0f ? travel : (Vector3)heading;
        if (grandDrawing != null)
        {
            float size = Mathf.Min(DampenRayGrandDrawing.MaxSize, appearance.At(time, appearance.Seconds));
            if (stoppedAt >= 0f)
                grandDrawing.Settle(launch, stop, heading, size, Mathf.Clamp01((time - stoppedAt) / FadeLength),
                    weakened, blocked);
            else if (releasedAt >= 0f)
                grandDrawing.Fly(launch, blade.A, Front(blade), heading, size,
                    Mathf.Clamp01((time - releasedAt) / flightTime));
            else
                grandDrawing.Prepare(launch, target.current_position, heading, size, Mathf.Clamp01(time / Windup));
            return;
        }

        if (stoppedAt >= 0f)
        {
            Vector3? flash = weakened && target.data == identity && target.isAlive()
                ? SpatialActorPose.Foot(target) + flashOffset : null;
            drawing.Settle(stop, direction, Mathf.Clamp01((time - stoppedAt) / FadeLength), blocked, flash);
        }
        else if (releasedAt >= 0f)
            drawing.Fly(blade.A - direction * Radius, blade.B + direction * Radius, direction, Radius,
                Mathf.Clamp01((time - releasedAt) / flightTime));
        else
            drawing.Prepare(launch, heading, Mathf.Clamp01(time / Windup));
    }

    /// <summary>在同一世界记录中途结束，画层交由共用施放回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && (drawing != null || grandDrawing != null) && Map == World.world)
            Note("折锋中止", EffectEventKind.Interrupted,
                stoppedAt >= 0f ? stop : releasedAt >= 0f ? Front(blade) : launch, time);
    }

    /// <summary>记录实际坐标、高度、时点和确认的持续秒数。</summary>
    /// <param name="phase">事件名。</param><param name="kind">事件分类。</param><param name="point">世界触点。</param>
    /// <param name="at">实际经过的世界秒数。</param><param name="actor">相关人物编号。</param>
    /// <param name="strength">事件承载的状态时长。</param>
    private void Note(string phase, EffectEventKind kind, Vector3 point, float at, long actor = 0, float? strength = null) =>
        Report(phase, point, at, heading, actor, kind: kind, strength: strength, height: point.z);
}
