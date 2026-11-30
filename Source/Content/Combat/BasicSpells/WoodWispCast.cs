using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送出一枚木萤，只在碰到点选的人物时提交一次木伤。</summary>
/// <param name="order">正式受理的目标、倍率和任务边界。</param>
/// <param name="appearance">木萤的叶冠大小与生长时间。</param>
internal sealed class WoodWispCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WoodWisp", "element_root/wood",
        Cost, Range, 0f, target => new WoodWispCast(target), ActiveAbilityTargetMode.Object)
    {
        Pattern = new("#a8cf53")
        {
            Release = ReleaseAt,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, _, look, _) => new WoodWispCast(aim, look),
        },
    };

    /// <summary>正式接入使用的法术编号。</summary>
    internal const string AbilityId = "basic.wood_wisp";

    /// <summary>灵力消耗和从出手脚点量起的射程。</summary>
    internal const float Cost = 5f, Range = 6f;

    /// <summary>聚光时间、曲线采样间隔和收尾时间，单位为世界秒。</summary>
    internal const float ReleaseAt = .12f, FinishAfter = .26f;
    private const float MaxStep = .025f;

    /// <summary>木萤接触半径、最多修正的距离和每秒修正速度。</summary>
    internal const float BodyRadius = .24f, CorrectionRange = 1.35f, CorrectionSpeed = 8f;

    /// <summary>交给正常抗性和护盾处理的基础木伤。</summary>
    internal const float BaseDamage = 18f;

    /// <summary>锁定原来的人物和敌我关系，避免改追中途经过的单位。</summary>
    private ActorData targetData;
    private long targetId;
    private CombatTargeting.CastEnemies enemies;
    private AbilityCapsule previousBody;
    private GetHitEvent damage;

    /// <summary>出手脚点、沿实际轨迹更新的朝向和曲线侧向。</summary>
    private Vector2 origin, direction, bend;

    /// <summary>飞行原点、当前木萤、初次瞄准和略微修正过的瞄准位置。</summary>
    private Vector3 launch, position, initialAim, aim;

    /// <summary>真实触点或飞行最后位置，以及当时的结局。</summary>
    private Vector3 endPoint;
    private WoodWispDrawing.Ending ending;

    /// <summary>画层与世界时钟。结束时点为负表示还未停下。</summary>
    private WoodWispDrawing drawing;
    private double startTime;
    private float time, flightTime, endAt = -1f, finishAt;
    private bool released, waitingForDamage, stopped;

    /// <summary>离手后的木萤可以在同一世界自行结束。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>固定目标身份，记录伤害来源，并在施术者身前聚光。</summary>
    /// <param name="input">正式入口交付的瞄准点与敌对阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        startTime = Map.getCurWorldTime();
        targetData = order.Object?.isActor() == true ? order.Object.a.data : null;
        targetId = targetData?.id ?? 0L;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom, targetId);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Wood, damageOrigin: order.RuntimeData.DamageOrigin);

        origin = Source.current_position;
        direction = (input.Target - origin).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        position = Hand();
        drawing = Own(new WoodWispDrawing(Root, unchecked((int)Id), appearance));
        Report("木萤聚光", position, 0f, direction, targetId, kind: EffectEventKind.Preparing, height: position.z);
        if (!ReadTarget(out previousBody)) LoseTarget(0f);
    }

    /// <summary>在同一段世界时间内推进木萤和人物，再播放与实际结果相符的收尾。</summary>
    /// <param name="elapsed">从受理至本帧的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (endAt < 0f)
        {
            if (!ReadTarget(out AbilityCapsule body))
                LoseTarget(elapsed);
            else if (!released && elapsed < ReleaseAt)
                position = Hand();
            else
            {
                if (!released) Release(previousBody.At(body, Mathf.InverseLerp(time, elapsed, ReleaseAt)));
                if (endAt < 0f) Fly(elapsed, body);
            }
            previousBody = body;
        }

        time = elapsed;
        if (endAt >= 0f && time >= finishAt && !waitingForDamage)
        {
            Report("木萤散尽", endPoint, time, direction, kind: EffectEventKind.Completed, height: endPoint.z);
            Complete();
            return;
        }

        drawing.Draw(position, direction, time, Mathf.Clamp01(time / ReleaseAt), endAt, endPoint, ending);
    }

    /// <summary>在身体前方约半身高处聚起木萤。</summary>
    private Vector3 Hand() => HandAt(Source, direction);

    internal static Vector3 HandAt(Actor actor, Vector2 heading) => SpatialActorPose.Foot(actor) + (Vector3)(heading * .22f) +
        Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(actor) * .56f, .25f, 1.15f);

    /// <summary>重新确认原来的人物，并采集与其他法术共用的身体边界。</summary>
    /// <param name="body">本帧的实际身体边界。</param>
    private bool ReadTarget(out AbilityCapsule body)
    {
        body = default;
        if (targetData == null || order.WorldScope?.IsValid() == false) return false;
        Actor actor = Map.units.get(targetId);
        if (actor?.data != targetData || !enemies.Matches(actor)) return false;
        body = ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);
        return true;
    }

    /// <summary>离手时以脚点固定射程，按目标距离定飞行时间及侧弯大小。</summary>
    /// <param name="body">离手瞬间的人物身体边界。</param>
    private void Release(in AbilityCapsule body)
    {
        origin = Source.current_position;
        initialAim = aim = (body.A + body.B) * .5f;
        position = Hand();
        if (!TargetInReach(aim))
        {
            OutOfReach(ReleaseAt);
            return;
        }

        Vector2 offset = (Vector2)aim - origin;
        if (offset.sqrMagnitude > .0001f) direction = offset.normalized;
        launch = position = Hand();
        bend = new Vector2(direction.y, -direction.x) * Mathf.Min(.70f, offset.magnitude * .16f);
        flightTime = Mathf.Clamp(Vector2.Distance(launch, aim) / 8.5f, .19f, .72f);
        released = true;
        Report("木萤出手", launch, ReleaseAt, direction, targetId, kind: EffectEventKind.Released, height: launch.z);
    }

    /// <summary>分小段推进侧弯，只向锁定人物的近处缓慢修正，沿真实走过的位置留叶。</summary>
    /// <param name="elapsed">当前世界帧的时点。</param>
    /// <param name="body">当前世界帧的人物身体边界。</param>
    private void Fly(float elapsed, in AbilityCapsule body)
    {
        float deadline = ReleaseAt + flightTime;
        float until = Mathf.Min(elapsed, deadline);
        for (float start = Mathf.Max(time, ReleaseAt); start < until && endAt < 0f;)
        {
            float next = Mathf.Min(start + MaxStep, until);
            AbilityCapsule before = previousBody.At(body, Mathf.InverseLerp(time, elapsed, start));
            AbilityCapsule after = previousBody.At(body, Mathf.InverseLerp(time, elapsed, next));
            Vector3 sought = (after.A + after.B) * .5f;
            Vector3 corrected = initialAim + Vector3.ClampMagnitude(sought - initialAim, CorrectionRange);
            Vector2 horizontal = origin + Vector2.ClampMagnitude((Vector2)corrected - origin, Range);
            corrected = new Vector3(horizontal.x, horizontal.y, corrected.z);
            aim = Vector3.MoveTowards(aim, corrected, CorrectionSpeed * (next - start));

            float progress = Mathf.Clamp01((next - ReleaseAt) / flightTime);
            float arc = Mathf.Sin(Mathf.PI * progress);
            Vector3 endpoint = Vector3.Lerp(launch, aim, progress) + (Vector3)(bend * arc) + Vector3.forward * (.14f * arc);
            Sweep(start, next, endpoint, before, after);
            if (endAt < 0f && !TargetInReach(sought)) OutOfReach(next);
            start = next;
        }

        if (endAt < 0f && until >= deadline)
            Stop(WoodWispDrawing.Ending.Faded, deadline, position, "木萤飞空", EffectEventKind.Recovering);
    }

    /// <summary>同段比较木萤与移动身体的首次接触和格面阻挡，同拍先算格面。</summary>
    /// <param name="start">本段开始时点。</param><param name="next">本段结束时点。</param>
    /// <param name="endpoint">本段计划到达的位置。</param>
    /// <param name="before">人物在本段的前态。</param><param name="after">人物在本段的后态。</param>
    private void Sweep(float start, float next, Vector3 endpoint, in AbilityCapsule before, in AbilityCapsule after)
    {
        Vector2 heading = (Vector2)(endpoint - position);
        if (heading.sqrMagnitude > .000001f) direction = heading.normalized;
        var from = new AbilityCapsule(0, position, position, BodyRadius, null);
        var to = new AbilityCapsule(0, endpoint, endpoint, BodyRadius, null);
        float wallAt = FirstBlock(position, endpoint, out Vector3 wall);
        if (AbilityPairSweep.Find(from, to, before, after, out float touchAt, out Vector3 touch, out _) &&
            touchAt < wallAt - .00001f && TargetInReach(Vector3.Lerp(before.A, after.A, touchAt)) && Allows(touch))
        {
            float at = Mathf.Lerp(start, next, touchAt);
            MoveTo(start, at, Vector3.Lerp(position, endpoint, touchAt));
            Stop(WoodWispDrawing.Ending.Contact, at, touch, "木萤触敌", EffectEventKind.Contact, targetId);
            waitingForDamage = CombatDamageEffects.QueueContact(damage, targetId, touch, 1f, Settle);
        }
        else if (wallAt <= 1f)
        {
            float at = Mathf.Lerp(start, next, wallAt);
            MoveTo(start, at, Vector3.Lerp(position, endpoint, wallAt));
            Stop(WoodWispDrawing.Ending.Blocked, at, wall, "木萤遇阻", EffectEventKind.Clash);
        }
        else MoveTo(start, next, endpoint);
    }

    /// <summary>用木萤的实际宽度沿平面扫格，找最早遇到的墙面、地图边缘或任务边界。</summary>
    /// <param name="from">本段木萤中心起点。</param><param name="to">本段木萤中心终点。</param>
    /// <param name="point">第一次碰到的格面位置。</param>
    private float FirstBlock(Vector3 from, Vector3 to, out Vector3 point) =>
        FirstBlock(Map, from, to, BodyRadius, order.WorldScope, Definition, out point);

    internal static float FirstBlock(MapBox map, Vector3 from, Vector3 to, float radius,
        ConstructionWorldScope scope, string ability, out Vector3 point)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x) - radius) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x) + radius);
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y) - radius) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y) + radius);
        Vector3 flatFrom = (Vector2)from, flatTo = (Vector2)to;
        var first = new AbilityCapsule(0, flatFrom, flatFrom, radius, null);
        var last = new AbilityCapsule(0, flatTo, flatTo, radius, null);
        float nearest = float.PositiveInfinity;
        point = default;
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile != null && scope?.Allows(ability, tile) != false &&
                !tile.Type.block && !tile.Type.wall && tile.top_type?.wall != true) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, .5f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) || fraction >= nearest)
                continue;
            Vector3 head = Vector3.Lerp(from, to, fraction);
            Vector3 surface = new(Mathf.Clamp(head.x, column, column + 1f), Mathf.Clamp(head.y, row, row + 1f), head.z);
            Vector2 away = head - surface;
            if (fraction == 0f && away.sqrMagnitude >= (radius - .00001f) * (radius - .00001f) &&
                Vector2.Dot(away, flatTo - flatFrom) >= 0f) continue;
            nearest = fraction;
            point = surface;
        }
        return nearest;
    }

    /// <summary>目标中心仍在出手范围内，并处在本次允许的地块上。</summary>
    /// <param name="point">本段实际采集或插值得到的人物位置。</param>
    private bool TargetInReach(Vector2 point) => (point - origin).sqrMagnitude <= Range * Range && Allows(point);

    /// <summary>把世界点换算成任务地块。</summary>
    /// <param name="point">人物或触点的平面坐标。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>只用实际走过的路段留下尾叶。</summary>
    /// <param name="start">实际路段开始时点。</param><param name="end">实际路段结束时点。</param>
    /// <param name="point">实际到达的木萤中心。</param>
    private void MoveTo(float start, float end, Vector3 point)
    {
        drawing.LeaveTrail(position, point, direction, start, end);
        position = point;
    }

    /// <summary>在原位置敛光，记录目标失效。</summary>
    /// <param name="at">本次发现目标失效的世界时点。</param>
    private void LoseTarget(float at) =>
        Stop(WoodWispDrawing.Ending.Faded, at, position, "木萤失目标", EffectEventKind.Interrupted, targetId);

    /// <summary>目标中心越出可达地带后，木萤在自己所在的位置停下。</summary>
    /// <param name="at">发现越界的世界时点。</param>
    private void OutOfReach(float at) =>
        Stop(WoodWispDrawing.Ending.Faded, at, position, "木萤失程", EffectEventKind.Recovering, targetId);

    /// <summary>固定飞行结局与触点，从此停止寻找接触。</summary>
    /// <param name="result">决定收尾画面的真实结局。</param><param name="at">真正停止的时点。</param>
    /// <param name="point">记录的触点或停飞处。</param><param name="phase">实录使用的中文事件名。</param>
    /// <param name="kind">事件的共用类别。</param><param name="target">本次相关的目标编号。</param>
    private void Stop(WoodWispDrawing.Ending result, float at, Vector3 point, string phase, EffectEventKind kind, long target = 0)
    {
        ending = result;
        endAt = at;
        finishAt = at + (appearance.Target > 1f ? .48f : FinishAfter);
        endPoint = point;
        Report(phase, point, at, direction, target, kind: kind, height: point.z);
    }

    /// <summary>只在正常受击队列确认扣血或吸收后记录对应反馈。</summary>
    /// <param name="result">正式受击队列交回的实际结果。</param>
    private void Settle(DamageSettlement result)
    {
        waitingForDamage = false;
        if (stopped || Map != World.world || result.SettledCount == 0) return;
        float at = (float)(Map.getCurWorldTime() - startTime);
        if (result.HealthLost > 0 || result.ShieldAbsorbed > 0f)
            finishAt = Mathf.Max(finishAt, at + .10f);
        if (result.HealthLost > 0)
        {
            drawing.Confirm(at, false);
            Report("木萤伤害", endPoint, at, direction, targetId, result.HealthLost, result.ShieldAbsorbed,
                EffectEventKind.Damage, height: endPoint.z);
            ReportResult(SpellResultKind.Damage, endPoint, direction, targetId, result.HealthLost, height: endPoint.z);
        }
        else if (result.ShieldAbsorbed > 0f)
        {
            drawing.Confirm(at, true);
            Report("木萤护盾吸收", endPoint, at, direction, targetId, shield: result.ShieldAbsorbed,
                kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: endPoint.z);
        }
    }

    /// <summary>提前退出原世界时关闭画层，并忽略迟来的回报。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world && drawing != null)
            Report("木萤中止", position, time, direction, kind: EffectEventKind.Interrupted, height: position.z);
    }
}
