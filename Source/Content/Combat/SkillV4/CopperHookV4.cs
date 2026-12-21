using Cultiway.Core.Visuals.ActorActions;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CopperHookCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>四代铜钩沿所选路线飞行，首次扣中人物后可接一次实际拉动。</summary>
internal static class CopperHookV4
{
    /// <summary>原版受力运动结束后允许的回读余量。</summary>
    private const float PullReadGrace = .055f;

    /// <summary>每次施放按阵位保存扫掠、站姿及画法所需的实际坐标。</summary>
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, HookFlight>> flights = new();

    /// <summary>默认低飞到瞄点前，首触和贴地拉动各自登记。</summary>
    internal static SpellRecipe Recipe { get; } = new(new HookShape())
    {
        Origin = AtHand,
        Trajectory = FlyToAim,
        Windup = Windup,
        Duration = Range / Speed + CaughtBeat + SlideTime + PullReadGrace + ReturnTime,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle, SpellEventKind.None),
        ContactEvents =
        [
            new(SpellEventKind.Released | SpellEventKind.Expired, TrackContacts,
                emits: SpellEventKind.Actor | SpellEventKind.Obstacle),
        ],
        Effects = [new(SpellEventKind.Actor, PreparePull, SpellRepeat.OncePerPart, emits: SpellEventKind.Pulled)],
    };

    /// <summary>默认从人物脚点上方甩出低飞钩头。</summary>
    /// <param name="aim">本次施放的起点与瞄点。</param>
    /// <param name="slot">当前阵位的瞄点。</param>
    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => AtHeight(aim.Source, HookHeight);

    /// <summary>沿当前阵位的瞄向匀速外飞，钩头外缘抵达瞄点后停止去程。</summary>
    /// <param name="step">这枚钩的起点与瞄点。</param>
    /// <param name="age">离手后过去的世界秒数。</param>
    private static Vector3 FlyToAim(in CastStep step, float age) =>
        step.Origin + (Vector3)Heading(step) * (Speed * Mathf.Min(age, FlightTime(step)));

    /// <summary>用本枚铜钩的实际瞄点计算方向。</summary>
    /// <param name="step">这枚钩的起点与瞄点。</param>
    private static Vector2 Heading(in CastStep step)
    {
        Vector2 offset = step.Aim - step.Origin;
        return offset.sqrMagnitude > .000001f ? offset.normalized : step.Forward;
    }

    /// <summary>默认去程最长四格，并保留极近选点时的小钩头。</summary>
    /// <param name="step">这枚钩的起点与瞄点。</param>
    private static float FlightTime(in CastStep step)
    {
        float distance = Mathf.Min(Range, Vector2.Distance(step.Origin, step.Aim));
        return (distance - Mathf.Min(MaxRadius, distance * .45f)) / Speed;
    }

    /// <summary>按四代尺寸放大钩头；短距离仍使用原有的窄钩头。</summary>
    /// <param name="step">这枚钩的起点与瞄点。</param>
    /// <param name="size">本拍的大小。</param>
    private static float Radius(in CastStep step, Vector3 size)
    {
        float distance = Vector2.Distance(step.Origin, step.Aim);
        float radius = distance > .001f ? Mathf.Min(MaxRadius, distance * .45f) : MaxRadius;
        return radius * Mathf.Max(size.x, Mathf.Max(size.y, size.z));
    }

    /// <summary>为真实扫掠取得事件出口，寿命耗尽时交给画法收钩。</summary>
    /// <param name="effect">四代部件的离手或退场事件。</param>
    private static void TrackContacts(SpellEffectContext effect)
    {
        if (effect.World is WorldSpellCast { Local: not null })
        {
            if (effect.Result.Kind == SpellEventKind.Expired) WorldSpellEffects.ContactNearestFoot(effect, effect.Part.Volume.Reach, effect.Part.Frame.Forward, null);
            return;
        }
        var cast = (WorldSpellCast)effect.World;
        if (FindFlight(cast, effect.Part.Step.Index) is not { } flight) return;
        if (effect.Result.Kind == SpellEventKind.Released) flight.Release(effect);
        else flight.Expire(effect.Part.Frame);
    }

    /// <summary>默认命中效果。换掉这项时，钩扣、撞墙与收势仍独立发生。</summary>
    /// <param name="effect">已确认的首次人物接触。</param>
    private static void PreparePull(SpellEffectContext effect)
    {
        if (effect.World is WorldSpellCast { Local: not null })
        {
            var world = (WorldSpellCast)effect.World;
            var receiver = new SpellOperations.Recipient(world, effect.Result.Target);
            if (!receiver.Alive) return;
            Vector2 inward = ((Vector2)(effect.Part.Step.Origin - receiver.Foot)).normalized;
            SpellOperations.Slide(effect, receiver, inward, PullDistance * receiver.Response,
                SlideTime, StopGap, SlideTime + PullReadGrace, pull: true);
            return;
        }
        var cast = (WorldSpellCast)effect.World;
        FindFlight(cast, effect.Part.Step.Index)?.HoldPull(effect);
    }

    /// <summary>从本次施放找到画面或事件所属的阵位。</summary>
    /// <param name="cast">当前四代施放。</param>
    /// <param name="seed">实际阵位编号。</param>
    private static HookFlight FindFlight(WorldSpellCast cast, int seed) =>
        flights.TryGetValue(cast, out var parts) && parts.TryGetValue(seed, out var flight) ? flight : null;

    /// <summary>铜钩的体积、原铜面画法和对原版人物的收腕控制。</summary>
    private sealed class HookShape : SpellShape, ISpellShadowArt, IWorldSpellBody, IWorldSpellLaunch, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            flights.GetValue(cast, static _ => new())[part.Step.Index] = new HookFlight(part, cast, null);
        }

        /// <summary>阵位与去向可以由四代重新安排。</summary>
        /// <param name="recipe">合成后的整份施放配方。</param>
        public bool CanSchedule(SpellRecipe recipe) => true;

        /// <summary>单枚手发铜钩持有站姿，另设发端的铜钩只占各自的阵位。</summary>
        /// <param name="part">即将开始蓄势的部件。</param>
        /// <param name="cast">当前四代施放。</param>
        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor caster = cast.Caster;
            Vector2 forward = Heading(part.Step);
            ActorActionControl stance = null;
            if (!part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)AtHand)
            {
                if (!WindStepCast.CanStartGroundStep(caster) || !Grounded(World.world, caster) ||
                    !KeepsFoot(caster, part.Step.Origin)) return null;
                stance = ActorActionControl.TryStart(caster.id);
                if (stance == null) return null;
                caster.stopMovement();
                if (caster.asset.can_flip && Mathf.Abs(forward.x) > .01f) caster.setFlip(forward.x > 0f);
            }

            var flight = new HookFlight(part, cast, stance);
            flights.GetValue(cast, static _ => new()).Add(part.Step.Index, flight);
            return flight;
        }

        /// <summary>蓄势时也保留最近两拍的人物边界，避免离手那拍漏过正在交错的人。</summary>
        /// <param name="cast">当前四代施放。</param>
        /// <param name="part">正在蓄势的部件。</param>
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) =>
            FindFlight(cast, part.Step.Index)?.CaptureBeforeRelease();

        /// <summary>量出钩头的外包圆，首触扫掠另外使用本阵位的实际短距半径。</summary>
        /// <param name="frame">四代当前的钩头位置与尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            float radius = MaxRadius * Mathf.Max(frame.Size.x, Mathf.Max(frame.Size.y, frame.Size.z));
            return new SpellVolume(frame.Position, Vector3.one * radius, frame.Forward, true);
        }

        /// <summary>在阵位的实际出手点画收腕和扬钩。</summary>
        /// <param name="frame">四代当前的蓄势资料。</param>
        /// <param name="brush">本次的共用画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

        /// <summary>将实际钩头与脚点交给原铜钩画法。</summary>
        /// <param name="frame">四代当前的活动资料。</param>
        /// <param name="brush">本次的共用画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);

        /// <summary>活动时限先到时，允许原画面补完剩余的卷回动作。</summary>
        /// <param name="frame">阵位最后一拍的资料。</param>
        /// <param name="result">四代确认的结果。</param>
        /// <param name="brush">持有画层的共用画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Expired || brush is not WorldSpellBrush world ||
                FindFlight(world.Cast, frame.Seed) is not { } flight) return;

            float left = flight.ReturnAt < 0f ? ReturnTime : flight.ReturnAt + ReturnTime - frame.Age;
            if (left <= 0f) return;
            CopperHookDrawing art = world.UseArt(frame.Seed, flight.CreateArt);
            SpellFrame last = frame;
            world.KeepArt(frame.Seed, left, tail => flight.Paint(art, last, true, tail));
        }

        /// <summary>从同一个阵位画层读去程和回程，收尽后交回画笔释放。</summary>
        /// <param name="frame">四代当前要画的阵位。</param>
        /// <param name="brush">这次施放的画笔。</param>
        /// <param name="released">钩头是否已经离手。</param>
        private static void Paint(in SpellFrame frame, ISpellBrush brush, bool released)
        {
            if (brush is not WorldSpellBrush world || FindFlight(world.Cast, frame.Seed) is not { } flight ||
                released && flight.ReturnAt >= 0f && frame.Age >= flight.ReturnAt + ReturnTime) return;
            flight.Paint(world.UseArt(frame.Seed, flight.CreateArt), frame, released);
        }
    }

    /// <summary>蓄势时要求人物还在最初的出手脚点。</summary>
    /// <param name="caster">持有钩索的人物。</param>
    /// <param name="origin">排阵时使用的出手点。</param>
    private static bool KeepsFoot(Actor caster, Vector2 origin) =>
        (caster.current_position - origin).sqrMagnitude <= .06f * .06f;

    /// <summary>只保存一枚钩正在飞行或已经确认接触的状态。</summary>
    private sealed class HookFlight(SpellInstance part, WorldSpellCast cast, ActorActionControl stance) : IWorldSpellControl
    {
        /// <summary>本枚钩抓取的当前与前一拍人物轮廓。</summary>
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
        private readonly HashSet<long> excluded = new();
        private double capturedAt = double.NaN, previouslyCapturedAt;

        /// <summary>这一枚铜钩真正的发端、瞄向与飞行时限。</summary>
        private readonly Vector2 forward = Heading(part.Step);
        private readonly float flightTime = part.Recipe.Trajectory == (TrajectoryRule)FlyToAim
            ? FlightTime(part.Step) : part.Recipe.Duration;
        private readonly CombatTargeting.CastEnemies enemies =
            new(cast.Caster?.id ?? 0, cast.Order.AttackKingdom ?? cast.Caster?.kingdom);

        /// <summary>离手事件提供的触点发送入口。</summary>
        private SpellEffectContext contacts;

        /// <summary>首次接触的种类、铜钩中心、实际触点及结束去程的时刻。</summary>
        private Ending ending;
        private Vector3 head, impact;
        private float stoppedAt;

        /// <summary>被扣中的原人物及确认接触时的脚点。</summary>
        private Actor caught;
        private ActorData caughtData;
        private Vector2 caughtFoot;
        private bool HoldsTarget => caught != null && caught.data == caughtData && caught.isAlive();

        /// <summary>仅在配方保留拉动效果时创建受力步骤。</summary>
        private HookPull pull;

        /// <summary>钩头开始卷回的离手后用时，负数表示未收回。</summary>
        internal float ReturnAt { get; private set; } = -1f;

        /// <summary>单枚手发在离手前复核人物和站姿，侧锚只复核地块许可。</summary>
        public bool CanRelease() =>
            (stance == null || stance.IsHeld && WindStepCast.CanStartGroundStep(cast.Caster) &&
                KeepsFoot(cast.Caster, part.Step.Origin)) &&
            cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        /// <summary>离手后允许把扫到的实际触点交给四代。</summary>
        /// <param name="effect">离手时的四代事件出口。</param>
        internal void Release(SpellEffectContext effect) => contacts = effect;

        /// <summary>在外飞前采集出手点附近的人物。</summary>
        internal void CaptureBeforeRelease() => Capture(part.Step.Origin, Range);

        /// <summary>扣中后等待短拍，再由这一项效果施加拉动。</summary>
        /// <param name="effect">已确认的人物接触事件。</param>
        internal void HoldPull(SpellEffectContext effect)
        {
            if (ending == Ending.Caught && ReturnAt < 0f && HoldsTarget && effect.Result.Target == caught.id)
                pull = new HookPull(effect, cast, caught, caughtData, enemies, forward, part.Step.Origin);
        }

        /// <summary>确认本拍进度时提交真实首触或推进已经开始的拉动。</summary>
        /// <param name="next">四代轨迹提供的下一拍位置和尺寸。</param>
        /// <param name="results">同一次推进中要确认的操作。</param>
        /// <param name="brush">提供当前世界秒数的画笔。</param>
        public void CollectContacts(in SpellFrame next, List<SpellContact> results, WorldSpellBrush brush)
        {
            SpellFrame frame = next;
            float age = brush.Clock - part.Step.Start;
            results.Add(new SpellContact(1f, default, () => Advance(frame, age)));
        }

        /// <summary>先完成外飞，再按真实扣中、受力与回收结果推进。</summary>
        /// <param name="next">四代轨迹提供的下一拍位置和尺寸。</param>
        /// <param name="age">离手后实际过去的世界秒数。</param>
        private void Advance(in SpellFrame next, float age)
        {
            if (ending == Ending.Flying)
            {
                Sweep(next, age);
                return;
            }
            if (ReturnAt >= 0f)
            {
                if (age >= ReturnAt + ReturnTime) stance?.Dispose();
                return;
            }
            if (age < stoppedAt + CaughtBeat) return;
            if (pull?.Advance(age) == true) return;
            FreezeHead();
            ReturnAt = age;
        }

        /// <summary>用人物和钩头的前后位置取真首触，墙面同刻优先。</summary>
        /// <param name="next">这一拍的末端位置。</param>
        /// <param name="age">离手后实际过去的世界秒数。</param>
        private void Sweep(in SpellFrame next, float age)
        {
            SpellFrame last = part.Frame;
            float end = Mathf.Min(next.Age, flightTime);
            float portion = next.Age > last.Age ? Mathf.InverseLerp(last.Age, next.Age, end) : 1f;
            float startRadius = Radius(part.Step, last.Size), endRadius = Radius(part.Step,
                Vector3.Lerp(last.Size, next.Size, portion));
            Vector3 from = last.Position, to = next.Position;
            Capture((from + to) * .5f, Vector2.Distance(from, to) * .5f + Mathf.Max(startRadius, endRadius));
            float span = (float)(capturedAt - previouslyCapturedAt);
            float startFrame = span > 0f ? Mathf.Clamp01(1f - (age - last.Age) / span) : 1f;
            float endFrame = span > 0f ? Mathf.Clamp01(1f - (age - end) / span) : 1f;
            var before = new AbilityCapsule(0, from, from, startRadius, null);
            var after = new AbilityCapsule(0, to, to, endRadius, null);
            HookContact hit = FirstContact(World.world, cast.Order.WorldScope, cast.WorldAbility,
                before, after, bodies, previousBodies, startFrame, endFrame,
                checkWalls: (part.Queries & SpellEventKind.Obstacle) != 0);

            if (hit.Kind == Ending.Caught)
            {
                EndFlight(Ending.Caught, Vector3.Lerp(from, to, hit.Fraction), hit.Point, age);
                caught = hit.Target;
                caughtData = caught.data;
                caughtFoot = caught.current_position;
                contacts.Emit(new SpellEvent(SpellEventKind.Actor, impact, caught.id));
            }
            else if (hit.Kind == Ending.Wall)
            {
                EndFlight(Ending.Wall, Vector3.Lerp(from, to, hit.Fraction), hit.Point, age);
                contacts.Emit(new SpellEvent(SpellEventKind.Obstacle, impact, hit.Tile?.tile_id ?? 0));
            }
            else if (next.Age >= flightTime)
            {
                EndFlight(Ending.Empty, to, to, age);
            }
        }

        /// <summary>把本拍的人物边界交给下一拍使用，再采集最新的身体轮廓。</summary>
        /// <param name="centre">这一段飞行经过的中心。</param>
        /// <param name="reach">本段的候选查找范围。</param>
        private void Capture(Vector2 centre, float reach)
        {
            if ((part.Queries & SpellEventKind.Actor) == 0) return;
            double now = World.world.getCurWorldTime();
            if (now == capturedAt) return;

            previouslyCapturedAt = capturedAt;
            capturedAt = now;
            previousBodies.Clear();
            foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
            CombatTargeting.CaptureBodies(centre, reach, enemies, excluded, bodies);
        }

        /// <summary>记录第一次触点并定住钩头，撞墙或落空立即卷回。</summary>
        /// <param name="kind">首触结果。</param>
        /// <param name="point">钩头中心。</param>
        /// <param name="contact">实际触点。</param>
        /// <param name="age">这一拍离手后的世界用时。</param>
        private void EndFlight(Ending kind, Vector3 point, Vector3 contact, float age)
        {
            ending = kind;
            head = point;
            impact = contact;
            stoppedAt = age;
            if (kind != Ending.Caught) ReturnAt = age;
        }

        /// <summary>到达配方的活动时限时，从最后确认的位置开始或继续卷回。</summary>
        /// <param name="frame">部件最后一拍的位置。</param>
        internal void Expire(in SpellFrame frame)
        {
            if (ending == Ending.Flying) EndFlight(Ending.Empty, frame.Position, frame.Position, frame.Age);
            if (ReturnAt >= 0f) return;
            FreezeHead();
            ReturnAt = frame.Age;
        }

        /// <summary>松手时固定被扣人物最后带动的钩头。</summary>
        private void FreezeHead()
        {
            if (HoldsTarget) head += (Vector3)(caught.current_position - caughtFoot);
        }

        /// <summary>为这一枚钩建立原有的三张显卡画层。</summary>
        /// <param name="root">当前画层的所属物件。</param>
        internal CopperHookDrawing CreateArt(Transform root) =>
            new(root, part.Step.Origin, forward, Vector2.Distance(part.Step.Origin, part.Step.Aim));

        /// <summary>只读已确认的状态，把这一拍画到原铜钩画层。</summary>
        /// <param name="art">沿用的三张显卡画层。</param>
        /// <param name="frame">四代当前的画面与显示尺寸。</param>
        /// <param name="released">当前是否已经离手。</param>
        /// <param name="tail">脱离活动期后剩余收势已经过去的秒数。</param>
        internal void Paint(CopperHookDrawing art, in SpellFrame frame, bool released, float tail = 0f)
        {
            float windup = part.Recipe.Windup;
            float time = released ? frame.Age + windup + tail : frame.Age;
            Vector3 point = ending == Ending.Flying ? frame.Position : head;
            if (ending == Ending.Caught && ReturnAt < 0f && HoldsTarget)
                point += (Vector3)(caught.current_position - caughtFoot);
            art.Draw(point, impact, ending, time, windup, flightTime, stoppedAt + windup,
                ReturnAt < 0f ? -1f : ReturnAt + windup, released, pull?.Start ?? default,
                pull?.CurrentFoot, (pull?.StartedAt ?? 0f) + windup, SlideTime,
                Mathf.Max(frame.Size.x, Mathf.Max(frame.Size.y, frame.Size.z)));
        }

        /// <summary>退出阵位时归还站姿并释放这枚钩的运行记录。</summary>
        public void Dispose()
        {
            stance?.Dispose();
            if (flights.TryGetValue(cast, out var parts)) parts.Remove(part.Step.Index);
        }
    }

    /// <summary>只负责一次真实的贴地拉动和最终脚点回读。</summary>
    private sealed class HookPull(SpellEffectContext effect, WorldSpellCast cast, Actor target, ActorData data,
        CombatTargeting.CastEnemies enemies, Vector2 forward, Vector2 origin)
    {
        /// <summary>开始受力时原人物脚下的坐标。</summary>
        internal Vector2 Start { get; private set; }

        /// <summary>开始受力的离手后用时，负数表示尚未拉动。</summary>
        internal float StartedAt { get; private set; } = -1f;

        /// <summary>原人物还在时读取脚点，供实际擦痕使用。</summary>
        internal Vector2? CurrentFoot =>
            StartedAt >= 0f && target.data == data && target.isAlive() ? target.current_position : null;

        /// <summary>只提交一次允许的贴地拉动，最后按真正移动的距离报告结果。</summary>
        /// <param name="age">离手后过去的世界秒数。</param>
        internal bool Advance(float age)
        {
            if (target.data != data || !target.isAlive()) return false;
            if (StartedAt < 0f) return Begin(age);
            if (age < StartedAt + SlideTime + PullReadGrace && ConstructedActorImpulse.Owns(target)) return true;

            Vector2 stop = target.current_position;
            float moved = Vector2.Dot(Start - stop, forward);
            if (moved >= StopGap && cast.Allows(stop))
                effect.Emit(new SpellEvent(SpellEventKind.Pulled, stop, target.id, moved, stop - Start));
            return false;
        }

        /// <summary>沿来向检查可走距离，然后交给原受力逻辑。</summary>
        /// <param name="age">本次实际开始拉动的离手后用时。</param>
        private bool Begin(float age)
        {
            MapBox map = World.world;
            var scope = cast.Order.WorldScope;
            if (!CanPull(target, map, enemies, scope, cast.WorldAbility)) return false;

            Start = target.current_position;
            float requested = Mathf.Clamp(Vector2.Dot(Start - origin, forward) - .18f,
                0f, PullDistance * cast.EffectScale);
            float distance = OpenPullDistance(target, map, Start, forward, requested, scope, cast.WorldAbility);
            if (distance < StopGap) return false;

            StartedAt = age;
            ConstructedActorImpulse.BeginDirected(target, -forward * (distance / SlideTime), SlideTime,
                ConstructedAbilityService.BodyTerrain);
            return true;
        }
    }
}
