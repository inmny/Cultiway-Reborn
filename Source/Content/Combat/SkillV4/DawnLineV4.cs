using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.DawnLineCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>四代曙线按每份阵位推进光沿，治疗由独立的触点效果负责。</summary>
internal static class DawnLineV4
{
    /// <summary>光沿能触到的原术对象与挡面。</summary>
    private const SpellEventKind SweepKinds = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked;

    /// <summary>同一阵位的扫掠、原画法和效果共用实际路线及触点。</summary>
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Flight>> flights = new();

    /// <summary>默认从脚边低位生发，光沿到首个触点即停住。</summary>
    internal static SpellRecipe Recipe { get; } = new(new LightShape())
    {
        Origin = AtFeet,
        Trajectory = Fly,
        Windup = Windup,
        Duration = (Range - Rim - StartReach) / Speed,
        Contact = new ContactRule(SweepKinds | SpellEventKind.Arrived, SpellEventKind.Arrived),
        ContactEvents =
        [
            new(SpellEventKind.Arrived, EmitContact, SpellRepeat.OncePerPart, emits: SweepKinds),
        ],
        Effects = [new(SpellEventKind.Actor, Heal, SpellRepeat.OncePerPart, emits: SpellEventKind.Healed)],
    };

    /// <summary>排阵时使用脚位上方的低位发端；蓄势期间复核真实体高。</summary>
    /// <param name="aim">本次施放的来源。</param>
    /// <param name="slot">本份的实际瞄点。</param>
    private static Vector3 AtFeet(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .3f;

    /// <summary>生发后的光沿沿锁定方向匀速平推。</summary>
    /// <param name="step">本份锁定的起点与朝向。</param>
    /// <param name="age">生发后经过的秒数。</param>
    private static Vector3 Fly(in CastStep step, float age) =>
        step.Origin + (Vector3)step.Forward * (StartReach + Speed * age);

    /// <summary>取原巨相折棱需要的大小。</summary>
    /// <param name="size">本份当前的外观尺寸。</param>
    private static float CrownExtent(Vector3 size) => Mathf.Max(size.x, Mathf.Max(size.y, size.z));

    /// <summary>取得这一束光的实际推进资料。</summary>
    /// <param name="cast">本次施放。</param>
    /// <param name="seed">本份的阵位编号。</param>
    private static Flight FlightFor(WorldSpellCast cast, int seed) => flights.GetOrCreateValue(cast)[seed];

    /// <summary>执行器在首个截停点确认停下后，发布真实人物接触或挡点。</summary>
    /// <param name="effect">实际抵达的事件。</param>
    private static void EmitContact(SpellEffectContext effect)
    {
        Flight flight = FlightFor((WorldSpellCast)effect.World, effect.Part.Step.Index);
        effect.Emit(flight.Contact);
    }

    /// <summary>在真正碰到的原人物身上恢复生命，回读入账量后才发出实收结果。</summary>
    /// <param name="effect">原光沿确认的人物接触。</param>
    private static void Heal(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        Flight flight = FlightFor(cast, effect.Part.Step.Index);
        SpellEvent contact = effect.Result;
        Actor target = World.world.units.get(contact.Target);
        if (target?.data == null || target.data != flight.ContactIdentity ||
            !flight.CanReceive(target) || !cast.Allows(contact.Point)) return;

        float restored = Restore(target, cast.EffectScale);
        if (restored > 0f)
            effect.Emit(new SpellEvent(SpellEventKind.Healed, contact.Point, contact.Target, restored));
    }

    /// <summary>给共用执行器提供曙线的轮廓及原像素画法。</summary>
    private sealed class LightShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        /// <summary>每束光可使用独立的阵位、时序与路线。</summary>
        /// <param name="recipe">本次组合后的配方。</param>
        public bool CanSchedule(SpellRecipe recipe) => true;

        /// <summary>开辟本份的扫掠与原画法状态。</summary>
        /// <param name="part">将开始蓄势的阵位。</param>
        /// <param name="cast">本次世界施放。</param>
        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            var flight = new Flight(part, cast);
            flights.GetOrCreateValue(cast).Add(part.Step.Index, flight);
            return flight;
        }

        /// <summary>默认低位起点随人，其他起点保留各自的实际坐标。</summary>
        /// <param name="cast">本次世界施放。</param>
        /// <param name="part">仍在蓄势的阵位。</param>
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) =>
            FlightFor(cast, part.Step.Index).UpdateLaunch();

        /// <summary>供四代读取横向胶囊的外包范围，扫掠使用胶囊自身的圆角。</summary>
        /// <param name="frame">本份的实际位置和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            float rim = Rim * Mathf.Max(frame.Size.y, frame.Size.z);
            return new SpellVolume(frame.Position, new Vector3(HalfSpan * frame.Size.x + rim, rim, rim),
                frame.Forward, false);
        }

        /// <summary>在本份路线真正开始的位置蓄光。</summary>
        /// <param name="frame">本份蓄光的尺寸和进度。</param>
        /// <param name="brush">管理本次画层的画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            Flight flight = FlightFor(world.Cast, frame.Seed);
            Art(world, frame.Seed, flight).Prepare(flight.FirstLight, frame.Forward, frame.Progress, frame.Size);
        }

        /// <summary>用实际光沿中心和到达的路线绘制暖金光带。</summary>
        /// <param name="frame">四代推进到的真实姿态。</param>
        /// <param name="brush">管理本次画层的画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            Flight flight = FlightFor(world.Cast, frame.Seed);
            Art(world, frame.Seed, flight).Flight(frame.Position, frame.Forward, flight.Reach, frame.Age,
                frame.Size, CrownExtent(frame.Size), flight.Along);
        }

        /// <summary>从实际终点收光，只在确认实收后翻开原双片。</summary>
        /// <param name="frame">实际停止时的光沿姿态。</param>
        /// <param name="result">抵达、到期或实收的回报。</param>
        /// <param name="brush">管理余光寿命的画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Arrived or SpellEventKind.Expired or SpellEventKind.Healed)) return;

            Flight flight = FlightFor(world.Cast, frame.Seed);
            bool healed = result.Kind == SpellEventKind.Healed;
            bool blocked = (flight.Contact.Kind & (SpellEventKind.Obstacle | SpellEventKind.Blocked)) != 0;
            SpellFrame final = frame;
            Vector3 impact = result.Kind == SpellEventKind.Expired && flight.UsesOriginalFlight
                ? result.Point + (Vector3)frame.Forward * Rim : result.Point;
            float ageAtStart = Mathf.Max(0f, world.Clock - flight.Start - frame.Age);
            float fade = healed ? (flight.Grand ? CrownFade : HealFade) : EmptyFade;
            float remaining = fade - ageAtStart;
            if (remaining <= 0f) return;

            DawnLineDrawing art = Art(world, frame.Seed, flight);
            world.KeepArt(frame.Seed, remaining, elapsed =>
            {
                float age = ageAtStart + elapsed;
                art.Flight(final.Position, final.Forward, flight.Reach, final.Age + age, final.Size,
                    CrownExtent(final.Size), flight.Along, impact, age, healed, blocked);
            });
        }

        /// <summary>为本份独立取得原有三层画布。</summary>
        /// <param name="world">管理画布的画笔。</param>
        /// <param name="seed">本份的阵位编号。</param>
        /// <param name="flight">本份的尺寸与路线资料。</param>
        private static DawnLineDrawing Art(WorldSpellBrush world, int seed, Flight flight) =>
            world.UseArt(seed, root => new DawnLineDrawing(root, flight.Grand));
    }

    /// <summary>一束光的前后两拍、实际轨迹和截停点。</summary>
    private sealed class Flight : IWorldSpellControl
    {
        /// <summary>当前阵位与本次施放的世界许可。</summary>
        private readonly SpellInstance part;
        private readonly WorldSpellCast cast;

        /// <summary>每份阵位独立保存扫掠快照和真正走过的路线。</summary>
        private DawnLineSweep sweep = new();
        private readonly List<(float Reach, Vector3 Point)> path = new();
        private float sampleAge;

        /// <summary>锁定原术选人请求里的身份及施放阵营。</summary>
        private readonly bool requiresAssigned;
        private readonly Actor assigned;
        private readonly ActorData assignedIdentity;
        private readonly Kingdom kingdom;

        /// <summary>按本份的目标资料锁定受术者和阵营，普通点选沿路找伤员。</summary>
        /// <param name="part">此份曙线的实际阵位。</param>
        /// <param name="cast">本次四代施放。</param>
        internal Flight(SpellInstance part, WorldSpellCast cast)
        {
            this.part = part;
            this.cast = cast;
            SpellRecipe recipe = part.Recipe;
            Vector3 size = recipe.Size * recipe.VisualScale;
            Grand = CrownExtent(size) > 1f || CrownExtent(Vector3.Scale(size, recipe.Growth)) > 1f;
            kingdom = cast.Order.AttackKingdom ?? cast.Caster.kingdom;
            requiresAssigned = part.IsFollowUp ? part.Step.TargetId != 0 : cast.Order.Object is Actor;
            if (!requiresAssigned) return;
            assigned = part.IsFollowUp ? World.world.units.get(part.Step.TargetId) : (Actor)cast.Order.Object;
            assignedIdentity = assigned?.data;
        }

        /// <summary>执行器认定截停后保存的触点与人物身份。</summary>
        internal SpellEvent Contact { get; private set; }
        internal ActorData ContactIdentity { get; private set; }

        /// <summary>已走过的水平距离与四代安排的生发时点。</summary>
        internal float Reach { get; private set; }
        internal float Start => part.Step.Start;

        /// <summary>蓄光末端与实际轨迹的第一个位置一致。</summary>
        internal Vector3 FirstLight => part.Recipe.Trajectory(part.Step, 0f);
        internal bool UsesOriginalFlight => part.Recipe.Trajectory == (TrajectoryRule)Fly;

        /// <summary>初始或长成后的外观超过原尺寸时沿用原巨相画法。</summary>
        internal bool Grand { get; }

        /// <summary>脚边发端跟着施术者；本份朝实际排到的瞄点送光。</summary>
        internal void UpdateLaunch()
        {
            CastStep step = part.Step;
            bool fromCaster = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtFeet;
            Vector3 origin = fromCaster ? LightOrigin(cast.Caster) : step.Origin;
            Vector2 aim = step.Aim;
            if (fromCaster && part.Recipe.Count == 1 &&
                assigned != null && assigned.data == assignedIdentity && assigned.isAlive())
                aim = assigned.current_position;
            Vector2 offset = aim - (Vector2)origin;
            Vector2 direction = offset.sqrMagnitude > .0001f ? offset.normalized :
                fromCaster ? (cast.Caster.flip ? Vector2.right : Vector2.left) : step.Forward;
            part.MoveOrigin(origin, direction);
        }

        /// <summary>生发时复核排好的起点和瞄准许可。</summary>
        public bool CanRelease() => cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        /// <summary>只允许可受光、仍有生命缺口的原友军进入扫掠。</summary>
        /// <param name="target">当前候选人物。</param>
        internal bool CanReceive(Actor target) =>
            (!requiresAssigned || target == assigned && target?.data == assignedIdentity) &&
            IsInjuredAlly(cast.Caster, target, kingdom) && target.current_tile != null && cast.Allows(target.current_position);

        /// <summary>在四代推进的路段上比较真实挡面和人物接触。</summary>
        /// <param name="next">按本份轨迹计算的下一拍。</param>
        /// <param name="results">交给执行器按实际时点确认的截停。</param>
        /// <param name="brush">提供当前世界时钟。</param>
        public void CollectContacts(in SpellFrame next, List<SpellContact> results, WorldSpellBrush brush)
        {
            SpellFrame last = part.Frame;
            if (path.Count == 0) Trace(last.Position);
            AbilityCapsule from = DawnLineSweep.Head(last.Position, last.Forward, last.Size);
            AbilityCapsule to = DawnLineSweep.Head(next.Position, next.Forward, next.Size);
            SpellEventKind query = part.Queries;
            float at = DawnLineSweep.FirstObstruction(World.world, kingdom, cast.Caster.id, AllowsTile, from, to,
                out Vector3 point, out DawnLineSweep.Obstruction obstruction,
                (query & SpellEventKind.Obstacle) != 0, (query & SpellEventKind.Blocked) != 0);
            float actualAge = brush.Clock - Start;
            float progress = actualAge > sampleAge ? Mathf.InverseLerp(sampleAge, actualAge, next.Age) : 1f;
            sampleAge = actualAge;

            Actor target = null;
            if ((query & SpellEventKind.Actor) != 0)
            {
                float reach = Vector2.Distance(last.Position, next.Position) * .5f +
                    Mathf.Max(part.Volume.Reach, part.VolumeAt(next).Reach);
                target = sweep.FirstReceiver(from, to, (last.Position + next.Position) * .5f, reach,
                    CanReceive, position => cast.Allows(position), progress, at,
                    out float hitAt, out Vector3 hitPoint);
                if (target != null)
                {
                    at = hitAt;
                    point = hitPoint;
                }
            }

            if (at > 1f)
            {
                Trace(next.Position);
                return;
            }

            SpellEventKind kind = target != null ? SpellEventKind.Actor :
                obstruction == DawnLineSweep.Obstruction.Barrier ? SpellEventKind.Blocked : SpellEventKind.Obstacle;
            var contact = new SpellEvent(kind, point, target?.id ?? 0);
            ActorData identity = target?.data;
            Vector3 head = Vector3.Lerp(last.Position, next.Position, at);
            results.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Arrived, point), () =>
            {
                Contact = contact;
                ContactIdentity = identity;
                Trace(head);
            }));
        }

        /// <summary>从实际格子读取本次施放许可。</summary>
        /// <param name="tile">被光沿扫到的格子。</param>
        private bool AllowsTile(WorldTile tile) => cast.Allows(new Vector2(tile.x, tile.y));

        /// <summary>记录真正止于这一拍的光路，静止时只保留最新高度。</summary>
        /// <param name="point">该拍实际到达的光沿中心。</param>
        private void Trace(Vector3 point)
        {
            if (path.Count != 0)
            {
                float travelled = Vector2.Distance(path[path.Count - 1].Point, point);
                if (travelled <= .0001f)
                {
                    path[path.Count - 1] = (Reach, point);
                    return;
                }
                Reach += travelled;
            }
            path.Add((Reach, point));
        }

        /// <summary>让巨相的原折棱只沿已经走过的位置展开。</summary>
        /// <param name="distance">从发端量起的水平距离。</param>
        internal Vector3 Along(float distance)
        {
            for (int index = 1; index < path.Count; index++)
            {
                var end = path[index];
                if (distance > end.Reach) continue;
                var start = path[index - 1];
                return Vector3.Lerp(start.Point, end.Point, Mathf.InverseLerp(start.Reach, end.Reach, distance));
            }
            return path.Count != 0 ? path[path.Count - 1].Point : part.Step.Origin;
        }

        /// <summary>脚边送光沿用人物的原收身和回正动作。</summary>
        /// <param name="person">正在绘制的人物。</param>
        /// <param name="renderer">人物的整身贴图。</param>
        /// <param name="elapsed">从施放开始经过的秒数。</param>
        public bool PaintBody(Actor person, SpriteRenderer renderer, float elapsed)
        {
            if (person != cast.Caster || part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtFeet) return false;
            float age = elapsed - Start;
            float windup = part.Recipe.Windup;
            float gather = windup > 0f ? 1f + age / windup : 1f;
            return DawnLineCast.PaintBody(person, renderer, part.Step.Forward, gather, age);
        }

        /// <summary>结束扫掠时交回人物画面并释放前后两拍的身体快照。</summary>
        public void Dispose() => sweep = null;
    }
}
