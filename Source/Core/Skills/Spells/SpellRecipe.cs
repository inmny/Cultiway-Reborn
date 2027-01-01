using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>共用执行可以确认的时点和结果。</summary>
[Flags]
public enum SpellEventKind
{
    None = 0, Released = 1, Ground = 2, Actor = 4, Obstacle = 8, Intercepted = 16,
    Damage = 32, Pulse = 64, Expired = 128, Blocked = 256, Healed = 512, Arrived = 1024,
    WaterReached = 2048, Pulled = 4096, Interrupted = 8192, ObjectContact = 16384,
    TileContact = 32768, Extinguished = 65536, TileChanged = 131072, StatusApplied = 262144, Ignited = 524288,
    ResourceRestored = 1048576, Grown = 2097152, Repaired = 4194304, StatusCleared = 8388608,
    ResourceDrained = 16777216, Reflected = 33554432, Braked = 67108864, Split = 134217728,
    Travelled = 268435456, AreaEntered = 536870912, AreaExited = 1073741824, TileBatch = unchecked((int)0x80000000)
}

/// <summary>每条效果按自身规则限制触发次数。</summary>
public enum SpellRepeat { EveryEvent, OncePerPart, OncePerTarget, OncePerFormationTarget, OncePerCast }

public enum SpellSubject { Unspecified, Actor, Object, Tile, Projectile, Position }

public readonly struct SpellTileChange(long tileId, Vector3 point, string operation, string before, string after)
{
    public long TileId { get; } = tileId;
    public Vector3 Point { get; } = point;
    public string Operation { get; } = operation;
    public string Before { get; } = before;
    public string After { get; } = after;
}

/// <summary>一次真实接触或结算结果。</summary>
public readonly struct SpellEvent(SpellEventKind kind, Vector3 point, long target = 0, float amount = 0f,
    Vector2 direction = default, SpellSubject subject = SpellSubject.Unspecified, Vector3? from = null,
    IReadOnlyList<SpellTileChange> tiles = null, bool? guardHeld = null, SpellGroundFootprint? ground = null,
    Vector2? recipientFoot = null, Vector3 appliedVelocity = default)
{
    public SpellEventKind Kind { get; } = kind;
    /// <summary>受力判定后实际交给目标的速度变化，抵抗时为零。</summary>
    public Vector3 AppliedVelocity { get; } = appliedVelocity;
    /// <summary>已结算对象当时的脚点，可能和碰撞发生的位置不同。</summary>
    public Vector2? RecipientFoot { get; } = recipientFoot;
    public Vector3 Point { get; } = point;
    public long Target { get; } = target;
    public float Amount { get; } = amount;
    public Vector2 Direction { get; } = direction;
    public Vector3? From { get; } = from;
    public IReadOnlyList<SpellTileChange> Tiles { get; } = tiles;
    /// <summary>前招已经确认的地面作用区，和单次人物触点分别保留。</summary>
    public SpellGroundFootprint? Ground { get; } = ground;
    /// <summary>身体防御已确认是否完整接住且还站得住，其他拦截不提供此结果。</summary>
    internal bool? GuardHeld { get; } = guardHeld;
    public SpellSubject Subject => subject != SpellSubject.Unspecified ? subject : Kind switch
    {
        SpellEventKind.Actor or SpellEventKind.Damage or SpellEventKind.Healed or SpellEventKind.Arrived or
            SpellEventKind.Pulled or SpellEventKind.Braked or SpellEventKind.WaterReached or SpellEventKind.StatusApplied or
            SpellEventKind.StatusCleared or SpellEventKind.ResourceRestored or SpellEventKind.ResourceDrained or
            SpellEventKind.AreaEntered or SpellEventKind.AreaExited
            => SpellSubject.Actor,
        SpellEventKind.TileContact or SpellEventKind.TileChanged or SpellEventKind.Ignited => SpellSubject.Tile,
        SpellEventKind.ObjectContact or SpellEventKind.Repaired => SpellSubject.Object,
        SpellEventKind.Intercepted => SpellSubject.Projectile,
        _ => SpellSubject.Position,
    };

    /// <summary>状态结算的原始回执，其他事件为空。</summary>
    internal Combat.StatusReceipt Status { get; }

    /// <summary>补充落区或状态回执时，保留同一次结算的其余资料。</summary>
    private SpellEvent(in SpellEvent original, SpellGroundFootprint? ground, Combat.StatusReceipt status)
        : this(original.Kind, original.Point, original.Target, original.Amount, original.Direction, original.Subject,
            original.From, original.Tiles, original.GuardHeld, ground, original.RecipientFoot, original.AppliedVelocity) => Status = status;

    /// <summary>附上实际生效或解除的状态实例。</summary>
    internal SpellEvent WithStatus(Combat.StatusReceipt status) => new(this, Ground, status);

    internal SpellEvent OnGround(in SpellGroundFootprint ground) => new(this, ground, Status);

    public Vector2 DirectionOr(Vector2 fallback) =>
        Direction.sqrMagnitude > 1e-6f ? Direction.normalized : fallback;
}

/// <summary>效果所监听的事件、次数规则和可表现的属性。</summary>
public sealed class EffectRule(SpellEventKind events, Action<SpellEffectContext> apply,
    SpellRepeat repeat = SpellRepeat.EveryEvent, string trait = null, SpellEventKind emits = SpellEventKind.None,
    float cooldown = 0f, Predicate<SpellEvent> matches = null, IReadOnlyList<string> decorations = null)
{
    public SpellEventKind Events { get; } = events;
    public SpellRepeat Repeat { get; private set; } = repeat;

    /// <summary>重新编排同一效果的次数，不改动共享的原式和其余效果。</summary>
    internal EffectRule WithRepeat(SpellRepeat policy)
    {
        var copy=(EffectRule)MemberwiseClone();
        copy.Repeat=policy;
        return copy;
    }
    public string Trait { get; } = trait;
    public SpellEventKind Emits { get; } = emits;
    public float Cooldown { get; } = cooldown;
    internal Predicate<SpellEvent> Matches { get; } = matches;
    /// <summary>有些动作每拍分为多次接触取样。先认这一拍，再计入阶段次数。</summary>
    internal Predicate<SpellEffectContext> AtStep;
    /// <summary>已登记阶段在约定时刻执行的动作。只按规则序号恢复，不序列化委托。</summary>
    internal Action<SpellEffectContext> OnDue;
    /// <summary>读回后按剩余时间重建预警。不得重新施加触身效果。</summary>
    internal Action<SpellEffectContext, float> ResumeWarning;
    internal IReadOnlyList<string> Decorations { get; } = decorations ?? Array.Empty<string>();
    internal Action<SpellEffectContext> Apply { get; } = apply ?? throw new ArgumentNullException(nameof(apply));
    /// <summary>需要先试排程的效果只在实际受理后消耗整次施放的额度。</summary>
    internal Func<SpellEffectContext, bool> TryApplyOnce { get; set; }
    /// <summary>伤害操作登记的原始数值，缺失时不能按零解释。</summary>
    internal float? BaseDamage;
    /// <summary>无法单从事件位判断的作用与接续目标，供只读展示使用。</summary>
    internal EffectMeaning Meaning;
    internal bool AtGround;
    /// <summary>该数值是否还受形体大小影响。</summary>
    internal bool ScalesWithBody;
    /// <summary>连同当前命中目标一起送回直接伤害回执，可供飞行法体决定是否继续。</summary>
    internal bool ConfirmsDirectHit { get; set; }
    /// <summary>生成场景或核对联动条件时沿用正式编排保留的后招资料。</summary>
    internal SpellRecipe Continuation { get; set; }
    /// <summary>同一轮阵列最多接受几次此阶段，零沿用通常的重复规则。</summary>
    internal int StageLimit { get; set; }
    /// <summary>一次受理排入的后续批数，供编译期计算。</summary>
    internal int StageBatches { get; set; } = 1;
    /// <summary>汇合时至少需要的独立法体数。</summary>
    internal int GatherMinimum { get; set; }
    internal bool UsesFormationGround { get; set; }
    internal SpellDamageFrequency DamageFrequency { get; set; }
}

/// <summary>一次施放的归属位置、瞄点和朝向。</summary>
public readonly struct CastAim(Vector3 source, Vector3 target, Vector2 forward, long targetId = 0)
{
    internal ISpellWorld World { get; }
    private CastAim(in CastAim aim, ISpellWorld world) : this(aim.Source, aim.Target, aim.Forward, aim.TargetId) => World = world;
    internal CastAim InWorld(ISpellWorld world) => new(this, world);
    public Vector3 Source { get; } = source;
    public Vector3 Target { get; } = target;
    public Vector2 Forward { get; } = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector2.right;
    public Vector2 Side => new(-Forward.y, Forward.x);
    public long TargetId { get; } = targetId;
}

/// <summary>按真实阵位求出手位置。</summary>
public delegate Vector3 OriginRule(in CastAim aim, Vector3 slot);

/// <summary>按本份起点、瞄点和经过时间求运动位置。</summary>
public delegate Vector3 TrajectoryRule(in CastStep step, float age);

/// <summary>横列、纵列、围绕瞄点和按角度展开的排列可共用数量和时序设置。</summary>
public enum SpellLayout { Line, Column, Ring, Fan }

/// <summary>碰什么、什么接触会结束本份，以及可拦几份来袭作用。</summary>
public readonly struct ContactRule(SpellEventKind query, SpellEventKind stop, float barrier = 0f,
    bool repeatContacts = false, float force = 1f)
{
    public SpellEventKind Query { get; } = query;
    public SpellEventKind Stop { get; } = stop;
    public float Barrier { get; } = barrier;
    public bool RepeatContacts { get; } = repeatContacts;
    public float Force { get; } = force;
}

/// <summary>成品法术数据，可由代码直接定义或从词条装配。</summary>
public sealed class SpellRecipe(SpellShape shape)
{
    public SpellShape Shape { get; private set; } = shape ?? throw new ArgumentNullException(nameof(shape));
    /// <summary>领悟及离手依托的来源。复制、换形和接续均保留基础术编号，具体条件由施放场地解释。</summary>
    internal string Requirement;
    /// <summary>基础画法知道的动作语义，不干预执行。</summary>
    internal SpellGesture Gesture;
    /// <summary>按正式阶段、位置和大小绘制。返回真时接替原有主体，接触和反馈仍由法体处理。</summary>
    internal Func<SpellFrame, ISpellBrush, bool, bool> Illustration;
    /// <summary>已离手的形体退场前交出最后一拍。描画只读动作，不能再次触发接触和结算。</summary>
    internal Action<SpellFrame, ISpellBrush> Withdrawal;
    /// <summary>只读已确认的实效。成品与后招随配方继承，不影响判定和支付。</summary>
    internal Action<SpellFrame, SpellEvent, ISpellBrush> Reaction;
    /// <summary>起手的松紧，只控制姿态，不重复改变威力。</summary>
    internal int Tension;
    public OriginRule Origin = SpellOrigins.AtSlot;
    public TrajectoryRule Trajectory = SpellTrajectories.Still;
    /// <summary>高处离手时，允许法体提供自带下降和反弹的路线。</summary>
    internal TrajectoryRule ElevatedTrajectory;
    public SpellLayout Layout;
    /// <summary>可选的动态阵势，实际节拍仍归原阵列。</summary>
    internal SpellSwarm Swarm;
    /// <summary>这一轮被收束的真实触点，供预警与余迹使用。</summary>
    internal IReadOnlyList<Vector2> Gathering;
    public int Count = 1;
    public float Spacing;
    public float Interval;
    public float Windup;
    /// <summary>可选的离手前运动。准备和节拍共用一次计时。</summary>
    internal SpellOpening Opening;
    /// <summary>可选的离手后路线。基础术仍持有自己的形体与作用。</summary>
    internal SpellFlightRoute FlightRoute;
    /// <summary>实际扣血后还能继续飞过的人数。</summary>
    internal int Penetrations;
    /// <summary>待发法体可以花费自己的强度挡下投射物。</summary>
    internal bool GuardsOpening;
    /// <summary>本段原有法体之外的施法源，未指定时从原起点直接出手。</summary>
    internal SpellSource Source;
    /// <summary>本段自身的元素，与图标、后招装饰和出手点无关。</summary>
    internal string Material;
    /// <summary>实际作用要求的地面操作，由布景和接触共同读取。</summary>
    internal string TerrainOperation;
    /// <summary>需要沿地表运行的法体必须先送到地面。</summary>
    internal bool SurfaceBound;
    /// <summary>能波及地面的爆炸半径，沿用人物接触的实际尺度。</summary>
    internal Func<SpellFrame, float> BlastRadius;
    /// <summary>在分发触点之前一次性确认本拍作用面。派生和接续保留同一份求解规则。</summary>
    internal Func<SpellInstance, SpellEvent, SpellGroundFootprint?> ResolveGround;
    /// <summary>人物提供水平位置，实际术式以该位置的地面为终点。起点高度仍由施法源决定。</summary>
    internal bool GroundAim;
    /// <summary>交替使用的同阵配方。首位由主术自身承担，子体无需再持有整阵。</summary>
    internal SpellRecipe[] Companions;
    /// <summary>按真实出手时间排好序的成员索引，零为主术。</summary>
    internal byte[] CastOrder;
    /// <summary>成员本来的射程。整阵展示最远可达处，放行时各自检查。</summary>
    internal float MemberRange;
    /// <summary>保留原生运动的成员只接收目标，不覆盖自身位置计算。</summary>
    internal bool NativeMotion;

    /// <summary>按稳定阵位取本次使用的形体、接触和效果。</summary>
    internal SpellRecipe MemberAt(int index)
    {
        if (Companions == null) return this;
        int position = CastOrder[index];
        return position == 0 ? this : Companions[position - 1];
    }
    internal bool FormsRing => Arrangement?.Mode == SpellArrangementMode.Ring;
    internal float Preparation => Mathf.Max(Windup, FormsRing ? SpellRingFormation.FirstRelease : Opening.Seconds);
    public bool PoseOncePerFormation;
    /// <summary>创法确定的实际排程，原生阵列仍使用原来的内建设置。</summary>
    internal SpellArrangement Arrangement;
    /// <summary>这份效果拥有一次性的支付、世界操作或人物状态。</summary>
    internal bool SingleActivation;
    /// <summary>本段确实生效时才结算的费用；其余费用仍由各自的正式入口支付。</summary>
    internal float EffectCost;
    internal float UpfrontCost;
    internal float Range, Radius;
    internal float ConstructedBarrier;
    internal bool Reflects, NeedsWall;
    internal Usage.SkillUseTargetRelation? Relation;
    internal bool SelfTarget, WornProtection, NeedsMotion, NeedsHeight;
    internal bool HasEffectPayment;
    internal string PaymentResource;
    /// <summary>一次作用的数值可以按份额分配到多拍。</summary>
    internal bool SharesEffect;
    /// <summary>已装配成品的装饰，施放时直接复用。</summary>
    internal string[] PreparedTraits;
    /// <summary>正式施法提供的整身动作。词条复制时沿用。</summary>
    internal ActorActionId? ActorAction;
    /// <summary>从原式继承近身接触资格，改从远端投送或异地排阵后失效。</summary>
    internal bool DirectStrike;
    /// <summary>背身发力的近招以选点反向作为实际攻击方向。</summary>
    internal bool StrikesBehind;
    /// <summary>从人物起势朝向取得实际出刃方向。反推起势时也用这个对称变换。</summary>
    internal Vector2 StrikeDirection(Vector2 facing) => StrikesBehind ? -facing : facing;
    internal bool CloseStrike => DirectStrike && Source == null && Count == 1 && Arrangement == null &&
                                 FlightRoute == SpellFlightRoute.Native && Opening.Seconds <= 0f;
    internal bool KeepsCastDamageOrigin;
    public float Duration = 1f;
    public Func<CastStep, float> DurationByStep;
    /// <summary>按速度追向目标的法体在改变来源后仍需足够的飞行时间。</summary>
    internal float PursuitSpeed;
    public float AfterTravel;
    public float PulseInterval;
    public Vector3 Size = Vector3.one;
    public Vector3 Growth = Vector3.one;
    public float GrowthSeconds;
    /// <summary>实际能放大的部分。</summary>
    internal SpellExtent Extent;
    /// <summary>编排前一组的原生份数。</summary>
    internal int NativeCount = 1;
    /// <summary>本次选择的集中投入，组内分配发生在施放时。</summary>
    internal Vector3 Concentration = Vector3.one;
    /// <summary>额外的规模变化规则。</summary>
    internal ScaleChange Changes;
    /// <summary>演武台手动试验相对于自然尺寸的倍率。</summary>
    internal float TrialScale = 1f;
    /// <summary>已经按当前施术者和阵列分摊的配方副本。</summary>
    internal bool Allocated;
    /// <summary>单体作用强度和挡面耐力。</summary>
    internal float Potency = 1f, Stability = 1f;
    /// <summary>需要在起势时分配画稿的法体读取成熟尺度。</summary>
    internal float ArtScale => Mathf.Max(Size.x * Growth.x, Mathf.Max(Size.y * Growth.y, Size.z * Growth.z));
    public ContactRule Contact;
    /// <summary>特殊轮廓产生的真实触点。更换命中效果时仍保留这些触点。</summary>
    /// <summary>已明确指定同修的供力者，受理时不另抽一次同修加成。</summary>
    internal bool Joint;
    public IReadOnlyList<EffectRule> ContactEvents = Array.Empty<EffectRule>();
    public IReadOnlyList<EffectRule> Effects = Array.Empty<EffectRule>();
    public IReadOnlyList<string> Traits = Array.Empty<string>();
    public IReadOnlyList<string> PublicDecorations = Array.Empty<string>();
    /// <summary>由外部执行器确认并送入本配方的结果。</summary>
    internal SpellEventKind ExternalResults;
    /// <summary>后招落点同时遵守成品所用的地块许可。</summary>
    internal string FollowPermission;
    /// <summary>借用同一落区的阵位共享一次对目标的爆发。</summary>
    internal bool SharesGroundBurst;

    internal SpellRecipe Copy(SpellShape nextShape = null)
    {
        var copy = (SpellRecipe)MemberwiseClone();
        copy.Shape = nextShape ?? Shape;
        return copy;
    }
}

/// <summary>词条只声明自己的改动。效果及属性可以由多条词条共同提供。</summary>
public sealed class SpellAffix
{
    public OriginRule Origin;
    public TrajectoryRule Trajectory;
    public SpellLayout? Layout;
    public int? Count;
    public float? Spacing;
    public float? Interval;
    public ContactRule? Contact;
    public float? Duration;
    public float? Windup;
    internal SpellOpening? Opening;
    internal SpellFlightRoute? FlightRoute;
    internal int? Penetrations;
    internal bool? GuardsOpening;
    public float? PulseInterval;
    public Vector3? Growth;
    public float? GrowthSeconds;
    public Vector3 SizeMultiplier = Vector3.one;
    /// <summary>加入本次配方的成长方式。</summary>
    internal ScaleChange Changes;
    public IReadOnlyList<EffectRule> ReplaceEffects;
    public IReadOnlyList<EffectRule> AddEffects = Array.Empty<EffectRule>();
    public IReadOnlyList<string> Traits = Array.Empty<string>();
}

/// <summary>合成配方并从最终有效效果收集装饰属性。</summary>
public static class RecipeComposer
{
    public static SpellRecipe Compose(SpellRecipe basis, params SpellAffix[] affixes) =>
        ComposeGroup(basis, SpellEventKind.None, affixes);

    /// <summary>编排时允许其他成员提供触发事件。成品按成员分派规则，各自的可交付事件保持独立。</summary>
    internal static SpellRecipe ComposeGroup(SpellRecipe basis, SpellEventKind groupEvents, params SpellAffix[] affixes)
    {
        SpellRecipe result = basis.Copy();
        var replaced = new HashSet<string>();
        IReadOnlyList<EffectRule> effects = basis.Effects;
        var added = new List<EffectRule>();
        var traits = new List<string>(basis.Traits);
        foreach (SpellAffix affix in affixes)
        {
            Replace(ref result.Origin, affix.Origin, replaced, nameof(affix.Origin));
            Replace(ref result.Trajectory, affix.Trajectory, replaced, nameof(affix.Trajectory));
            ReplaceValue(ref result.Layout, affix.Layout, replaced, nameof(affix.Layout));
            ReplaceValue(ref result.Count, affix.Count, replaced, nameof(affix.Count));
            ReplaceValue(ref result.Spacing, affix.Spacing, replaced, nameof(affix.Spacing));
            ReplaceValue(ref result.Interval, affix.Interval, replaced, nameof(affix.Interval));
            ReplaceValue(ref result.Contact, affix.Contact, replaced, nameof(affix.Contact));
            ReplaceValue(ref result.Duration, affix.Duration, replaced, nameof(affix.Duration));
            if (affix.Duration.HasValue) result.DurationByStep = null;
            ReplaceValue(ref result.Opening, affix.Opening, replaced, nameof(affix.Opening));
            ReplaceValue(ref result.FlightRoute, affix.FlightRoute, replaced, nameof(affix.FlightRoute));
            ReplaceValue(ref result.Penetrations, affix.Penetrations, replaced, nameof(affix.Penetrations));
            ReplaceValue(ref result.GuardsOpening, affix.GuardsOpening, replaced, nameof(affix.GuardsOpening));
            ReplaceValue(ref result.Windup, affix.Windup, replaced, nameof(affix.Windup));
            ReplaceValue(ref result.PulseInterval, affix.PulseInterval, replaced, nameof(affix.PulseInterval));
            ReplaceValue(ref result.Growth, affix.Growth, replaced, nameof(affix.Growth));
            ReplaceValue(ref result.GrowthSeconds, affix.GrowthSeconds, replaced, nameof(affix.GrowthSeconds));
            Replace(ref effects, affix.ReplaceEffects, replaced, nameof(affix.ReplaceEffects));
            result.Size = Vector3.Scale(result.Size, affix.SizeMultiplier);
            result.Changes |= affix.Changes;
            added.AddRange(affix.AddEffects);
            traits.AddRange(affix.Traits);
        }
        added.InsertRange(0, effects);
        result.Effects = added.AsReadOnly();
        result.Traits = traits.AsReadOnly();
        Validate(result, groupEvents);
        result.PreparedTraits = VisualTraits(result);
        return result;
    }

    internal static string[] VisualTraits(SpellRecipe recipe)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var traits = new List<string>();
        foreach (string tag in recipe.Traits)
            if (!string.IsNullOrEmpty(tag) && seen.Add(tag)) traits.Add(tag);
        foreach (EffectRule rule in recipe.Effects)
        {
            if (!string.IsNullOrEmpty(rule.Trait) && seen.Add(rule.Trait)) traits.Add(rule.Trait);
            foreach (string tag in rule.Decorations)
                if (!string.IsNullOrEmpty(tag) && seen.Add(tag)) traits.Add(tag);
        }
        return traits.ToArray();
    }

    private static void Replace<T>(ref T basis, T value, HashSet<string> replaced, string field) where T : class
    {
        if (value == null) return;
        RequireExclusive(replaced, field);
        basis = value;
    }

    private static void ReplaceValue<T>(ref T basis, T? value, HashSet<string> replaced, string field) where T : struct
    {
        if (!value.HasValue) return;
        RequireExclusive(replaced, field);
        basis = value.Value;
    }

    private static void RequireExclusive(HashSet<string> replaced, string field)
    {
        if (!replaced.Add(field)) throw new ArgumentException($"两个词条同时替换同一项设置（{field}）");
    }

    private static void Validate(SpellRecipe recipe, SpellEventKind groupEvents)
    {
        if (recipe.Origin == null || recipe.Trajectory == null || recipe.Count < 1 || recipe.Count > 128 ||
            !(recipe.Duration > 0f && recipe.Duration < float.PositiveInfinity) ||
            !NonNegative(recipe.Windup) || !NonNegative(recipe.Interval) || !NonNegative(recipe.Spacing) ||
            !NonNegative(recipe.GrowthSeconds) || !NonNegative(recipe.PulseInterval) || !NonNegative(recipe.AfterTravel) ||
            !NonNegative(recipe.Contact.Barrier) || !NonNegative(recipe.Contact.Force) ||
            !Positive(recipe.Size) || !Positive(recipe.Growth) ||
            !(recipe.TrialScale > 0f && recipe.TrialScale < float.PositiveInfinity))
            throw new ArgumentException("法术配方的数量、尺寸、时间或规则无效");

        SpellEventKind available = AvailableEvents(recipe);
        CheckEvents(recipe.ContactEvents, available);
        CheckEvents(recipe.Effects, available | groupEvents);
    }

    /// <summary>从实际触点和效果逐步计算能出现的结果。</summary>
    internal static SpellEventKind AvailableEvents(SpellRecipe recipe)
    {
        SpellEventKind available = SpellEventKind.Released | SpellEventKind.Expired |
            SpellEventKind.Interrupted | SpellEventKind.Travelled | recipe.Contact.Query | recipe.ExternalResults;
        if ((recipe.Changes & ScaleChange.Divide) != 0) available |= SpellEventKind.Split;
        if (recipe.Contact.Barrier > 0f || recipe.GuardsOpening) available |= SpellEventKind.Intercepted;
        if (recipe.PulseInterval > 0f) available |= SpellEventKind.Pulse;
        if (recipe.Source is { Transit: > 0f } or { DeliversProjectile: true })
            available |= SpellEventKind.Obstacle | SpellEventKind.Blocked;
        SpellEventKind previous;
        do
        {
            previous = available;
            available |= EmittedBy(recipe.ContactEvents, previous) | EmittedBy(recipe.Effects, previous);
        } while (available != previous);

        return available;
    }

    private static SpellEventKind EmittedBy(IReadOnlyList<EffectRule> rules, SpellEventKind available)
    {
        var emitted = SpellEventKind.None;
        foreach (EffectRule rule in rules)
            if (rule != null && (available & rule.Events) != 0) emitted |= rule.Emits;
        return emitted;
    }

    private static void CheckEvents(IReadOnlyList<EffectRule> rules, SpellEventKind available)
    {
        foreach (EffectRule rule in rules)
            if (rule == null || rule.Events == SpellEventKind.None || (rule.Events & ~available) != 0)
                throw new ArgumentException("命中效果所需的事件在这份配方中没有来源");
    }

    private static bool NonNegative(float value) => value >= 0f && value < float.PositiveInfinity;
    private static bool Positive(Vector3 value) =>
        value.x > 0f && value.y > 0f && value.z > 0f && NonNegative(value.x + value.y + value.z);
}

/// <summary>身体发动的招式按承托高度抬升，指定地块和独立器物保持自己的坐标。</summary>
internal interface ISpellBodySupport
{
    /// <summary>相对寻路脚点的实际身体偏移。</summary>
    Vector3 SupportOffset { get; }
}

/// <summary>可在不同形态之间自由组合的起点。</summary>
public static class SpellOrigins
{
    public static Vector3 AtSlot(in CastAim aim, Vector3 slot) => slot;
    public static Vector3 AtSource(in CastAim aim, Vector3 slot) => aim.Source;
    public static OriginRule AboveSource(float height) =>
        (in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * height +
            (aim.World is ISpellBodySupport body ? body.SupportOffset : default);
    public static OriginRule AboveSlot(float height) => (in CastAim aim, Vector3 slot) => slot + Vector3.forward * height;
}

/// <summary>可复用的运动。实际接触由轮廓和世界决定。</summary>
public static class SpellTrajectories
{
    public static Vector3 Still(in CastStep step, float age) => step.Origin;
    public static TrajectoryRule ToAim(float seconds) => (in CastStep step, float age) =>
        Vector3.Lerp(step.Origin, step.Aim, Mathf.Clamp01(age / seconds));

    public static TrajectoryRule LevelToAim(float seconds) => (in CastStep step, float age) =>
        Vector3.Lerp(step.Origin, new Vector3(step.Aim.x, step.Aim.y, step.Origin.z), Mathf.Clamp01(age / seconds));

    public static TrajectoryRule ArcToAim(float seconds, float rise) => (in CastStep step, float age) =>
    {
        float progress = Mathf.Clamp01(age / seconds);
        return Vector3.Lerp(step.Origin, step.Aim, progress) +
               Vector3.forward * (4f * rise * progress * (1f - progress));
    };

    public static TrajectoryRule Advance(float speed) => (in CastStep step, float age) =>
        step.Origin + (Vector3)step.Forward * (age * speed);
}
