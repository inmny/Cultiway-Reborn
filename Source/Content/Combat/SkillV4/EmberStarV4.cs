using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells.EmberStar;
using Cultiway.Core;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.EmberStar.EmberStarCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>烬星的定点凝火、牵引、坍缩和地面余热。</summary>
internal static class EmberStarV4
{
    /// <summary>两次牵引之间多取一拍，用来跟进迅速展开的爆区。</summary>
    private const float PulseTime = PullInterval * .5f;

    /// <summary>每个阵位有自己的伤害、扣血监听和触点记录。</summary>
    private static readonly ConditionalWeakTable<SpellInstance, CoreCharge> charges = new();

    /// <summary>基础烬星在瞄点地面蓄势，四代决定每份的起点、轨迹和作用时序。</summary>
    internal static SpellRecipe Recipe { get; } = new(new StarShape())
    {
        Origin = OnGround,
        Trajectory = SpellTrajectories.Still,
        Windup = PullStart,
        Duration = ChargeTime + HeatLifetime + .5f,
        PulseInterval = PulseTime,
        Contact = new(SpellEventKind.Interrupted, SpellEventKind.Interrupted),
        ContactEvents =
        [
            new(SpellEventKind.Pulse | SpellEventKind.Expired, CollectCollapse,
                emits: SpellEventKind.Ground | SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Released | SpellEventKind.Pulse | SpellEventKind.Expired, ApplyPull,
                emits: SpellEventKind.Pulled),
            new(SpellEventKind.Actor, ApplyBlastDamage, SpellRepeat.OncePerTarget,
                emits: SpellEventKind.Damage | SpellEventKind.Blocked),
            new(SpellEventKind.Pulse | SpellEventKind.Expired, IgniteGround),
            new(SpellEventKind.Pulse, ApplyResidualHeat),
        ],
    };

    /// <summary>把默认阵位落到地面。</summary>
    /// <param name="aim">本次瞄准资料。</param>
    /// <param name="slot">四代排好的阵位。</param>
    private static Vector3 OnGround(in CastAim aim, Vector3 slot) => (Vector2)slot;

    /// <summary>烬星在地面保持圆形，采用当前较大的横向尺寸。</summary>
    /// <param name="size">此刻的实际或外观尺寸。</param>
    private static float GroundScale(Vector3 size) => Mathf.Max(size.x, size.y);

    /// <summary>短轨迹也留出最后一小段时间扩开爆区。</summary>
    /// <param name="duration">离手后这一份法术的总时长。</param>
    private static float CollapseAfter(float duration) =>
        Mathf.Min(ChargeTime, duration - Mathf.Min(BurstSpread, duration * .10f));

    /// <summary>在坍缩确定的地面中心记录触地，再让展开的前沿逐次确认触敌。</summary>
    /// <param name="effect">四代推进后的阵位时点。</param>
    private static void CollectCollapse(SpellEffectContext effect)
    {
        CoreCharge charge = ChargeFor(effect.Part);
        SpellInstance part = effect.Part;
        float age = part.Frame.Age;
        float collapse = CollapseAfter(part.Recipe.Duration);
        if (age < collapse) return;
        if (!charge.Collapsed)
        {
            Vector3 point = part.Recipe.Trajectory(part.Step, collapse);
            if (!charge.CanPull() || !charge.Cast.Allows(point, part.Step.FollowPermission) ||
                !charge.Cast.DryFoot(point, true) || !charge.ConfirmPayment()) return;
            charge.Collapse(part.FrameAt(point, collapse));
            effect.Emit(new SpellEvent(SpellEventKind.Ground, charge.Centre, amount: charge.Radius));
        }

        float front = effect.Result.Kind == SpellEventKind.Expired ? charge.Radius :
            BlastFront(charge.Radius, age - charge.BurstAt);
        if (front <= charge.Front) return;
        charge.Front = front;
        foreach (var actor in charge.Cast.Opponents(charge.Centre, front, part.Step.TargetId))
        {
            Vector2 point = actor.Foot;
            if (actor.Foot.z > 1.4f || !charge.Cast.Allows(point) || !charge.Hits.Add(actor.Id)) continue;
            float distance = Vector2.Distance(point, charge.Centre) / charge.Radius;
            effect.Emit(new SpellEvent(SpellEventKind.Actor,
                new Vector3(point.x, point.y, actor.Foot.z), actor.Id, BlastStrength(distance)));
        }
    }

    /// <summary>用已经取得的阵位资料推进有限时间的实际地面牵引。</summary>
    /// <param name="effect">释放、进度或收尾事件。</param>
    private static void ApplyPull(SpellEffectContext effect)
    {
        CoreCharge charge = ChargeFor(effect.Part);
        charge.ConfirmPulls(effect);
        SpellFrame frame = effect.Part.Frame;
        float collapse = CollapseAfter(effect.Part.Recipe.Duration);
        float remaining = collapse - frame.Age;
        if (remaining <= 0f || frame.Age < charge.NextPull || !charge.CanPull()) return;
        Vector2 centre = frame.Position;
        float radius = PullRadius * GroundScale(frame.Size);
        if (!charge.AllowsPull(centre, radius)) return;
        charge.NextPull = frame.Age + PullInterval;
        float progress = frame.Age / collapse;
        float speed = Mathf.Lerp(2.5f, 6.2f, progress);
        float duration = Mathf.Min(PullInterval, remaining);
        if (charge.Cast.Local is { } scene)
        {
            foreach (var body in charge.Cast.LocalTargets(centre, radius))
            {
                Vector2 inward = centre - (Vector2)body.Foot;
                if (body.Foot.z > .03f || inward.sqrMagnitude < .0001f || !scene.ClearPath(body.Foot, centre) ||
                    !charge.ConfirmPayment()) continue;
                charge.RememberPull(body.Id, body.Foot, centre);
                body.Push(charge.Cast.Now, Vector2.ClampMagnitude(inward, speed * duration), 0, duration);
            }
            return;
        }
        EventSystemHub.Publish(new CombatGroundPull(charge.SourceId, charge.Kingdom, effect.Part.Step.TargetId,
            centre, radius, speed, duration,
            charge.Damage.AttackerPowerLevel, () => charge.CanPull() && charge.AllowsPull(centre, radius),
            (id, point) => charge.RememberPull(id, point, centre), charge.ConfirmPayment));
    }

    /// <summary>对确认的坍缩触点请求火伤，只把实际扣血或盾挡回报给四代。</summary>
    /// <param name="effect">受爆区前沿碰到的人物。</param>
    private static void ApplyBlastDamage(SpellEffectContext effect)
    {
        CoreCharge charge = ChargeFor(effect.Part);
        if (charge.Cast.Allows(effect.Result.Point)) charge.Cast.QueueHit(effect, charge.Damage, effect.Result.Amount);
    }

    /// <summary>只在爆区扩大时提交新的点火范围，沿用原来的地块与建筑保护。</summary>
    /// <param name="effect">爆区外沿已更新的时点。</param>
    private static void IgniteGround(SpellEffectContext effect)
    {
        CoreCharge charge = ChargeFor(effect.Part);
        if (charge.Front <= charge.IgnitedFront || !charge.Cast.Allows(charge.Centre)) return;
        charge.IgnitedFront = charge.Front;
        if (charge.Cast.Local is { } scene)
        {
            float radius = charge.Front * HeatReach;
            for (int y = Mathf.FloorToInt(charge.Centre.y - radius); y <= charge.Centre.y + radius; y++)
            for (int x = Mathf.FloorToInt(charge.Centre.x - radius); x <= charge.Centre.x + radius; x++)
            {
                Vector2 point = new(x + .5f, y + .5f);
                if ((point - charge.Centre).sqrMagnitude <= radius * radius && charge.Cast.DryFoot(point, false) &&
                    scene.ClearPath(charge.Centre, point) && scene.Burning.Add(scene.Site(point))) scene.Changes++;
            }
            return;
        }
        EventSystemHub.Publish(new CombatIgnition(charge.SourceId, charge.Kingdom, charge.Centre,
            new CombatFootprint(charge.Forward, 1f), charge.Front * HeatReach, 0f, charge.Cast.Order.WorldScope,
            charge.Combustion, null, null));
    }

    /// <summary>坍缩后的余热间歇作用，只烧到贴着干地的敌人。</summary>
    /// <param name="effect">四代推进余热的时点。</param>
    private static void ApplyResidualHeat(SpellEffectContext effect)
    {
        CoreCharge charge = ChargeFor(effect.Part);
        if (!charge.Collapsed) return;
        float age = effect.Part.Frame.Age - charge.BurstAt;
        if (age < charge.NextHeat || age >= HeatLifetime || !charge.Cast.Allows(charge.Centre)) return;
        charge.NextHeat = age + HeatInterval;
        var cast = charge.Cast;
        foreach (var actor in cast.Opponents(charge.Centre, charge.Radius * HeatReach, effect.Part.Step.TargetId))
        {
            if (actor.Foot.z > .25f || !cast.Allows(actor.Foot) ||
                (cast.Local?.Wet(Vector2Int.FloorToInt(actor.Foot)) ?? actor.Person.current_tile?.Type.liquid != false)) continue;
            cast.QueueHit(effect, charge.Damage, HeatStrength,
                new SpellEvent(SpellEventKind.Actor, actor.Foot, actor.Id), report: false);
        }
    }

    /// <summary>所有烬星的活动事件都发生在四代取得阵位之后。</summary>
    /// <param name="part">应该已经准备好的阵位。</param>
    private static CoreCharge ChargeFor(SpellInstance part) =>
        charges.TryGetValue(part, out CoreCharge charge) ? charge :
            throw new InvalidOperationException("烬星阵位还未准备");

    /// <summary>从四代的尺寸与轨迹读取烬星的原画法。</summary>
    private sealed class StarShape : SpellShape, IWorldSpellContactFollow, ISceneBody
    {
        /// <summary>可换阵位和轨迹，每份仍由真实扣血打断。</summary>
        /// <param name="recipe">四代合成后的配方。</param>
        public bool CanSchedule(SpellRecipe recipe) =>
            recipe.Contact.Query == SpellEventKind.Interrupted && recipe.Contact.Stop == SpellEventKind.Interrupted;

        /// <summary>凝火开始时取得这一份的扣血监听。</summary>
        /// <param name="part">四代安排的阵位。</param>
        /// <param name="cast">实际施放的宿主。</param>
        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            var charge = new CoreCharge(part, cast);
            charges.Add(part, charge);
            return charge;
        }

        /// <summary>牵引地面轮廓随阵位移动，画法和装饰读取同一尺寸。</summary>
        /// <param name="frame">四代提供的位置和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            float radius = PullRadius * GroundScale(frame.Size);
            return new SpellVolume(frame.Position, new Vector3(radius, radius, .7f * frame.Size.z), frame.Forward, true);
        }

        /// <summary>沿用原画法，在牵引开始前点亮地面和暗核。</summary>
        /// <param name="frame">当前蓄势时点和阵位。</param>
        /// <param name="brush">持有画层的四代画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) PaintCore(frame, world, frame.Age, 0f);
        }

        /// <summary>沿四代的实际轨迹绘制内卷和暗核升起。</summary>
        /// <param name="frame">当前轨迹和外观尺寸。</param>
        /// <param name="brush">持有画层的四代画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float collapse = frame.Progress > 0f ? CollapseAfter(frame.Age / frame.Progress) : ChargeTime;
            if (frame.Age < collapse + PulseTime)
                PaintCore(frame, world, PullStart + frame.Age, Mathf.Clamp01(frame.Age / collapse));
        }

        /// <summary>从实际中断点播放原来的收暗画面。</summary>
        /// <param name="frame">确认时的外观姿态。</param>
        /// <param name="result">四代已经确认的结果。</param>
        /// <param name="brush">管理独立余势的四代画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind != SpellEventKind.Interrupted) return;
            Vector3 point = result.Point;
            float scale = GroundScale(frame.Size);
            float growth = frame.Size.z;
            float time = PullStart + frame.Age;
            EmberStarDrawing art = world.UseArt(frame.Seed, static root => new EmberStarDrawing(root));
            world.KeepArt(frame.Seed, .38f, age => art.DrawAt(point, scale, growth, time + age, 0f, 0f, -1f, age));
        }

        /// <summary>把本帧凝火的真实位置和外观倍率交给原画法。</summary>
        /// <param name="frame">四代提供的当前外观姿态。</param>
        /// <param name="world">管理画层的四代画笔。</param>
        /// <param name="time">从凝火开始算起的世界秒数。</param>
        /// <param name="pull">牵引和暗核抬升的进度。</param>
        private static void PaintCore(in SpellFrame frame, WorldSpellBrush world, float time, float pull)
        {
            EmberStarDrawing art = world.UseArt(frame.Seed, static root => new EmberStarDrawing(root));
            art.DrawAt(frame.Position, GroundScale(frame.Size), frame.Size.z, time, pull, 0f, -1f, -1f);
        }
    }

    /// <summary>跟随阵位直到结束的牵引与中断状态。</summary>
    private sealed class CoreCharge : IWorldSpellControl
    {
        /// <summary>这一份烬星及其真实牵引记录。</summary>
        private readonly SpellInstance part;
        private readonly Dictionary<long, (Vector2 Point, Vector2 Centre)> pulledFrom = new();
        private readonly HashSet<long> confirmedPulls = new();
        private WorldSpellBrush brush;
        private bool interrupted, ended;

        /// <summary>共用世界入口、施术者和冻结的敌我关系。</summary>
        internal WorldSpellCast Cast { get; }
        internal long SourceId { get; }
        internal Kingdom Kingdom { get; }
        private readonly long initialInjuries;

        /// <summary>这份坍缩首次触及的敌人和已经处理的地块。</summary>
        internal readonly HashSet<long> Hits = new();
        internal readonly CombustionHistory Combustion = new();

        /// <summary>在首次实际牵引时冻结的火伤以及爆开的实际地面位置。</summary>
        internal GetHitEvent Damage { get; private set; }
        internal Vector2 Centre { get; private set; }
        internal Vector2 Forward { get; private set; }
        internal float Radius { get; private set; }
        internal float BurstAt { get; private set; } = -1f;
        internal bool Collapsed => BurstAt >= 0f;

        /// <summary>已生效的前沿和各持续效果的计时。</summary>
        internal float Front, IgnitedFront, NextPull, NextHeat = HeatStart;

        /// <summary>从起势开始监听施术者的真实失血，四代退场时移除监听。</summary>
        /// <param name="part">当前的烬星阵位。</param>
        /// <param name="world">拥有这份阵位的四代施术。</param>
        internal CoreCharge(SpellInstance part, WorldSpellCast world)
        {
            this.part = part;
            Cast = world;
            SourceId = world.LocalCaster?.Id ?? world.Caster.id;
            Kingdom = world.AttackKingdom ?? world.Caster?.kingdom;
            initialInjuries = world.LocalCaster?.Injuries ?? 0;
            if (world.Local == null) ActorExtend.HealthLossConfirmed += OnHealthLost;
        }

        /// <summary>首次牵引前确认许可并结算原灵力费用和恢复时间。</summary>
        public bool CanRelease()
        {
            if (!CanPull() || !((ISpellWorld)Cast).CanPlace(part.Step, part.Volume)) return false;
            Damage = Cast.PrepareHit(part, BaseDamage, ElementComposition.Static.Fire);
            return true;
        }

        internal bool ConfirmPayment()
        {
            if (part.EffectPaid) return true;
            if (!CanPull() || !Cast.ConfirmEffect(part, () => Cast.Local != null || EmberStarSkills.BeginRecovery(Cast.Caster.GetExtend())))
                return false;
            return true;
        }

        /// <summary>用四代的结束条件停止失血中断的阵位。</summary>
        /// <param name="next">下一时点的轨迹。</param>
        /// <param name="results">本步实际产生的接触。</param>
        /// <param name="brush">宿主管理的画层。</param>
        public void CollectContacts(in SpellFrame next, List<SpellContact> results, WorldSpellBrush brush)
        {
            this.brush = brush;
            if (Cast.LocalCaster is { } author && author.Injuries != initialInjuries) interrupted = true;
            if (!Collapsed && (interrupted || !Cast.Allows(part.Recipe.Trajectory(part.Step,
                    Mathf.Min(next.Age, CollapseAfter(part.Recipe.Duration))))))
                results.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
        }

        /// <summary>收到真实扣血时立即停止等待中的牵引，下一拍让四代结束凝火。</summary>
        /// <param name="actor">真实扣血的人物。</param>
        /// <param name="attacker">伤害来源。</param>
        /// <param name="lost">确认扣除的生命。</param>
        /// <param name="point">伤害发生的位置。</param>
        private void OnHealthLost(Actor actor, BaseSimObject attacker, int lost, Vector3? point)
        {
            if (actor == Cast.Caster && lost > 0 && !Collapsed) interrupted = true;
        }

        /// <summary>参与实际受力结算前再次检查阵位和任务。</summary>
        internal bool CanPull() => !ended && !interrupted && !Collapsed && (Cast.LocalCaster?.Alive ?? Cast.Caster.isAlive()) &&
            Cast.Order.WorldScope?.IsValid() != false;

        /// <summary>牵引入口对整片范围作用，有任务边界时确保整个牵引区都获准。</summary>
        /// <param name="centre">本次实际牵引中心。</param>
        /// <param name="radius">本次实际牵引半径。</param>
        internal bool AllowsPull(Vector2 centre, float radius) =>
            Cast.Order.WorldScope == null ? Cast.Allows(centre) :
                ((ISpellWorld)Cast).CanPlace(part.Step,
                    new SpellVolume(centre, new Vector3(radius, radius, .7f), part.Frame.Forward, true));

        /// <summary>固定坍缩中心，原画法跟随实际扩张的前沿直到余势结束。</summary>
        /// <param name="frame">轨迹上发生坍缩的确切姿态。</param>
        internal void Collapse(in SpellFrame frame)
        {
            Centre = frame.Position;
            Radius = BlastRadius * GroundScale(frame.Size);
            Forward = frame.Forward;
            BurstAt = frame.Age;
            if (Cast.Local == null) ActorExtend.HealthLossConfirmed -= OnHealthLost;

            float visual = part.Recipe.ArtScale;
            float scale = GroundScale(frame.Size) * visual;
            float growth = frame.Size.z * visual;
            float burstAge = part.Frame.Age - BurstAt;
            float time = part.Recipe.Windup + BurstAt;
            EmberStarDrawing art = brush.UseArt(frame.Seed, static root => new EmberStarDrawing(root));
            brush.KeepArt(frame.Seed, HeatLifetime - burstAge, age =>
                art.DrawAt(Centre, scale, growth, time + age + burstAge, 0f, Front * visual, age + burstAge, -1f));
        }

        /// <summary>受力系统开始牵引时记下目标与中心，供位置变化确认。</summary>
        /// <param name="id">人物编号。</param>
        /// <param name="point">受力前脚点。</param>
        /// <param name="centre">这一拍实际使用的牵引中心。</param>
        internal void RememberPull(long id, Vector2 point, Vector2 centre)
        {
            if (!confirmedPulls.Contains(id)) pulledFrom[id] = (point, centre);
        }

        /// <summary>仅在人物确实向受力中心移动之后报告第一次牵引结果。</summary>
        /// <param name="effect">向四代回报实际位移的入口。</param>
        internal void ConfirmPulls(SpellEffectContext effect)
        {
            foreach (var entry in pulledFrom)
            {
                if (confirmedPulls.Contains(entry.Key)) continue;
                var actor = new SpellOperations.Recipient(Cast, entry.Key);
                if (!actor.Alive) continue;
                var (point, centre) = entry.Value;
                Vector2 current = actor.Foot;
                if ((current - centre).sqrMagnitude >= (point - centre).sqrMagnitude - .02f) continue;
                confirmedPulls.Add(entry.Key);
                effect.Emit(new SpellEvent(SpellEventKind.Pulled, current, entry.Key));
            }
        }

        /// <summary>自然结束、中断与取消都解除扣血监听。</summary>
        public void Dispose()
        {
            ended = true;
            if (Cast.Local == null) ActorExtend.HealthLossConfirmed -= OnHealthLost;
        }
    }
}
