using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>逐份施放资料。瞄点与出手点可由不同规则得到。</summary>
public readonly struct CastStep(Vector3 origin, Vector3 aim, Vector2 forward, float start, int index,
    long targetId = 0, SpellShape shape = null, bool isFollowUp = false, int formationIndex = 0,
    bool leadsWave = false, Vector2 castForward = default, float effectShare = 1f, string followPermission = null, ISpellWorld world = null,
    int member = -1)
{
    /// <summary>轨迹查询沿用创建阵位时的世界，移动起点时一起保留。</summary>
    internal ISpellWorld World { get; } = world;
    public Vector3 Origin { get; } = origin;
    public Vector3 Aim { get; } = aim;
    public Vector2 Forward { get; } = forward;
    public float Start { get; } = start;
    public int Index { get; } = index;
    public long TargetId { get; } = targetId;
    public SpellShape Shape { get; } = shape;
    public bool IsFollowUp { get; } = isFollowUp;
    public int FormationIndex { get; } = formationIndex;
    /// <summary>原生一组中的序号，分批放行后仍用于原术的轨迹和选敌。</summary>
    internal int Member { get; } = member < 0 ? formationIndex : member;
    /// <summary>这一份是同拍第一份，可以驱动人物再次发力。</summary>
    internal bool LeadsWave { get; } = leadsWave;
    /// <summary>整拍的人物朝向，与单个扇形阵位的朝向分别保留。</summary>
    internal Vector2 CastForward { get; } = castForward;
    /// <summary>分拍恢复从总量里分到的份额。</summary>
    internal float EffectShare { get; } = effectShare;
    /// <summary>此处执行的独立后招还需要的许可。</summary>
    internal string FollowPermission { get; } = followPermission;
}

/// <summary>空间判定得到的触点及它在本步中发生的先后。</summary>
public readonly struct SpellContact(float fraction, SpellEvent result, Action confirm = null, Func<SpellContact?> refresh = null)
{
    public float Fraction { get; } = fraction;
    public SpellEvent Result { get; } = result;
    internal void Confirm() => confirm?.Invoke();
    /// <summary>可耗尽的护面在确认时重新求交。前一击破盾后能继续找到更远的一面。</summary>
    internal Func<SpellContact?> Refresh { get; } = refresh;
}

/// <summary>游戏侧提供地图、人物和结果记录。形态和词条不接管这些入口。</summary>
public interface ISpellWorld
{
    bool CanPlace(in CastStep step, in SpellVolume volume);
    void CollectContacts(SpellInstance part, in SpellFrame next, List<SpellContact> results);
    void Report(SpellInstance part, in SpellEvent result);
}

/// <summary>有些形态要暂时接管实际人物，按阵位明确取得、复核和归还控制。</summary>
public interface ISpellWorldParts
{
    bool BeginPart(SpellInstance part);
    void UpdatePreparation(SpellInstance part);
    bool CanRelease(SpellInstance part);
    void EndPart(SpellInstance part);
}

internal interface ISpellWorldOpening
{
    Vector3 OpeningAnchor(SpellInstance part);
    float OpeningSide { get; }
    bool PlanOpening(SpellRecipe recipe, IReadOnlyList<CastStep> steps, in CastAim aim, SpellEffectContext? trigger);
    /// <summary>待发份额可等候真实回执，也可因失去载体而撤回。</summary>
    bool ContinueOpening(SpellInstance part, float local, out bool wait);
    void PrepareBody(SpellInstance part);
    SpellContact? TraceDelivery(SpellInstance part, Vector3 from, Vector3 to);
    void DrawDelivery(SpellInstance part);
}

internal interface ISpellGroupBrush
{
    /// <summary>收束前保留实际触点，收束时这些点向同一位置汇合。</summary>
    void DrawRemnant(Vector2 point, string material, int seed, Vector3? destination, float progress);
}

internal interface ISpellGroupTargets
{
    /// <summary>每批只收一次敌人位置。</summary>
    IReadOnlyList<CastAim> CollectGroup(in CastAim aim, SpellRecipe recipe);
}

public interface ISpellWorldMotion
{
    Vector3 PositionAt(SpellInstance part, float age, Vector3 planned);
}

/// <summary>游戏可以暂缓依赖身体的动作，也可以在飞行途中截停法术的时钟。</summary>
internal interface ISpellWorldTime
{
    /// <summary>本份动作要用的身体此刻是否暂停。</summary>
    bool HoldBody(SpellInstance part);

    /// <summary>返回这一步还能走的比例。零表示保持当前位置和飞行时点。</summary>
    float TravelFraction(SpellInstance part, Vector3 from, Vector3 to);
}

/// <summary>给实际效果的上下文。后招与异步结算沿同一轮施放排队。</summary>
public readonly struct SpellEffectContext(SpellRunner runner, SpellInstance part, SpellEvent result,
    IReadOnlyList<Vector2> formationHits = null)
{
    public ISpellWorld World => runner.World;
    public SpellInstance Part { get; } = part;
    public SpellEvent Result { get; } = result;

    public bool Spawn(SpellRecipe recipe, in CastAim aim) => runner.Schedule(recipe, aim, Part.Depth + 1, trigger: this);

    internal bool Spawn(SpellRecipe recipe, in CastAim aim, Action<SpellEvent> onReleased) =>
        runner.Schedule(recipe, aim, Part.Depth + 1, onReleased, this);

    /// <summary>读取本批实际生效对象的脚点，后招按已学编排决定最多用几个。</summary>
    internal IReadOnlyList<Vector2> GroundHits() => formationHits ?? runner.GroundHits(Part, Result);

    internal void RecordGround(in SpellGroundFootprint area) => Part.Formation?.Record(Part, area);

    internal SpellEffectContext WithResult(in SpellEvent result) => new(runner, Part, result, formationHits);

    public void Delay(float seconds, Action<SpellEffectContext> apply) => runner.Delay(this, seconds, apply);

    public void AwaitResult(Func<Action<SpellEvent>, bool> enqueue) => runner.Await(Part, Result.Ground, enqueue);

    /// <summary>物体先停在真实触点，只让这笔直接伤害决定能否从那里继续。</summary>
    internal void AwaitImpact(Func<Action<SpellEvent>, bool> enqueue) =>
        runner.Await(Part, Result.Ground, enqueue, Part.AwaitingPenetration && Result.Target == Part.PenetrationTarget);

    /// <summary>把已经确认的结果交给下一轮，避免某条效果中的结果重入同一条规则。</summary>
    public void Emit(in SpellEvent result) => runner.Emit(Part, result);
}

/// <summary>一次释放中的实际实例。绘制只能读取已推进的状态。</summary>
public sealed partial class SpellInstance
{
    private readonly HashSet<(int Rule, long Target)> applied = new();
    private readonly HashSet<long> touched = new();
    private Dictionary<int, float> cooldowns;
    internal readonly SpellRecipe Recipe;
    internal readonly int Depth;
    internal bool Started, Released, Ended;
    internal readonly bool TracksTravel;
    /// <summary>本片上次贴地位置与下次持续接触时点。</summary>
    internal Vector2Int? LastSurface;
    internal float NextSurfaceAt;
    internal float NextPulse;
    internal float TransitAge;
    /// <summary>阵位与出手点分离时，投送从实际离手时的出口开始，离手后不再跟随。</summary>
    internal Vector3 SourceOutlet;
    /// <summary>由独立护持法体提供的持续关系。移除或换人后不能继续寄印。</summary>
    internal Func<long, bool> HoldsStatus;
    internal bool InTransit => Released && Recipe.Source != null && TransitAge < Recipe.Source.Transit;
    internal bool AimLocked;
    /// <summary>同一人物的上一段实际路线。</summary>
    internal SpellInstance PreviousRoute;
    /// <summary>上一段是否真正抵达。</summary>
    internal bool Arrived;
    /// <summary>本份已归还人物控制。</summary>
    internal bool Settled;
    internal bool EffectPaid;
    /// <summary>原法体的序号。护身类可以增强现有护持，不重新争夺持有权。</summary>
    internal int EchoOf = -1;
    internal Action<SpellEvent> NotifyRelease;
    /// <summary>持续调遣时才持有运动进度，结束后随实例释放。</summary>
    internal SpellSortie Sortie;
    /// <summary>回阵时复核最初绑定的移动挂点。</summary>
    internal delegate bool StationReader(out Vector3 point);
    internal StationReader Station;
    /// <summary>同一阵内紧邻的待发成员。任一方离阵时这条防线断开。</summary>
    internal SpellInstance Neighbour;
    /// <summary>本拍实际相连的另一端，和碰撞共用。</summary>
    internal Vector3? GuardTip;
    internal SpellRunner.FormationGround Formation;
    /// <summary>普通阵位各自开始准备，环阵所有阵位在同一个时点开始。</summary>
    internal float PreparationAt { get; set; }
    internal float RingRadius { get; set; }
    internal Vector3 OpeningAnchor { get; private set; }
    internal Vector3 NominalOrigin { get; private set; }
    internal Vector2 NominalForward { get; private set; }
    private Vector3 departureVelocity;
    private Vector3 nativeVelocityCorrection;
    private bool behind;
    private float Side => (Step.FormationIndex & 1) == 0 ? 1f : -1f;

    /// <summary>本份动作已经跳过的世界秒数，离开暂停后沿原时点继续。</summary>
    internal float PausedSeconds;

    public CastStep Step { get; private set; }
    public SpellFrame Frame { get; internal set; }
    public SpellVolume Volume => Recipe.Shape.Measure(Frame);
    public bool IsFollowUp => Depth > 0;
    public float Duration { get; internal set; }
    public SpellEventKind Queries => Recipe.Contact.Query;
    public float ContactForce => Recipe.Contact.Force * RemainingForce;
    /// <summary>记录本法体逐次穿行或防守后的实际余力。</summary>
    internal float RemainingForce = 1f;
    internal float RemainingSize = 1f;
    /// <summary>本次已由真实作用积蓄的面积增量。</summary>
    internal float StoredArea;
    /// <summary>出手时所凭原件的长期编号。迟到的实伤回执还持有本段，此时在场的临时阵位已经收回。</summary>
    internal string Pledge;

    /// <summary>只增加尚未收取的部分，穿行已损失的份额按比例保留。</summary>
    internal void Accumulate(float area)
    {
        float next = Mathf.Clamp(StoredArea + area, StoredArea, 2f);
        RemainingSize *= Mathf.Sqrt((1f + next) / (1f + StoredArea));
        StoredArea = next;
        Frame = FrameAt(Frame.Position, Frame.Age);
    }
    internal int PenetrationsLeft;
    internal long PenetrationTarget;
    internal bool AwaitingPenetration => PenetrationTarget != 0;
    internal float PenetrationResumeAt;
    internal bool PenetrationReceiptQueued;
    internal bool HasTouched(long target) => touched.Contains(target);
    /// <summary>与实际接触去重共用，供只在未遇人时生效的落地作用读取。</summary>
    internal bool HasHitActor => touched.Count!=0;
    public float Barrier { get; internal set; }
    public IReadOnlyList<string> Traits { get; }

    /// <summary>查询另一时刻的真实轮廓，供同一份实例的扫掠计算使用。</summary>
    public SpellVolume VolumeAt(in SpellFrame frame) => Recipe.Shape.Measure(frame);

    internal SpellInstance(SpellRecipe recipe, in CastStep step, int depth, string[] traits)
    {
        Recipe = recipe;
        Depth = depth;
        Step = step;
        PreparationAt = step.Start - recipe.Preparation;
        NominalOrigin = step.Origin;
        NominalForward = step.Forward;
        Duration = recipe.Duration;
        Frame = FrameAt(step.Origin, 0f);
        Barrier = recipe.Contact.Barrier * recipe.Stability;
        PenetrationsLeft = recipe.Penetrations;
        Traits = Array.AsReadOnly(traits);
        NextPulse = recipe.PulseInterval;
        TracksTravel = ListensToTravel(recipe.Effects) || ListensToTravel(recipe.ContactEvents);
    }

    private static bool ListensToTravel(IReadOnlyList<EffectRule> rules)
    {
        foreach (EffectRule rule in rules)
            if ((rule.Events & SpellEventKind.Travelled) != 0) return true;
        return false;
    }

    internal SpellFrame FrameAt(Vector3 position, float age)
    {
        Vector3 size = SpellScale.Sample(Recipe, age, Duration, RemainingSize);
        Vector3 travelled = position - Frame.Position;
        Vector2 forward = Frame.Forward;
        if (((Vector2)travelled).sqrMagnitude > 1e-6f && age > 0f) forward = ((Vector2)travelled).normalized;
        if (forward.sqrMagnitude <= 1e-6f) forward = Step.Forward;
        float interval = age - Frame.Age;
        Vector3 velocity = interval > 0f ? travelled / interval : Frame.Velocity;
        float landed = Recipe.AfterTravel > 0f && age >= Duration ? age - Duration : -1f;
        return new SpellFrame(position, forward, size, age, Mathf.Clamp01(age / Duration), Step.Index, velocity, Step.Aim,
            landed,tension:Recipe.Tension);
    }

    internal bool AcceptContact(in SpellEvent result) =>
        result.Kind != SpellEventKind.Actor || Recipe.Contact.RepeatContacts || touched.Add(result.Target);

    /// <summary>在离手前更新实际出手点；需要锁定身体某处时可一同更新瞄点。</summary>
    public void MoveOrigin(Vector3 origin, Vector2 forward, Vector3? aim = null, long? targetId = null)
    {
        if (Released || Ended) return;
        NominalOrigin = origin;
        NominalForward = forward;
        PlaceLaunch(origin, forward, aim, targetId);
    }

    private void PlaceLaunch(Vector3 origin, Vector2 forward, Vector3? aim = null, long? targetId = null)
    {
        Step = new CastStep(origin, aim ?? Step.Aim, forward, Step.Start, Step.Index, targetId ?? Step.TargetId,
            Step.Shape, Step.IsFollowUp, Step.FormationIndex, Step.LeadsWave, Step.CastForward, Step.EffectShare, Step.FollowPermission, Step.World, Step.Member);
        Frame = new SpellFrame(origin, forward, Frame.Size, 0f, 0f, Step.Index, aim: Step.Aim);
    }

    /// <summary>重新调遣只更新这一段的实际起点和目标，沿用原来的时钟、序号、命中记录和费用。</summary>
    internal void Reassign(in CastAim target)
    {
        Step = new CastStep(Frame.Position, target.Target, target.Forward, Step.Start, Step.Index, target.TargetId,
            Step.Shape, Step.IsFollowUp, Step.FormationIndex, Step.LeadsWave, Step.CastForward, Step.EffectShare,
            Step.FollowPermission, Step.World, Step.Member);
    }

    internal void PrepareOpening(float remaining, Vector3 anchor, float side)
    {
        if (Recipe.Opening.Seconds <= 0f) return;
        OpeningAnchor = anchor;
        float sign = Side * side;
        SpellLaunchPose pose = Recipe.Opening.SampleToward(anchor, NominalOrigin, Step.Aim, NominalForward,
            Recipe.Opening.Seconds - remaining, sign);
        PlaceLaunch(pose.Position, pose.Facing(NominalForward));
        departureVelocity = pose.Velocity;
        behind = pose.Behind;
        Frame = new SpellFrame(pose.Position, Step.Forward, Frame.Size, 0f, 0f, Step.Index, pose.Velocity, Step.Aim);
    }

    /// <summary>在等待离阵时跟随施术者，已经离开的阵位由原弹道推进。</summary>
    internal void PrepareRing(float age, Vector3 anchor)
    {
        OpeningAnchor = anchor;
        Vector2 axis = Step.CastForward.sqrMagnitude > .001f ? Step.CastForward : NominalForward;
        if (Recipe.Swarm is { } swarm)
        {
            if (Recipe.Source != null) anchor = OpeningAnchor = NominalOrigin;
            var placement = Recipe.Source?.Kind == SpellSourceKind.Gate
                ? new SpellLaunchPose(anchor, default, false)
                : swarm.Sample(anchor, anchor, axis, Recipe.Arrangement.FirstSlot + Step.FormationIndex, age, swarm.Extent * .25f);
            Vector2 facing = Step.Aim - placement.Position;
            behind = placement.Behind;
            PlaceLaunch(placement.Position, facing.sqrMagnitude > .0001f ? facing.normalized : axis);
            Frame = new SpellFrame(placement.Position, Step.Forward, Frame.Size, 0f, 0f, Step.Index, placement.Velocity, Step.Aim);
            return;
        }
        var formation = new SpellRingFormation(Recipe.Count, RingRadius, SpellRingFormation.Phase(axis));
        SpellLaunchPose pose = formation.Sample(anchor, anchor, Step.FormationIndex, age);
        Vector2 heading = Step.Aim - pose.Position;
        Vector2 direction = heading.sqrMagnitude > .001f ? heading.normalized :
            ((Vector2)(formation.Slot(anchor, Step.FormationIndex, age) - anchor)).normalized;
        PlaceLaunch(pose.Position, direction);
        behind = pose.Behind;
        Frame = new SpellFrame(pose.Position, direction, Frame.Size, 0f, 0f, Step.Index, pose.Velocity, Step.Aim);
    }

    /// <summary>外部器物从真正脱离挂点的位置限制飞行落点。</summary>
    internal void LimitAim(float range)
    {
        Vector2 offset = Step.Aim - Step.Origin;
        if (offset.sqrMagnitude <= range * range) return;
        Vector2 clamped = (Vector2)Step.Origin + offset.normalized * range;
        PlaceLaunch(Step.Origin, Step.Forward, new Vector3(clamped.x, clamped.y, Step.Aim.z));
        Frame = new SpellFrame(Step.Origin, Step.Forward, Frame.Size, 0f, 0f, Step.Index, departureVelocity, Step.Aim);
    }

    internal void ConfirmOpening()
    {
        if (Recipe.Opening.Seconds <= 0f || Recipe.FlightRoute != SpellFlightRoute.Native) return;
        const float step = .003f;
        Vector3 nativeVelocity = (Recipe.Trajectory(Step, step) - Recipe.Trajectory(Step, 0f)) / step;
        nativeVelocityCorrection = departureVelocity - nativeVelocity;
    }

    /// <summary>绘制和分段碰撞共用已编排的路线，包含换阵、折返和起手速度。</summary>
    internal Vector3 PlannedAt(float age)
    {
        age = Mathf.Clamp(age, 0f, Duration);
        if (Sortie != null) return Sortie.At(this, age);
        if (Recipe.Swarm is { Path.Length: > 0 } swarm) return swarm.Travel(Step, age, Duration, Side);
        if (Recipe.FlightRoute != SpellFlightRoute.Native)
            return SpellFlight.At(Recipe.FlightRoute, Step.Origin, Step.Aim, departureVelocity, Step.Forward, age, Duration, Side);
        Vector3 planned = Recipe.Trajectory(Step, age);
        return Recipe.Opening.Seconds > 0f
            ? SpellFlight.Carry(planned, nativeVelocityCorrection, age, Mathf.Min(.18f, Duration * .5f)) : planned;
    }

    internal bool AcceptEffect(int rule, SpellRepeat repeat, long target) => repeat switch
    {
        SpellRepeat.OncePerPart => applied.Add((rule, 0L)),
        SpellRepeat.OncePerTarget => applied.Add((rule, target)),
        _ => true,
    };

    internal bool IsCoolingDown(int rule, float now) =>
        cooldowns != null && cooldowns.TryGetValue(rule, out float until) && now < until;

    internal void SetCooldown(int rule, float until) => (cooldowns ??= new())[rule] = until;

    internal void DrawPreparation(float now, ISpellBrush brush)
    {
        float age = now - PreparationAt;
        if (age >= 0f && Recipe.Gathering is { } points && brush is ISpellGroupBrush painter)
            for (int index = 0; index < points.Count; index++)
                painter.DrawRemnant(points[index], Recipe.Material, index, Step.Origin, Mathf.Clamp01(age / Recipe.Preparation));
        if (Recipe.Preparation <= 0f || age < 0f) return;
        if (Recipe.Source is { LockAhead: > 0f } source)
        {
            if (!AimLocked) return;
            age = Mathf.Max(0f, age - (Recipe.Preparation - source.LockAhead));
        }
        float formTime = Recipe.Source is { LockAhead: > 0f } locked ? locked.LockAhead :
            Recipe.FormsRing ? SpellRingFormation.FormSeconds : Recipe.Preparation;
        var forming = new SpellFrame(Step.Origin, Step.Forward, Frame.Size,
            age, Mathf.Clamp01(age / formTime), Step.Index, Frame.Velocity, Step.Aim, contactSize: Frame.Size,
            movingPreparation: Recipe.FormsRing || Recipe.Opening.Seconds > 0f, behind: behind, inRing: Recipe.FormsRing,tension:Recipe.Tension);
        if (Recipe.Illustration?.Invoke(forming, brush, true) != true) Recipe.Shape.DrawPreparation(forming, brush);
        if (brush is ISpellDetailBrush details)
        {
            details.PaintShadow(forming, Recipe, forming.Progress);
            details.PaintMaterial(forming, Recipe, true);
        }
    }

    public void DrawFeedback(in SpellEvent result, ISpellBrush brush)
    {
        Recipe.Shape.DrawFeedback(Frame, result, brush);
        Recipe.Reaction?.Invoke(Frame, result, brush);
    }

    /// <summary>主体和表面装饰使用与实际接触同一帧的姿态和尺寸。</summary>
    public void Draw(ISpellBrush brush, IReadOnlyDictionary<string, SpellDecoration> decorations)
    {
        if (Recipe.Illustration?.Invoke(Frame, brush, false) != true) Recipe.Shape.Draw(Frame, brush);
        var details = brush as ISpellDetailBrush;
        details?.PaintShadow(Frame, Recipe, 1f);
        details?.PaintMaterial(Frame, Recipe, false);
        if (Traits.Count == 0 || Recipe.Shape.Ornament(Frame,brush) is not { } volume) return;
        foreach (string trait in Traits)
            if (decorations.TryGetValue(trait, out SpellDecoration decorate)) decorate(Frame, volume, brush);
    }
}

/// <summary>从阵位、轨迹到确认事件的同一条执行路径。</summary>
public sealed partial class SpellRunner(ISpellWorld world)
{
    private const int MaxChainDepth = 8;
    internal const int MaxParts = 1024;
    private readonly List<SpellInstance> parts = new();
    private readonly List<SpellContact> contacts = new();
    private readonly Queue<(SpellInstance Part, SpellEvent Event)> pending = new();
    /// <summary>同一落区的结算回报先归齐，再让逐脚等接续处理。</summary>
    private readonly Dictionary<SpellInstance, List<GroundSettlement>> groundSettlements = new();
    private sealed class GroundSettlement(SpellGroundFootprint area)
    {
        internal readonly SpellGroundFootprint Area = area;
        internal int Waiting;
    }
    private readonly List<(float At, SpellEffectContext Context, Action<SpellEffectContext> Apply)> delayed = new();
    private HashSet<(int Formation, EffectRule Rule, long Target)> formationEffects;
    /// <summary>整次施放已用过的招式规则，阵列内的分体共用。</summary>
    private HashSet<EffectRule> castEffects;
    private List<FormationGround> formations;
    private Dictionary<(int Group, EffectRule Rule), SpellDamageGate> damageGates;
    private Dictionary<(int Group, EffectRule Rule), List<SpellGroundFootprint>> transferredGround;
    /// <summary>仅多阶段术需要记录每批各自的触发次数。</summary>
    private Dictionary<(int Group, EffectRule Rule), int> stageCounts;
    private int waiting, nextIndex;

    /// <summary>只为借整阵地面的规则收集真正生效的阵位和结算。</summary>
    internal sealed class FormationGround
    {
        private sealed class Trigger
        {
            internal SpellInstance Part;
            internal SpellEvent First;
            internal readonly Dictionary<long, Vector2> Hits = new();
            internal Dictionary<int, Vector2> Sites;
        }

        private readonly Dictionary<SpellInstance, SpellGroundFootprint> fixedAreas = new();
        private readonly Dictionary<SpellInstance, List<SpellGroundFootprint>> otherAreas = new();
        private readonly Dictionary<EffectRule, Trigger> triggers = new();
        internal int Remaining, Waiting, Queued;

        internal void Record(SpellInstance part, in SpellGroundFootprint area) => fixedAreas[part] = area;

        internal void Capture(EffectRule rule, SpellInstance part, in SpellEvent result, bool eligible)
        {
            if (!triggers.TryGetValue(rule, out var entry)) triggers.Add(rule, entry = new Trigger());
            if (eligible && rule.GatherMinimum > 0)
            {
                entry.Sites ??= new();
                entry.Sites[part.Step.Index] = result.RecipientFoot ?? (Vector2)result.Point;
            }
            if (eligible && entry.Part == null)
            {
                entry.Part = part;
                entry.First = result;
            }
            if (result.Target != 0 && result.Subject == SpellSubject.Actor && result.Amount > 0f &&
                !entry.Hits.ContainsKey(result.Target))
                    entry.Hits.Add(result.Target, result.RecipientFoot ?? (Vector2)result.Point);
        }

        internal void Observe(SpellInstance part, in SpellEvent result)
        {
            if (result.Ground is not { } area || fixedAreas.ContainsKey(part)) return;
            if (!otherAreas.TryGetValue(part, out var areas)) otherAreas.Add(part, areas = new());
            foreach (var previous in areas)
                if (previous.SameArea(area)) return;
            areas.Add(area);
        }

        /// <summary>同一批落点只画一次，多个分支共用。</summary>
        internal void Draw(ISpellGroupBrush painter)
        {
            foreach (var entry in triggers.Values)
            {
                if (entry.Sites == null) continue;
                foreach (var point in entry.Sites)
                    painter.DrawRemnant(point.Value, entry.Part.Recipe.Material, point.Key, null, 0f);
                break;
            }
        }

        internal void Finish(SpellRunner runner)
        {
            if (triggers.Count == 0) return;
            var areas = new List<SpellGroundFootprint>();
            foreach (var area in fixedAreas.Values)
                if (area.Cells?.Count != 0) areas.Add(area);
            foreach (var entry in otherAreas)
                if (!fixedAreas.ContainsKey(entry.Key)) areas.AddRange(entry.Value);
            SpellGroundFootprint? ground = areas.Count > 0 ? SpellGroundFootprint.Combine(areas) : null;
            foreach (var pair in triggers)
            {
                var trigger = pair.Value;
                if (trigger.Part == null) continue;
                if (pair.Key.GatherMinimum > 0)
                {
                    if (trigger.Sites == null || trigger.Sites.Count < pair.Key.GatherMinimum) continue;
                    var points = new List<Vector2>(trigger.Sites.Values);
                    Vector2 centre = default;
                    foreach (var point in points) centre += point;
                    centre /= points.Count;
                    Vector2 nearest = points[0];
                    foreach (var point in points)
                        if ((point - centre).sqrMagnitude < (nearest - centre).sqrMagnitude) nearest = point;
                    var focus = new SpellEvent(trigger.First.Kind, nearest, direction: trigger.First.Direction);
                    pair.Key.Apply(new SpellEffectContext(runner, trigger.Part, focus, points));
                    continue;
                }
                var result = ground is { } area ? trigger.First.OnGround(area) : trigger.First;
                pair.Key.TryApplyOnce(new SpellEffectContext(runner, trigger.Part, result,
                    new List<Vector2>(trigger.Hits.Values)));
            }
        }
    }
    private float current;
    private bool cancelled;

    internal ISpellWorld World { get; } = world;
    private ISpellWorldParts WorldParts => World as ISpellWorldParts;
    internal IReadOnlyList<SpellInstance> Parts => parts;
    public bool Completed => pending.Count == 0 && waiting == 0 && parts.Count == 0 && delayed.Count == 0 && (formations == null || formations.Count == 0);

    /// <summary>从实际离手的一份生成一个预付阵位。不会重排全阵、重复施法源、重新选敌或接续整条后招。</summary>
    internal bool Echo(SpellInstance original, Action<SpellEvent> released)
    {
        var recipe = original.Recipe;
        var fired = original.Step;
        if (cancelled || !original.Released || original.IsFollowUp || fired.World != World ||
            nextIndex >= MaxParts || recipe.SingleActivation || recipe.EffectCost > 0f || recipe.NeedsMotion)
            return false;
        var one = SingleMember(recipe);
        var step = new CastStep(fired.Origin, fired.Aim, fired.Forward, current + .12f, nextIndex,
            fired.TargetId, fired.Shape, true, 0, false, fired.CastForward, fired.EffectShare,
            fired.FollowPermission, World, fired.Member);
        var extra = new SpellInstance(one, step, 1, recipe.PreparedTraits)
        {
            NotifyRelease = released, EchoOf = fired.Index
        };
        return QueueMember(extra);
    }

    /// <summary>直接从触点发出一份已分好的法体。接回原来那一份的份额，不触发新的起手或整阵投送。</summary>
    internal bool SendMember(SpellRecipe recipe, in CastAim aim, float share, out int index)
    {
        index = nextIndex;
        if (cancelled || nextIndex >= MaxParts || recipe.Count != 1 || !recipe.Allocated ||
            recipe.Arrangement != null || recipe.Source != null || recipe.PreparedTraits == null)
            return false;
        var step = new CastStep(aim.Source, aim.Target, aim.Forward, current, index,
            aim.TargetId, recipe.Shape, false, 0, true, aim.Forward, share, null, World, 0);
        return QueueMember(new SpellInstance(recipe, step, 0, recipe.PreparedTraits));
    }

    private bool QueueMember(SpellInstance extra)
    {
        if (!World.CanPlace(extra.Step, extra.Volume)) return false;
        parts.Add(extra);
        nextIndex++;
        return true;
    }

    /// <summary>取已发出的这一份。复响和反射都不能重新布阵、请求依托或再发整串后招。</summary>
    internal static SpellRecipe SingleMember(SpellRecipe recipe)
    {
        var one = recipe.Copy();
        one.Arrangement = null;
        one.Source = null;
        one.Opening = default;
        one.Windup = 0f;
        one.Companions = null;
        one.CastOrder = null;
        one.KeepsCastDamageOrigin = false;
        one.Effects = WithoutContinuations(one.Effects);
        one.ContactEvents = WithoutContinuations(one.ContactEvents);
        return one;
    }

    /// <summary>保留原作用和词条，移除需另行排程的法术。</summary>
    private static IReadOnlyList<EffectRule> WithoutContinuations(IReadOnlyList<EffectRule> rules)
    {
        for (int i = 0; i < rules.Count; i++)
        {
            if (rules[i].Continuation == null) continue;
            var kept = new List<EffectRule>(rules.Count - 1);
            foreach (var rule in rules)
                if (rule.Continuation == null) kept.Add(rule);
            return kept;
        }
        return rules;
    }

    /// <summary>验证整个阵列后一起排入队列，发现无效阵位时拒绝整次请求。</summary>
    public bool Schedule(SpellRecipe recipe, in CastAim aim) => Schedule(recipe, aim, 0);

    /// <summary>为另一个执行器已经确认的结果建立同一次施放的接续来源。</summary>
    /// <param name="recipe">只含结果规则的配方。</param>
    /// <param name="aim">原施放的出手点、瞄点和方向。</param>
    internal SpellInstance ExternalSource(SpellRecipe recipe, in CastAim aim)
    {
        var step = new CastStep(aim.Source, aim.Target, aim.Forward, current, nextIndex++, aim.TargetId);
        return new SpellInstance(recipe, step, 0, []);
    }

    internal bool Schedule(SpellRecipe recipe, in CastAim aim, int depth, Action<SpellEvent> onReleased = null,
        SpellEffectContext? trigger = null, FormationGround parentFormation = null)
    {
        if (cancelled || depth > MaxChainDepth) return false;
        if (recipe.PreparedTraits == null) recipe = RecipeComposer.Compose(recipe);
        if (!recipe.Allocated && World is ISpellScaleSource source) recipe = source.Allocate(recipe, depth);
        SpellArrangement arrangement = recipe.Arrangement;
        int count = arrangement?.GroundPattern == SpellGroundPattern.HitSites ? 1 : recipe.Count;
        if (nextIndex + count > MaxParts) return false;
        var scheduled = new CastStep[count];
        var cadence = new SpellReleaseCadence(current + recipe.Preparation);
        float ringRadius = 0f;
        if (recipe.FormsRing)
        {
            var sample = new SpellFrame(aim.Source, aim.Forward, recipe.Size, 0f, 0f, nextIndex);
            SpellVolume volume = recipe.Shape.Measure(sample);
            float radius = SpellScale.Horizontal(volume.Half);
            ringRadius = SpellRingFormation.Radius(count, arrangement.RingRadius, Mathf.Max(.70f, radius * 2f + .22f));
        }
        var targets = recipe.Swarm is { Distribute: true } swarm && World is ISpellGroupTargets query
            ? query.CollectGroup(aim, recipe) : null;
        for (int index = 0; index < count; index++)
        {
            SpellSlot part = arrangement?.Slots[index] ?? default;
            var member = recipe.MemberAt(index);
            CastAim target = member.Swarm?.Distribute == true && targets is { Count: > 0 } ? targets[index % targets.Count] : aim;
            CastAim lane = ResolveLane(member, target, index, out Vector3 slot);
            // 地面偏移、原术散角和纵深均生效之后，再约束本成员的最远落点。
            if (member.MemberRange > 0f)
            {
                Vector2 delta = slot - lane.Source;
                if (delta.sqrMagnitude > member.MemberRange * member.MemberRange)
                {
                    Vector2 limit = (Vector2)lane.Source + delta.normalized * (member.MemberRange - .001f);
                    slot = new Vector3(limit.x, limit.y, slot.z);
                    lane = new CastAim(lane.Source, slot, delta.normalized, 0);
                }
            }
            if (member.GroundAim) slot.z = 0f;
            Vector3 origin = member.Origin(lane.InWorld(World), slot);
            float delay = arrangement == null ? index * member.Interval : part.Delay * .001f;
            bool leadsWave = index == 0 || arrangement != null && arrangement.Slots[index - 1].Delay != part.Delay;
            float share = arrangement == null ? 1f : arrangement.EvenShares ? 1f / member.Count : part.Power * .01f;
            var step = new CastStep(origin, slot, lane.Forward, cadence.At(delay),
                nextIndex + index, lane.TargetId, member.Shape, depth != 0, index, leadsWave, aim.Forward,
                share, member.FollowPermission, World, member.Arrangement?.Member(index) ?? index);
            Vector3 size = SpellScale.Sample(member, 0f, member.Duration, 1f);
            var frame = new SpellFrame(origin, lane.Forward, size, 0f, 0f, step.Index, aim: slot);
            if (!World.CanPlace(step, member.Shape.Measure(frame))) return false;
            scheduled[index] = step;
        }

        // 先锁定可用施法源，再占额度。没有真实宿主或材料时，接续可以退回预付。
        if (recipe.Source != null && World is ISpellWorldOpening opening &&
            !opening.PlanOpening(recipe, scheduled, aim, trigger)) return false;
        FormationGround formation = parentFormation;
        if (formation != null) formation.Remaining += count;
        else if (count > 1 && (UsesFormationGround(recipe.Effects) || recipe.Companions != null && Array.Exists(recipe.Companions, m => UsesFormationGround(m.Effects))))
        {
            formation = new FormationGround { Remaining = count };
            (formations ??= new()).Add(formation);
        }
        // 同一个后招的所有阵位共用一次实际离手通知，跳过被取消的阵位。
        Action<SpellEvent> notify = onReleased == null ? null : result =>
        {
            var release = onReleased;
            onReleased = null;
            release?.Invoke(result);
        };
        bool link = recipe.Swarm is { Bond: SwarmBond.Enclose } && count > 2;
        SpellInstance first = null, previousGuard = null;
        SpellInstance previous = null;
        foreach (CastStep step in scheduled)
        {
            var member = recipe.MemberAt(step.FormationIndex);
            var part = new SpellInstance(member, step, depth, member.PreparedTraits) { Formation = formation, NotifyRelease = notify };
            if (arrangement?.Mode == SpellArrangementMode.Route) part.PreviousRoute = previous;
            if (member.FormsRing)
            {
                part.PreparationAt = current;
                part.RingRadius = ringRadius;
            }
            if (link && member.GuardsOpening && member.FormsRing)
            {
                first ??= part;
                if (previousGuard != null) previousGuard.Neighbour = part;
                previousGuard = part;
            }
            parts.Add(part);
            previous = part;
        }
        if (previousGuard != null && previousGuard != first && first.Neighbour != previousGuard) previousGuard.Neighbour = first;
        nextIndex += scheduled.Length;
        return true;
    }

    private static bool UsesFormationGround(IReadOnlyList<EffectRule> rules)
    {
        foreach (var rule in rules)
            if (rule.UsesFormationGround) return true;
        return false;
    }

    internal void Delay(SpellEffectContext context, float seconds, Action<SpellEffectContext> apply) =>
        delayed.Add((current + seconds, context, apply));

    /// <summary>演示、长按瞄准和正式发射共用同一个阵位与方向。</summary>
    internal static CastAim ResolveLane(SpellRecipe recipe, in CastAim aim, int index, out Vector3 slot)
    {
        var arrangement = recipe.Arrangement;
        var lane = arrangement != null ? arrangement.Aim(aim, arrangement.Slots[index]) : aim;
        int count = arrangement?.VolleySize ?? recipe.Count;
        int member = arrangement?.Member(index) ?? index;
        if (count > 1 && recipe.Layout == SpellLayout.Fan) lane = FanAim(recipe, lane, member, count);
        slot = lane.Target + (Vector3)Offset(recipe, lane, member, count);
        if (recipe.Swarm is { Distribute: false } swarm && !recipe.FormsRing)
            slot += swarm.Offset(index, .15f + swarm.Shift * .001f, aim.Forward, ground: true);
        return lane;
    }

    private static CastAim FanAim(SpellRecipe recipe, in CastAim aim, int index, int count)
    {
        float angle = (index - (count - 1) * .5f) * recipe.Spacing;
        Quaternion turn = Quaternion.AngleAxis(angle, Vector3.forward);
        return new CastAim(aim.Source, aim.Source + turn * (aim.Target - aim.Source), turn * (Vector3)aim.Forward, aim.TargetId);
    }

    private static Vector2 Offset(SpellRecipe recipe, in CastAim aim, int index, int count)
    {
        if (count == 1 || recipe.Layout == SpellLayout.Fan) return Vector2.zero;
        float spread = (index - (count - 1) * .5f) * recipe.Spacing;
        if (recipe.Layout == SpellLayout.Column) return aim.Forward * spread;
        if (recipe.Layout == SpellLayout.Line) return aim.Side * spread;
        float angle = index * (2f * Mathf.PI / count);
        return (aim.Side * Mathf.Cos(angle) + aim.Forward * Mathf.Sin(angle)) * recipe.Spacing;
    }

    /// <summary>推进指定时间。效果新建的实例从下一步起运行。</summary>
    public void Tick(float elapsed)
    {
        var frame = new ContactTimeline();
        Predict(elapsed, frame, elapsed, 0);
        frame.ResolveThrough(elapsed);
        Settle();
    }

    /// <summary>施放内的时刻以秒计，相邻不同长度的运动段要先换算到同一场地时刻。</summary>
    private ContactTimeline timeline;
    private double tickEnd;
    private long action;

    /// <summary>与同场其他施放共用提交顺序，单独试算时也走此入口。</summary>
    internal void Predict(float elapsed, ContactTimeline contactsAt, double now, long id)
    {
        timeline = contactsAt;
        tickEnd = now;
        action = id;
        if (cancelled) return;
        float previous = current;
        current = Mathf.Max(current, elapsed);
        for (int index = 0; index < delayed.Count;)
        {
            var item = delayed[index];
            if (item.At > current)
            {
                index++;
                continue;
            }
            delayed.RemoveAt(index);
            item.Apply(item.Context);
        }
        int settled = pending.Count;
        for (int index = 0; index < settled; index++)
        {
            var item = pending.Dequeue();
            if (item.Event.Kind != SpellEventKind.Actor && item.Event.Ground is { } area &&
                groundSettlements.TryGetValue(item.Part, out var groups) && groups.Exists(group => group.Area.SameArea(area)))
                pending.Enqueue(item);
            else
            {
                if (item.Part.Formation is { } formation) formation.Queued--;
                Dispatch(item.Part, item.Event);
            }
        }

        int count = parts.Count;
        var time = World as ISpellWorldTime;
        for (int index = 0; index < count; index++)
        {
            SpellInstance part = parts[index];
            if (part.Ended) continue;
            if (part.PreviousRoute is { } route)
            {
                if (!route.Settled)
                {
                    if (current - part.PausedSeconds >= part.PreparationAt)
                        part.PausedSeconds += current - previous;
                    continue;
                }
                if (!route.Arrived)
                {
                    Interrupt(part);
                    continue;
                }
                part.PreviousRoute = null;
            }
            if (time?.HoldBody(part) == true)
            {
                part.PausedSeconds += current - previous;
                continue;
            }
            float local = current - part.PausedSeconds;
            bool wait = false;
            if (!part.Released && part.Recipe.Source != null && World is ISpellWorldOpening gate)
            {
                if (!gate.ContinueOpening(part, local, out wait))
                {
                    Interrupt(part);
                    continue;
                }
                // 等状态回执时保持蓄势，仍需跟随宿主和更新实际预警。
                if (wait)
                {
                    part.PausedSeconds += current - previous;
                    local = current - part.PausedSeconds;
                }
            }
            if (local < part.PreparationAt) continue;
            if (!part.Started)
            {
                part.Started = true;
                if (WorldParts?.BeginPart(part) == false)
                {
                    Interrupt(part);
                    continue;
                }
            }
            if (!part.Released)
            {
                WorldParts?.UpdatePreparation(part);
                if (part.Recipe.FormsRing)
                {
                    Vector3 anchor = (World as ISpellWorldOpening)?.OpeningAnchor(part) ?? part.NominalOrigin;
                    part.PrepareRing(local - part.PreparationAt, anchor);
                }
                else if (part.Recipe.Opening.Seconds > 0f)
                {
                    var opening = World as ISpellWorldOpening;
                    part.PrepareOpening(part.Step.Start - local, opening?.OpeningAnchor(part) ?? part.NominalOrigin,
                        opening?.OpeningSide ?? 1f);
                }
                (World as ISpellWorldOpening)?.PrepareBody(part);
            }
            if (!wait && local >= part.Step.Start) Advance(part, local - part.Step.Start, time);
        }
    }

    /// <summary>本场到期的接触都已确认，才归还动作并检查整阵是否结束。</summary>
    internal void Settle()
    {
        timeline = null;
        if (cancelled) return;
        foreach (SpellInstance part in parts)
        {
            if (!part.Ended) continue;
            WorldParts?.EndPart(part);
            part.Settled = true;
            if (part.Formation is { } formation) formation.Remaining--;
        }
        parts.RemoveAll(part => part.Ended);
        if (formations != null)
            for (int index = formations.Count - 1; index >= 0; index--)
            {
                var formation = formations[index];
                if (formation.Remaining != 0 || formation.Waiting != 0 || formation.Queued != 0) continue;
                formations.RemoveAt(index);
                formation.Finish(this);
            }
    }

    private void Interrupt(SpellInstance part)
    {
        part.Ended = true;
        Dispatch(part, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position));
    }

    private void Advance(SpellInstance part, float requestedAge, ISpellWorldTime time)
    {
        SpellRecipe recipe = part.Recipe;
        if (part.AwaitingPenetration)
        {
            part.PausedSeconds += Mathf.Max(0f, requestedAge - part.Frame.Age);
            return;
        }
        if (part.PenetrationResumeAt > 0f)
        {
            float wait = Mathf.Min(requestedAge - part.Frame.Age, part.PenetrationResumeAt);
            if (wait > 0f)
            {
                part.PausedSeconds += wait;
                requestedAge -= wait;
                part.PenetrationResumeAt -= wait;
            }
        }
        if (part.Released && requestedAge <= part.Frame.Age) return;
        if (!part.Released)
        {
            if (!(WorldParts?.CanRelease(part) ?? World.CanPlace(part.Step, part.Volume)))
            {
                Interrupt(part);
                return;
            }
            if (recipe.DurationByStep is { } durationByStep)
            {
                float measured = durationByStep(part.Step);
                if (measured > 0f && measured < float.PositiveInfinity) part.Duration = measured;
            }
            part.ConfirmOpening();
            if (!recipe.NativeMotion && recipe.Swarm is { Guided: true } && World is ISpellFormationWorld formationWorld)
                part.Sortie = new SpellSortie(part, formationWorld);
            part.Released = true;
            if (part.InTransit)
                World.Report(part, new SpellEvent(SpellEventKind.Released, part.SourceOutlet,
                    direction: part.Frame.Forward));
            else Dispatch(part, new SpellEvent(SpellEventKind.Released, part.Frame.Position, direction: part.Frame.Forward));
        }
        if (part.InTransit) Deliver(part, requestedAge, time);
        else AdvanceReleased(part, requestedAge, time);
    }

    private void AdvanceReleased(SpellInstance part, float requestedAge, ISpellWorldTime time)
    {
        var recipe = part.Recipe;
        float total = part.Duration + recipe.AfterTravel;
        float age = Mathf.Min(requestedAge, total);
        if (recipe.Swarm is { Path.Length: > 0 } || recipe.FlightRoute != SpellFlightRoute.Native ||
            recipe.FormsRing || recipe.Opening.Seconds > 0f)
        {
            while (age - part.Frame.Age > SpellFlight.SweepStep)
            {
                if (!AdvanceSegment(part, part.Frame.Age + SpellFlight.SweepStep, requestedAge, total, time)) return;
            }
        }
        AdvanceSegment(part, age, requestedAge, total, time);
    }

    /// <summary>投送到达前只结算真实阻挡。到达后在原阵位启动同一份作用，保留其计费与接续额度。</summary>
    private void Deliver(SpellInstance part, float requestedAge, ISpellWorldTime time)
    {
        SpellSource source = part.Recipe.Source;
        float until = Mathf.Min(requestedAge, source.Transit);
        Vector3 from = source.Position(part, part.TransitAge);
        Vector3 to = source.Position(part, until);
        float fraction = time?.TravelFraction(part, from, to) ?? 1f;
        if (fraction < 1f)
        {
            until = Mathf.Lerp(part.TransitAge, until, fraction);
            part.PausedSeconds += requestedAge - until;
            to = Vector3.Lerp(from, to, fraction);
        }
        if (until <= part.TransitAge) return;
        float duration = until - part.TransitAge;
        double end = tickEnd - Math.Max(0f, requestedAge - until);
        if (World is ISpellWorldOpening opening && opening.TraceDelivery(part, from, to) is { } candidate)
            QueueContact(candidate, part, end, duration, ContactTimeline.Order.Surface, Stop);
        // 未到达且没有阻挡时只更改投送进度。到达和激活必须晚于前方所有拦截。
        else if (until < source.Transit)
        {
            part.TransitAge = until;
            return;
        }
        timeline.Schedule(end, ContactTimeline.Order.Finish, action, part.Step.Index, Arrive);

        void Stop(SpellContact stop)
        {
            if (!part.InTransit) return;
            stop.Confirm();
            Dispatch(part, stop.Result);
            part.Ended = true;
        }

        void Arrive()
        {
            if (cancelled || part.Ended) return;
            part.TransitAge = until;
            if (part.InTransit) return;
            part.PausedSeconds += source.Transit;
            if (!World.CanPlace(part.Step, part.Volume))
            {
                Interrupt(part);
                return;
            }
            ApplyPayload(part, new SpellEvent(SpellEventKind.Released, part.Frame.Position, direction: part.Frame.Forward));
            if (!cancelled && !part.Ended) AdvanceReleased(part, requestedAge - source.Transit, time);
        }
    }

    /// <summary>投送和激活后的飞行共用防面复核，失效的近面让出时间，重新排队等待远面。</summary>
    private void QueueContact(SpellContact candidate, SpellInstance part, double end, float duration,
        ContactTimeline.Order priority, Action<SpellContact> accept)
    {
        double at = end - duration * (1.0 - Mathf.Clamp01(candidate.Fraction));
        timeline.Schedule(at, priority, action, part.Step.Index, () =>
        {
            if (cancelled || part.Ended || part.AwaitingPenetration || part.PenetrationResumeAt > 0f) return;
            if (candidate.Refresh is not { } probe)
            {
                accept(candidate);
                return;
            }
            if (probe() is not { } updated) return;
            if (updated.Fraction > candidate.Fraction) QueueContact(updated, part, end, duration, priority, accept);
            else accept(updated);
        });
    }

    private bool AdvanceSegment(SpellInstance part, float age, float requestedAge, float total, ISpellWorldTime time)
    {
        SpellRecipe recipe = part.Recipe;
        if (part.Sortie != null && !part.Sortie.Advance(part, age))
        {
            Interrupt(part);
            return false;
        }
        Vector3 destination = PositionAt(part, age);
        Vector3 previous = part.Frame.Position;
        var segment = new SpellFlightSegment(previous, destination);
        float fraction = time?.TravelFraction(part, previous, destination) ?? 1f;
        if (fraction < 1f)
        {
            // 先前进到边界，再扣掉这一步在边界等待的时间。接触检测只看真正经过的一段。
            age = Mathf.Lerp(part.Frame.Age, age, fraction);
            part.PausedSeconds += requestedAge - age;
            if (fraction <= 0f) return false;
            destination = segment.At(fraction);
        }
        SpellFrame next = part.FrameAt(destination, age);
        contacts.Clear();
        if (recipe.Contact.Query != SpellEventKind.None || recipe.Source?.DeliversProjectile == true)
        {
            World.CollectContacts(part, next, contacts);
            contacts.Sort(CompareContacts);
        }
        if (contacts.Count == 0 && next.Age < total && (recipe.PulseInterval <= 0f || next.Age < part.NextPulse))
            return FinishSegment(part, next, total, fraction >= 1f);
        ScheduleSegment(part, next, requestedAge, total, fraction >= 1f, time);
        return false;
    }

    /// <summary>候选仅持有该段两端的姿态。前方挡面失效时重新排入更晚的触点，保留其后的受击候选。</summary>
    private void ScheduleSegment(SpellInstance part, SpellFrame next, float requestedAge, float total,
        bool complete, ISpellWorldTime time)
    {
        var previous = part.Frame.Position;
        var flight = new SpellFlightSegment(previous, next.Position);
        float duration = next.Age - part.Frame.Age;
        double end = tickEnd - Math.Max(0f, requestedAge - next.Age);
        bool closed = false;
        foreach (var candidate in contacts)
        {
            var priority = ContactPriority(candidate.Result.Kind) == 0
                ? ContactTimeline.Order.Surface : ContactTimeline.Order.Contact;
            QueueContact(candidate, part, end, duration, priority, Confirm);
        }
        timeline.Schedule(end, ContactTimeline.Order.Finish, action, part.Step.Index, Finish);

        void Confirm(SpellContact contact)
        {
            if (closed) return;
            var recipe = part.Recipe;
            if (!part.AcceptContact(contact.Result)) return;
            contact.Confirm();
            if (contact.Result.Kind == SpellEventKind.Actor && part.PenetrationsLeft > 0)
            {
                part.Frame = part.FrameAt(flight.At(contact.Fraction), Mathf.Lerp(part.Frame.Age, next.Age, contact.Fraction));
                part.PausedSeconds += Mathf.Max(0f, requestedAge - part.Frame.Age);
                // 同步收到实伤回执也要废弃旧段的剩余预测，穿行恢复后从新姿态再求交。
                closed = true;
                part.PenetrationTarget = contact.Result.Target;
                part.PenetrationReceiptQueued = false;
                ReportTravel(part, previous);
                Dispatch(part, contact.Result);
                if (part.AwaitingPenetration && !part.PenetrationReceiptQueued) SettlePenetration(part, default);
                return;
            }
            if ((contact.Result.Kind & recipe.Contact.Stop) != 0)
            {
                part.Frame = part.FrameAt(flight.At(contact.Fraction),
                    Mathf.Lerp(part.Frame.Age, next.Age, contact.Fraction));
                ReportTravel(part, previous);
                Dispatch(part, contact.Result);
                part.Ended = true;
                return;
            }
            Dispatch(part, contact.Result);
        }

        void Finish()
        {
            if (closed || cancelled || part.Ended || part.AwaitingPenetration || part.PenetrationResumeAt > 0f) return;
            if (!FinishSegment(part, next, total, complete)) return;
            if (next.Age < Mathf.Min(requestedAge, total)) Advance(part, requestedAge, time);
        }
    }

    /// <summary>到达运动段末端后才记尾迹、发出脉冲及结束回执。</summary>
    private bool FinishSegment(SpellInstance part, SpellFrame next, float total, bool complete)
    {
        var recipe = part.Recipe;
        float age = next.Age;
        var previous = part.Frame.Position;
        if ((recipe.Changes & ScaleChange.Divide) != 0 && part.Frame.Progress < .4f && next.Progress >= .4f &&
            next.Progress < 1f && Divide(part, next)) return false;
        part.Sortie?.Record(next.Position);
        part.Frame = next;
        ReportTravel(part, previous);

        while (recipe.PulseInterval > 0f && age >= part.NextPulse)
        {
            Vector3 point = PositionAt(part, part.NextPulse);
            Dispatch(part, new SpellEvent(SpellEventKind.Pulse, point));
            part.NextPulse += recipe.PulseInterval;
        }
        if (age >= total)
        {
            Dispatch(part, new SpellEvent(SpellEventKind.Expired, next.Position));
            part.Ended = true;
        }
        return complete && !part.Ended;
    }

    /// <summary>越过分化时点且前段未被挡住，才用剩余行程和力量排出扇形子阵。</summary>
    private bool Divide(SpellInstance part, in SpellFrame next)
    {
        Vector3 rest = part.Step.Aim - next.Position;
        if (rest.sqrMagnitude < .25f) return false;
        var child = part.Recipe.Copy();
        // 两翼成对分开，中央一份沿原来的瞄点继续飞行。
        int pairs = Mathf.Clamp(Mathf.CeilToInt(SpellScale.Horizontal(next.Size) * .5f), 1, 3);
        child.Count = 1 + 2 * pairs;
        child.Layout = SpellLayout.Fan;
        child.Spacing = 32f / (child.Count - 1);
        child.Size = next.Size / Mathf.Sqrt(child.Count);
        child.Potency *= part.RemainingForce * part.Step.EffectShare / child.Count;
        child.Changes = ScaleChange.None;
        child.Growth = Vector3.one;
        child.GrowthSeconds = child.Windup = child.Interval = 0f;
        child.Origin = SpellOrigins.AtSource;
        child.Duration = Mathf.Max(.05f, part.Duration - next.Age);
        child.Trajectory = SpellTrajectories.ToAim(child.Duration);
        child.Arrangement = null;
        child.Swarm = null;
        child.Companions = null;
        child.CastOrder = null;
        child.Source = null;
        child.Opening = default;
        child.FlightRoute = SpellFlightRoute.Native;
        child.GuardsOpening = false;
        child.Penetrations = part.PenetrationsLeft;
        child.KeepsCastDamageOrigin = !part.IsFollowUp || child.KeepsCastDamageOrigin;
        var aim = new CastAim(next.Position, part.Step.Aim, ((Vector2)rest).normalized);
        if (!Schedule(child, aim, part.Depth + 1, parentFormation: part.Formation)) return false;
        part.Frame = next;
        part.Ended = true;
        Dispatch(part, new SpellEvent(SpellEventKind.Split, next.Position, amount: child.Count, direction: next.Forward));
        return true;
    }

    private void ReportTravel(SpellInstance part, Vector3 previous)
    {
        if (!part.TracksTravel) return;
        Vector3 point = part.Frame.Position;
        Vector2 direction = point - previous;
        if (direction.sqrMagnitude <= 1e-6f) return;
        Dispatch(part, new SpellEvent(SpellEventKind.Travelled, point, direction: direction.normalized, from: previous));
    }

    private Vector3 PositionAt(SpellInstance part, float age)
    {
        Vector3 planned = part.PlannedAt(age);
        return World is ISpellWorldMotion motion ? motion.PositionAt(part, age, planned) : planned;
    }

    private static int CompareContacts(SpellContact left, SpellContact right)
    {
        int order = left.Fraction.CompareTo(right.Fraction);
        if (order != 0) return order;
        int leftPriority = ContactPriority(left.Result.Kind), rightPriority = ContactPriority(right.Result.Kind);
        if (leftPriority != rightPriority) return leftPriority.CompareTo(rightPriority);
        order = left.Result.Kind.CompareTo(right.Result.Kind);
        return order != 0 ? order : left.Result.Target.CompareTo(right.Result.Target);
    }

    private static int ContactPriority(SpellEventKind kind) =>
        kind is SpellEventKind.Obstacle or SpellEventKind.Blocked ? 0 : 1;

    private void Dispatch(SpellInstance part, in SpellEvent contact)
    {
        if (contact.Kind == SpellEventKind.None) return;
        var result = contact;
        if (contact.Kind is SpellEventKind.Ground or SpellEventKind.Actor or SpellEventKind.Expired &&
            part.Recipe.ResolveGround?.Invoke(part, contact) is { } area)
            result = contact.OnGround(area);
        if (result.Kind == SpellEventKind.Arrived) part.Arrived = true;
        part.Formation?.Observe(part, result);
        World.Report(part, result);
        ApplyPayload(part, result);
    }

    private void ApplyPayload(SpellInstance part, in SpellEvent result)
    {
        ApplyRules(part, result, part.Recipe.ContactEvents, 0);
        ApplyRules(part, result, part.Recipe.Effects, part.Recipe.ContactEvents.Count);
    }

    private void ApplyRules(SpellInstance part, in SpellEvent result, IReadOnlyList<EffectRule> rules, int offset)
    {
        for (int index = 0; index < rules.Count; index++)
        {
            EffectRule rule = rules[index];
            if ((rule.Events & result.Kind) == 0 || rule.Matches?.Invoke(result) == false ||
                rule.AtStep != null && !rule.AtStep(new SpellEffectContext(this, part, result))) continue;
            int key = offset + index;
            float local = current - part.PausedSeconds;
            if (rule.Cooldown > 0f && part.IsCoolingDown(key, local)) continue;
            bool graded = rule.DamageFrequency != SpellDamageFrequency.Legacy;
            int formation = part.Step.Index - part.Step.FormationIndex;
            bool transferGround = rule.UsesFormationGround && result.Ground.HasValue;
            var group = (formation, rule);
            if (rule.StageLimit > 0)
            {
                stageCounts ??= new();
                stageCounts.TryGetValue(group, out int used);
                if (used >= rule.StageLimit) continue;
                stageCounts[group] = used + 1;
            }
            bool damageAccepted = !graded || AcceptDamage(group, result);
            if (rule.UsesFormationGround && (!graded || transferGround) && part.Formation is { } ground)
            {
                ground.Capture(rule, part, result, damageAccepted);
                continue;
            }
            if (graded)
            {
                if (!damageAccepted) continue;
                if (transferGround)
                {
                    var area = result.Ground.Value;
                    transferredGround ??= new();
                    if (!transferredGround.TryGetValue(group, out var areas)) transferredGround.Add(group, areas = new());
                    if (!areas.Exists(previous => previous.SameArea(area)))
                    {
                        areas.Add(area);
                        rule.TryApplyOnce(new SpellEffectContext(this, part, result));
                    }
                }
                else rule.Apply(new SpellEffectContext(this, part, result));
                continue;
            }
            if (rule.TryApplyOnce is { } attempt)
            {
                castEffects ??= new();
                if (!castEffects.Contains(rule) && attempt(new SpellEffectContext(this, part, result)))
                {
                    castEffects.Add(rule);
                    if (rule.Cooldown > 0f) part.SetCooldown(key, local + rule.Cooldown);
                }
                continue;
            }
            bool accepted = rule.Repeat switch
            {
                SpellRepeat.OncePerFormationTarget => (formationEffects ??= new()).Add((formation, rule, result.Target)),
                SpellRepeat.OncePerTarget when part.Recipe.SharesGroundBurst =>
                    (formationEffects ??= new()).Add((formation, rule, result.Target)),
                SpellRepeat.OncePerCast => (castEffects ??= new()).Add(rule),
                _ => part.AcceptEffect(key, rule.Repeat, result.Target),
            };
            if (!accepted) continue;
            if (rule.Cooldown > 0f) part.SetCooldown(key, local + rule.Cooldown);
            rule.Apply(new SpellEffectContext(this, part, result));
        }
    }

    private bool AcceptDamage((int Group, EffectRule Rule) group, in SpellEvent result)
    {
        damageGates ??= new();
        if (!damageGates.TryGetValue(group, out var gate))
            damageGates.Add(group, gate = new SpellDamageGate(group.Rule.DamageFrequency));
        return gate.Accept(result);
    }

    /// <summary>只收同一执行部件与作用区里、本次确认的受术者。</summary>
    internal IReadOnlyList<Vector2> GroundHits(SpellInstance part, in SpellEvent first)
    {
        if (first.Ground is not { } footprint) return [];
        SpellEventKind kind = first.Kind;
        var positions = new List<Vector2>();
        var targets = new HashSet<long>();
        Add(first);
        foreach (var item in pending)
            if (item.Part == part) Add(item.Event);
        return positions;

        void Add(in SpellEvent result)
        {
            if (result.Kind == kind && result.Amount > 0f && result.Target != 0 &&
                result.Subject == SpellSubject.Actor && result.Ground is { } ground &&
                footprint.SameArea(ground) && targets.Add(result.Target))
                positions.Add(result.RecipientFoot ?? (Vector2)result.Point);
        }
    }

    /// <summary>即时接触沿用正常分派与词条次数。在支付结束前处理本触点产生的回执，不推进时间或待发法体。</summary>
    /// <param name="part">本次外部出手的共同来源。</param>
    /// <param name="contact">当前已经确认的接触。</param>
    internal void ResolveContact(SpellInstance part, in SpellEvent contact)
    {
        if (cancelled) return;
        Dispatch(part, contact);
        for (int count = 0; pending.Count != 0 && pending.Peek().Part == part; count++)
        {
            if (count >= 128) throw new InvalidOperationException("单次接触的词条形成循环");
            var item = pending.Dequeue();
            Dispatch(part, item.Event);
        }
    }

    internal void Emit(SpellInstance part, in SpellEvent result)
    {
        if (cancelled || result.Kind == SpellEventKind.None) return;
        if (part.Formation is { } formation) formation.Queued++;
        pending.Enqueue((part, result));
    }

    private void SettlePenetration(SpellInstance part, in SpellEvent outcome)
    {
        long target = part.PenetrationTarget;
        part.PenetrationTarget = 0;
        if (outcome.Kind != SpellEventKind.Damage || outcome.Target != target || outcome.Amount <= 0f)
        {
            part.Ended = true;
            if (outcome.Kind == SpellEventKind.None)
                Emit(part, new SpellEvent(SpellEventKind.Obstacle, part.Frame.Position, direction: part.Frame.Forward));
            return;
        }
        part.PenetrationsLeft--;
        part.RemainingForce *= .67f;
        part.RemainingSize *= .82f;
        part.Frame = part.FrameAt(part.Frame.Position, part.Frame.Age);
        part.PenetrationResumeAt = .035f;
    }

    internal void Await(SpellInstance part, SpellGroundFootprint? area, Func<Action<SpellEvent>, bool> enqueue,
        bool penetration = false)
    {
        if (penetration) part.PenetrationReceiptQueued = true;
        GroundSettlement batch = null;
        if (area is { } footprint)
        {
            if (!groundSettlements.TryGetValue(part, out var groups)) groundSettlements.Add(part, groups = new());
            batch = groups.Find(group => group.Area.SameArea(footprint));
            if (batch == null) groups.Add(batch = new GroundSettlement(footprint));
            batch.Waiting++;
        }
        waiting++;
        if (part.Formation is { } formation) formation.Waiting++;
        if (!enqueue(result =>
            {
                if (cancelled) return;
                Settled();
                if (penetration) SettlePenetration(part, result);
                Emit(part, result);
            }))
        {
            Settled();
            if (penetration) SettlePenetration(part, default);
        }

        void Settled()
        {
            waiting--;
            if (part.Formation is { } formation) formation.Waiting--;
            if (batch == null || --batch.Waiting != 0) return;
            var groups = groundSettlements[part];
            groups.Remove(batch);
            if (groups.Count == 0) groundSettlements.Remove(part);
        }
    }

    /// <summary>获取最近的有效挡面。调用方确认没有更近的障碍后才提交拦截。</summary>
    internal delegate bool BarrierSweep(SpellInstance part, Vector3 from, Vector3 to, float radius, out float fraction);

    public bool FindBarrier(Vector3 from, Vector3 to, float radius, out SpellInstance nearest, out float fraction) =>
        FindBarrier(from, to, radius, out nearest, out fraction,
            static (SpellInstance part, Vector3 start, Vector3 end, float size, out float at) =>
                part.Volume.SweepPoint(start, end, size, out at));

    internal bool FindBarrier(Vector3 from, Vector3 to, float radius, out SpellInstance nearest, out float fraction,
        BarrierSweep sweep)
    {
        nearest = null;
        fraction = 1f;
        foreach (SpellInstance part in parts)
        {
            if (!part.Released || part.Ended || part.Barrier <= 0f ||
                !sweep(part, from, to, radius, out float at) || at > fraction) continue;
            nearest = part;
            fraction = at;
        }
        return nearest != null;
    }

    /// <summary>普通法体和多段护面的同一承力上限。查询只读，胜出的接触才实际扣除。</summary>
    internal static float Absorbed(float available, float incoming) =>
        available > 0 && incoming > 0 ? Mathf.Min(available, incoming) : 0;

    /// <summary>只在正式挡弹时消耗容量并提交结果。</summary>
    public void Intercept(SpellInstance part, Vector3 point, float force, Vector2 direction = default)
    {
        float absorbed = Absorbed(part.Barrier, force);
        if (!(absorbed > 0f) || part.Ended || cancelled) return;
        part.Barrier -= absorbed;
        if (part.Barrier <= 0f || (part.Recipe.Contact.Stop & SpellEventKind.Intercepted) != 0) part.Ended = true;
        Emit(part, new SpellEvent(SpellEventKind.Intercepted, point, amount: absorbed, direction: direction));
    }

    /// <summary>交给绘制服务的蓄势和活动画面。</summary>
    public void Draw(ISpellBrush brush, IReadOnlyDictionary<string, SpellDecoration> decorations)
    {
        if (formations != null && brush is ISpellGroupBrush painter)
            foreach (var batch in formations) batch.Draw(painter);
        foreach (SpellInstance part in parts)
        {
            if (part.Ended) continue;
            if (part.InTransit && World is ISpellWorldOpening source) source.DrawDelivery(part);
            else if (part.Released) part.Draw(brush, decorations);
            else part.DrawPreparation(current - part.PausedSeconds, brush);
        }
    }

    /// <summary>归还本次施放。迟到的战斗回报不再触发后招。</summary>
    public void Cancel()
    {
        cancelled = true;
        delayed.Clear();
        if (WorldParts is { } hosted)
            foreach (SpellInstance part in parts) hosted.EndPart(part);
        parts.Clear();
        pending.Clear();
        groundSettlements.Clear();
        formations?.Clear();
        waiting = 0;
    }
}
