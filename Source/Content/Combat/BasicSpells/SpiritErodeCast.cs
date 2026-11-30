using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>聚起一簇暗粒，只在碰到点选修士时消蚀其灵力。</summary>
    /// <param name="order">正式入口确认的唯一目标、敌我和任务许可。</param>
    /// <param name="bend">主阵位的暗粒沿折线飞行，每段仍接受真实拦截。</param>
    /// <param name="appearance">只改变画面体积及其增长。</param>
    internal sealed class SpiritErodeCast(ActiveAbilityTarget order, bool bend = false,
        SpellAppearance appearance = default) : PixelWorldCast
    {
        /// <summary>本术的技能栏资料与施放规则。</summary>
        internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SpiritErode", "element_root/neg",
            Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
        {
            AimRule = (caster, target) => CanTarget(caster, target),
            Role = BasicSpellRole.Control,
            Pattern = new("#c9a2df")
            {
                Release = Windup,
                Sequential = true,
                VisualScale = true,
                VisualGrowth = true,
                Results = [SpellResultKind.SpiritDrained],
                Create = (input, aim, part, look, _) => CanTarget(input.Source, aim)
                    ? new SpiritErodeCast(aim, part.Slot.Primary, look)
                    : null,
            },
        };

        /// <summary>能力栏、施放及实录共用的编号。</summary>
        internal const string AbilityId = "basic.spirit_erode";

        /// <summary>单次受理费用与双方脚点间的最大距离。</summary>
        internal const float Cost = 4f, Range = 3.4f;

        /// <summary>一次最多实际扣除的灵力。</summary>
        internal const float DrainLimit = 4f;

        /// <summary>聚粒的实际半径和飞行速度。</summary>
        internal const float Radius = .21f, Speed = 16f;

        /// <summary>聚粒、施术者回正和亮暗两种退场的世界秒数。</summary>
        internal const float Windup = .16f, Recovery = .14f, Fracture = .23f, Dissolve = .14f;

        /// <summary>目标对象和受理时的原版身份。</summary>
        private readonly Actor target = (Actor)order.Object;
        private readonly ActorData identity = ((Actor)order.Object).data;

        /// <summary>当前阶段的世界时钟、飞行时长与余额回读确认的扣量。</summary>
        private float time, releasedAt = -1f, endedAt = -1f, flightTime, drained;

        /// <summary>瞄准方向、释放时的脚点、真实轨迹端点及聚粒当前位置。</summary>
        private Vector2 heading, releaseFoot;
        private Vector3 launch, aim, head;

        /// <summary>折路的拐点和抵达它的飞行时长，直飞时为零。</summary>
        private Vector3 corner;
        private float firstLeg;

        /// <summary>保留上一帧的身体边界，与聚粒的同段移动一起求接触。</summary>
        private AbilityCapsule previousBody;

        /// <summary>随本次施放回收的像素画层。</summary>
        private SpiritErodeDrawing drawing;

        /// <summary>巨相的折晶片和贴地纹路。</summary>
        private SpiritErodeGrandDrawing grand;

        /// <summary>巨相命中后留足折裂散落的时间，失败仍按原术消散。</summary>
        private float Tail => drained <= 0f ? Dissolve : grand == null ? Fracture : .48f;

        /// <summary>在支付前检查点选人物、距离、当前敌我和正数灵力。</summary>
        /// <param name="source">准备施放的人物。</param>
        /// <param name="request">点选对象及任务许可。</param>
        internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
            source?.data != null && request.Object is Actor { data: not null } receiver &&
            IsEligible(source, receiver, source.current_position, World.world, request);

        /// <summary>由基础法术登记调用，建立施放失败时由共用支付入口退费。</summary>
        /// <param name="input">实际施术者和瞄准点。</param>
        /// <param name="request">正式入口交付的点选对象。</param>
        internal static SpiritErodeCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
            CanTarget(input.Source, request) ? new SpiritErodeCast(request) : null;

        /// <summary>沿用当前敌我关系并只读目标实际余额。</summary>
        /// <param name="source">施术者。</param>
        /// <param name="receiver">当初点选的目标。</param>
        /// <param name="origin">当前蓄势脚点或离手时固定下来的脚点。</param>
        /// <param name="map">施放所属地图。</param>
        /// <param name="request">本次归属与任务许可。</param>
        private static bool IsEligible(Actor source, Actor receiver, Vector2 origin, MapBox map,
            in ActiveAbilityTarget request) =>
            CanReach(source, receiver, origin, map, request) && ReadWakan(receiver) > 0f;

        internal static bool CanReach(Actor source, Actor receiver, Vector2 origin, MapBox map,
            in ActiveAbilityTarget request) =>
            map != null && map.units.get(receiver.data.id) == receiver &&
            SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) &&
            (receiver.current_position - origin).sqrMagnitude <= Range * Range &&
            request.WorldScope?.IsValid() != false &&
            Allows(TileAt(map, receiver.current_position), request);

        /// <summary>只有已有修仙资料的人物才有可消蚀的灵力，预检不创建人物资料。</summary>
        /// <param name="actor">待检查的人物。</param>
        private static float ReadWakan(Actor actor) =>
            actor.TryGetExtend(out var extend) && extend.HasCultisys<Xian>() ? extend.GetCultisys<Xian>().wakan : 0f;

        /// <summary>在施术者身前按原版脚点和体高开始聚粒。</summary>
        /// <param name="input">正式入口交来的瞄准位置。</param>
        protected override void Begin(PixelWorldCastInput input)
        {
            heading = Source.flip ? Vector2.right : Vector2.left;
            head = GatherAt(input.Target, 0f, out _);
            drawing = Own(new SpiritErodeDrawing(Root, unchecked((int)Id)));
            if (appearance.Target > 1f) grand = Own(new SpiritErodeGrandDrawing(Root));
            Note("蚀灵聚粒", EffectEventKind.Preparing, identity.id);
            Draw();
        }

        /// <summary>目标一旦失效就从聚粒所在处收束。离手后沿锁定的路线飞行，最多结算一次。</summary>
        /// <param name="elapsed">从受理至当前帧的实际世界秒数。</param>
        protected override void Advance(float elapsed)
        {
            if (elapsed <= time) return;
            float lastTime = time;
            time = elapsed;
            if (endedAt < 0f)
            {
                Vector2 origin = releasedAt < 0f ? Source.current_position : releaseFoot;
                if (target.data != identity || !IsEligible(Source, target, origin, Map, order))
                    End(head, "蚀灵目标失效", EffectEventKind.Interrupted, identity.id);
                else if (releasedAt >= 0f)
                    Fly(lastTime);
                else
                {
                    head = GatherAt(target.current_position, Mathf.Clamp01(time / Windup), out Vector3 root);
                    if (time >= Windup) Release(root);
                }
            }

            if (endedAt >= 0f && time - endedAt >= Tail)
            {
                Note("蚀灵收尽", EffectEventKind.Completed);
                Complete();
                return;
            }
            Draw();
        }

        /// <summary>以实际人物脚点定高度，短蓄时聚粒略向身体收拢。</summary>
        /// <param name="destination">点选人物此刻的脚位。</param>
        /// <param name="progress">当前蓄势进度。</param>
        /// <param name="root">施术者脚位正上方的发力点。</param>
        private Vector3 GatherAt(Vector2 destination, float progress, out Vector3 root)
        {
            Vector3 foot = SpatialActorPose.Foot(Source);
            Vector2 offset = destination - (Vector2)foot;
            float separation = offset.magnitude;
            if (separation > .001f) heading = offset / separation;
            root = foot + Vector3.forward * (SpatialActorPose.Height(Source) * .48f);
            return root + (Vector3)heading * Mathf.Min(separation * .3f, Mathf.Lerp(.33f, .24f, progress));
        }

        /// <summary>锁定离手方向。先扫过脚点上方到聚粒处的短路，贴墙时也不会隔墙出手。</summary>
        /// <param name="root">出手当帧脚位上方的发力点。</param>
        private void Release(Vector3 root)
        {
            releasedAt = time;
            releaseFoot = root;
            launch = head;
            float height = SpatialActorPose.Height(target);
            Vector3 foot = SpatialActorPose.Foot(target);
            aim = foot + Vector3.forward * (height * .48f);
            float distance = Vector2.Distance(launch, aim);
            flightTime = Mathf.Max(.04f, distance / Speed);
            if (bend && distance > .001f)
            {
                Vector2 side = new(-heading.y, heading.x);
                corner = (launch + aim) * .5f + (Vector3)side * Mathf.Min(1.45f, distance * .5f);
                firstLeg = Vector2.Distance(launch, corner) / Speed;
                flightTime = firstLeg + Vector2.Distance(corner, aim) / Speed;
            }
            previousBody = ActorHitBoundary.Create(foot, height, Vector3.zero);
            Report("蚀灵离手", root, time, heading, identity.id, kind: EffectEventKind.Released, height: root.z);
            Sweep(root, launch, previousBody);
        }

        /// <summary>从实际上一位置直飞至这一帧的末端，最后一帧按剩余飞行时间截取身体运动。</summary>
        /// <param name="lastTime">上一帧的施放时间。</param>
        private void Fly(float lastTime)
        {
            float until = Mathf.Min(time, releasedAt + flightTime);
            var body = ActorHitBoundary.Create(SpatialActorPose.Foot(target), SpatialActorPose.Height(target), Vector3.zero);
            float turnAt = releasedAt + firstLeg;
            if (firstLeg > 0f && lastTime < turnAt)
            {
                float firstEnd = Mathf.Min(until, turnAt);
                Vector3 next = Vector3.Lerp(launch, corner, (firstEnd - releasedAt) / firstLeg);
                heading = ((Vector2)(corner - launch)).normalized;
                var atTurn = previousBody.At(body, Mathf.InverseLerp(lastTime, time, firstEnd));
                Sweep(head, next, atTurn);
                previousBody = atTurn;
                if (endedAt < 0f && firstEnd == turnAt)
                    Note("蚀灵折向", EffectEventKind.Active);
            }
            if (endedAt < 0f && until > turnAt)
            {
                Vector3 from = firstLeg > 0f ? corner : launch;
                Vector3 next = Vector3.Lerp(from, aim, (until - turnAt) / (flightTime - firstLeg));
                if (firstLeg > 0f) heading = ((Vector2)(aim - corner)).normalized;
                var endBody = previousBody.At(body, Mathf.InverseLerp(Mathf.Max(lastTime, turnAt), time, until));
                Sweep(head, next, endBody);
            }
            previousBody = body;
            if (endedAt < 0f && time >= releasedAt + flightTime)
                End(head, "蚀灵落空", EffectEventKind.Recovering);
        }

        /// <summary>同时查墙格、敌方屏障及唯一目标的身体，最早接触决定这次的结果。</summary>
        /// <param name="from">聚粒的前态中心。</param>
        /// <param name="to">聚粒的后态中心。</param>
        /// <param name="body">点选修士在该段末端的身体边界。</param>
        private void Sweep(Vector3 from, Vector3 to, in AbilityCapsule body)
        {
            var first = new AbilityCapsule(0, from, from, Radius, null);
            var last = new AbilityCapsule(0, to, to, Radius, null);
            float wallAt = FirstWall(first, last, out Vector3 wall);
            if (ConstructedAbilityService.TryClipSpiritErode(first, last, order.AttackKingdom ?? Source.kingdom,
                    Source.id, out float barrierAt, out Vector3 barrier) && barrierAt < wallAt)
            {
                wallAt = barrierAt;
                wall = barrier;
            }

            if (AbilityPairSweep.FindWithin(first, last, previousBody, body, 0f, 1f, wallAt,
                    out _, out Vector3 contact, out _) && Allows(TileAt(Map, contact), order))
                Settle(contact);
            else if (wallAt <= 1f)
                End(wall, "蚀灵遇阻", EffectEventKind.Clash);
            else
                head = to;
        }

        /// <summary>沿聚粒的实际宽度扫过地格，取第一个墙面、地图边缘或任务禁入边界。</summary>
        /// <param name="first">本段起始聚粒范围。</param>
        /// <param name="last">本段末端聚粒范围。</param>
        /// <param name="point">格面上实际挡住聚粒的位置。</param>
        private float FirstWall(in AbilityCapsule first, in AbilityCapsule last, out Vector3 point) =>
            FirstWall(Map, order, first, last, out point);

        internal static float FirstWall(MapBox map, in ActiveAbilityTarget order,
            in AbilityCapsule first, in AbilityCapsule last, out Vector3 point)
        {
            float radius = Mathf.Max(first.Radius, last.Radius);
            float nearest = float.PositiveInfinity;
            point = default;
            Vector3 min = Vector3.Min(first.A, last.A), max = Vector3.Max(first.A, last.A);
            int left = Mathf.CeilToInt(min.x - radius) - 1, right = Mathf.FloorToInt(max.x + radius);
            int bottom = Mathf.CeilToInt(min.y - radius) - 1, top = Mathf.FloorToInt(max.y + radius);
            for (int row = bottom; row <= top; row++)
            for (int column = left; column <= right; column++)
            {
                WorldTile tile = map.GetTile(column, row);
                if (Allows(tile, order) && !tile.Type.block && !tile.Type.wall && tile.top_type?.wall != true) continue;
                var centre = new Vector3(column + .5f, row + .5f, (min.z + max.z) * .5f);
                var extent = new Vector3(.5f, .5f, (max.z - min.z) * .5f + radius);
                var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: extent);
                if (!AbilityPairSweep.Find(first, last, cell, cell, out float at, out _, out _) || at >= nearest)
                    continue;

                Vector3 position = Vector3.Lerp(first.A, last.A, at);
                var surface = new Vector3(Mathf.Clamp(position.x, column, column + 1f),
                    Mathf.Clamp(position.y, row, row + 1f), position.z);
                Vector3 toward = surface - position;
                if (at == 0f && toward.sqrMagnitude >= (radius - .00001f) * (radius - .00001f) &&
                    Vector3.Dot(toward, last.A - first.A) <= 0f) continue;
                nearest = at;
                point = surface;
            }
            return nearest;
        }

        /// <summary>触及后按余额扣一次。若余额的数值精度无法在上限内扣减，就原样保留。</summary>
        /// <param name="contact">扫掠得出的接触点。</param>
        private void Settle(Vector3 contact)
        {
            End(contact, "蚀灵触及", EffectEventKind.Contact, identity.id);
            drained = DrainSpirit(target);
            Report(drained > 0f ? "蚀灵实际扣灵" : "蚀灵未扣灵", head, time, heading, identity.id,
                kind: EffectEventKind.WorldResult, strength: drained, height: head.z);
            if (drained > 0f)
                ReportResult(SpellResultKind.SpiritDrained, contact, heading, identity.id, drained, height: contact.z);
        }

        internal static float DrainSpirit(Actor target)
        {
            float before = ReadWakan(target);
            float requested = Mathf.Min(DrainLimit, before);
            float remaining = before - requested;
            if (remaining < before && before - remaining <= DrainLimit)
                CombatResourceEffects.DrainWakan(target, requested);
            return Mathf.Max(0f, before - ReadWakan(target));
        }

        /// <summary>冻结结果所在的位置，余势结束前不再扫掠。</summary>
        /// <param name="point">接触点、挡面或聚粒最后的位置。</param>
        /// <param name="name">供实录识别的阶段名。</param>
        /// <param name="kind">这次结束的事件类别。</param>
        /// <param name="actor">有明确对象时记录其编号。</param>
        private void End(Vector3 point, string name, EffectEventKind kind, long actor = 0)
        {
            head = point;
            endedAt = time;
            Note(name, kind, actor);
        }

        /// <summary>用原版整身贴图收身和送势，回正后交回原版绘制。</summary>
        /// <param name="actor">原版正在绘制的人物。</param>
        /// <param name="renderer">该人物当前的整身贴图。</param>
        protected override bool Paint(Actor actor, SpriteRenderer renderer)
        {
            if (actor != Source || !SourceAlive || renderer.sprite == null ||
                (releasedAt < 0f ? endedAt >= 0f : time - releasedAt >= Recovery)) return false;

            float wind = Mathf.Clamp01(time / Windup);
            float drawBack = releasedAt < 0f ? Mathf.Sin(wind * Mathf.PI * .85f) : 0f;
            float send = releasedAt < 0f ? 0f : 1f - PixelMotion.EaseOut((time - releasedAt) / Recovery);
            PaintCaster(actor, renderer, heading, drawBack, send);
            return true;
        }

        internal static void PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 heading, float drawBack, float send)
        {
            Vector3 shift = (Vector3)heading * (.16f * send - .10f * drawBack);
            float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
            float shoulder = renderer.sprite.bounds.size.y * scale * .58f;
            bool right = Mathf.Abs(heading.x) > .01f ? heading.x > 0f : actor.flip;
            FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position, scale,
                null, Vector2.zero, flipX: right);
        }

        /// <summary>画面只取实际位置、经过时间和已经确认的扣灵量。</summary>
        private void Draw()
        {
            if (grand != null)
            {
                float size = Mathf.Min(SpiritErodeGrandDrawing.MaxScale, appearance.At(time, appearance.Seconds));
                float gather = Mathf.Clamp01(time / Windup);
                float flight = releasedAt >= 0f ? Mathf.Clamp01((time - releasedAt) / flightTime) : 0f;
                float fade = endedAt >= 0f ? Mathf.Clamp01((time - endedAt) / Tail) : 0f;
                grand.Draw(head, heading, size, gather, flight, endedAt >= 0f, fade, drained);
            }

            if (endedAt >= 0f)
                drawing.Settle(head, heading, Mathf.Clamp01((time - endedAt) / (drained > 0f ? Fracture : Dissolve)), drained);
            else if (releasedAt >= 0f)
                drawing.Fly(head, heading, (time - releasedAt) / flightTime);
            else
                drawing.Gather(head, heading, Mathf.Clamp01(time / Windup));
        }

        /// <summary>在原版世界内取消时，记录当时的真实位置。</summary>
        protected override void OnCancel()
        {
            if (!Finished && drawing != null && Map == World.world)
                Note("蚀灵中止", EffectEventKind.Interrupted);
        }

        /// <summary>将本次实际坐标及其离地高度交给实录入口。</summary>
        /// <param name="name">事件名。</param>
        /// <param name="kind">事件类别。</param>
        /// <param name="actor">关联的人物编号。</param>
        private void Note(string name, EffectEventKind kind, long actor = 0) =>
            Report(name, head, time, heading, actor, kind: kind, height: head.z);

        /// <summary>按原版地图坐标取格。</summary>
        /// <param name="map">正在施放的地图。</param>
        /// <param name="position">实际脚点或触点。</param>
        private static WorldTile TileAt(MapBox map, Vector2 position) =>
            map.GetTile(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));

        /// <summary>目标与路径都遵守本次任务范围。</summary>
        /// <param name="tile">待检查的真实地格。</param>
        /// <param name="request">施放请求允许的地格。</param>
        private static bool Allows(WorldTile tile, in ActiveAbilityTarget request) =>
            tile != null && request.WorldScope?.Allows(AbilityId, tile) != false;
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>蚀灵借用已经确认的敌方屏障形状。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>只查询挡住聚粒的首个实体屏障，返回原版相对地表的触点。</summary>
        /// <param name="first">聚粒初始范围。</param>
        /// <param name="last">聚粒末端范围。</param>
        /// <param name="kingdom">这次施放的攻击阵营。</param>
        /// <param name="source">真实施术者编号。</param>
        /// <param name="fraction">碰到屏障前走过的比例。</param>
        /// <param name="point">屏障拦住聚粒的实际位置。</param>
        internal static bool TryClipSpiritErode(in AbilityCapsule first, in AbilityCapsule last, Kingdom kingdom,
            long source, out float fraction, out Vector3 point)
        {
            fraction = float.PositiveInfinity;
            point = default;
            if (barriers.Count == 0) return false;
            var start = first.At(first, 0f, first.A - BarrierWorldPoint(first.A));
            var end = last.At(last, 0f, last.A - BarrierWorldPoint(last.A));
            if (!FindBarrier(start, end, kingdom, source, null, false, out _, out fraction, out point, out _))
                return false;
            point.z -= BodyTerrain?.Sample(point.x, point.y) ?? 0f;
            return true;
        }
    }
}
