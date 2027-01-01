using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>只存空间数值。图集、场内实体号、画布与委托均由已登记的配方重新取得。</summary>
internal sealed class SpellFlightArchive
{
    /// <summary>跨场保留的真实责任人和配方。</summary>
    public long Owner, Action;
    public string Ability, Resource;
    /// <summary>已付费出手的体系层次。旧档为空。</summary>
    public float? PaidPower;
    /// <summary>额外供力的出处与已经受理的运转方式。无人物引用。</summary>
    public Support Extra;
    /// <summary>已经离手的依托，恢复候发阵位时不再征收。</summary>
    public string[] Offerings;
    /// <summary>原术自行排阵时动用的器物数。</summary>
    public int NaturalBodies;

    /// <summary>追加来源在出手后按原样继续。回报已经交割时不因读档再结一次。</summary>
    internal sealed class Support
    {
        /// <summary>两个稳定出处和这次调用的作用。</summary>
        public string First,Second;
        /// <summary>付款人的稳定编号，洞天局部编号不能代替。</summary>
        public long Payer;
        /// <summary>运转类型与熟练程度。</summary>
        public int Form,Depth;
        /// <summary>首个实际结果已由施术者收到。</summary>
        public bool Answered;
    }
    public float Capacity, Time;
    /// <summary>所属世界从施放起点起已经走过的秒数。最后一拍已结算到 Time，余下时间交给下次推进。</summary>
    public double ClockAge;
    public int Next;
    public bool Interrupted;
    public int Reflections;
    public Point ReflectedSize;
    public Opening Source;

    /// <summary>保存原施放意图和每个物理出口的时点。载入不重放出手反馈。</summary>
    internal sealed class Opening
    {
        public SpellSourceKind Kind;
        public Point Origin, Target, Direction, Centre;
        public float End, Pulse;
        public bool FacingRight;
        public List<Port> Ports = new();
    }

    internal sealed class Port
    {
        public int Index, Slot;
        public float Due, End, Opened, Near;
        public Point Aim, Origin, Outlet;
        public bool Released, Prepared;
    }

    /// <summary>施法者离开后只保存来源快照，恢复时不把本人拉回旧层。</summary>
    public Origin Departed;
    internal sealed class Origin
    {
        public Point Foot;
        public bool Friendly, FacingRight;
        public float Height, Power;
        public HashSet<long> Enemies;
    }
    public List<Member> Parts = new();
    public List<Trigger> Triggers = new();

    /// <summary>帧末已经确认、下一拍才分发的单人接触和损益。没有挂起事件时不占记录。</summary>
    public List<Receipt> Pending;
    /// <summary>已确认、尚在等拍的普通阶段。仅记录原位置和到期时刻。</summary>
    public List<Waiting> Delayed;
    internal sealed class Waiting
    {
        public float Due;
        public int Rule;
        public Receipt Event;
    }

    internal sealed class Receipt
    {
        public int Member;
        public SpellEventKind Kind;
        public SpellSubject Subject;
        public long Target;
        public float Amount;
        public Point Position, Direction, Velocity;
        public Point? From, Foot;

        internal static bool Supports(SpellEventKind kind, SpellSubject subject, long target) => kind switch
        {
            SpellEventKind.Actor or SpellEventKind.Damage or SpellEventKind.Healed =>
                subject == SpellSubject.Actor && target != 0,
            // 承力已经从挡面扣除。只有碰撞结果排队，原弹体无需仍在场。
            SpellEventKind.Intercepted => subject == SpellSubject.Projectile && target == 0,
            SpellEventKind.Reflected => subject == SpellSubject.Position && target != 0,
            _ => false
        };
    }

    /// <summary>按原阵位追溯规则。负一表示整次施放，其余为原阵的起点编号。</summary>
    internal sealed class Trigger
    {
        public int Member, Rule, Formation, Count;
        public bool Contact, Once, Hit;
        public long Target;
        public SpellSubject Subject;
    }

    /// <summary>保存三个坐标，避免将 Unity 向量的计算属性写入存档。</summary>
    internal struct Point
    {
        public float X, Y, Z;
        public static implicit operator Point(Vector3 v) => new() { X = v.x, Y = v.y, Z = v.z };
        public static implicit operator Vector3(Point p) => new(p.X, p.Y, p.Z);
        internal readonly Vector2 XY => new(X, Y);
    }

    /// <summary>借另一道法的已发部分。阵位和后招路径属于来招，受击与收束仍由当前这一次施放记录。</summary>
    internal sealed class Borrowed
    {
        public string Ability;
        public int Slot;
        public int[] Trail;
        public Point Size;
        public float Potency, Stability;
    }

    /// <summary>地面上一次生效时的脚点与有限次命中。人已离开后仍要记住本次施放的次数。</summary>
    internal sealed class Crossing
    {
        public long Target;
        public Point? Foot;
        public int Beat, Count;
    }

    /// <summary>同一法体恢复施放进度、剩余碰撞和已消费的触发资格。</summary>
    internal sealed class Member
    {
        public int Index, Slot, MemberIndex, Penetrations;
        public Borrowed Loan;
        public List<Crossing> Crossings;
        /// <summary>从主术沿各层效果序号抵达已付费的后招。仅为等待保留的触点不再推进。</summary>
        public int[] Trail;
        public string Resource;
        public bool Retired;
        /// <summary>原阵位已布下的步数和已被打断的部分。旧弹道默认均为零。</summary>
        public int Placed, Broken;
        /// <summary>地表已收的有效力量和已经归还的实收量。</summary>
        public float Fed, PaidBack;
        /// <summary>受击时只跟随仍在场的同一件依托，不保存物体引用。</summary>
        public string Original;
        public string Pledge;
        public int Revision, Mounts;
        /// <summary>携带阵眼的实际身体，读档后与原件再次核对。</summary>
        public long Carrier;
        /// <summary>已经装上的工具，由已结算的装配决定。每槽四位，破损时一并清除。</summary>
        public int Tools;
        public bool Leads, Started, Released, Paid, Locked;
        public long Target;
        public float Start, Preparation, Pause, Duration, Age, Pulse, Size, Force, Area, Barrier, Ring, NextSurface;
        public float Share, TransitAge;
        public Point Outlet;
        public string Permission, Shape;
        public Point Origin, Aim, Axis, CastAxis, Position, Velocity, Forward, Nominal, Facing, Anchor, Departure, Correction;
        public List<long> Touched = new();
        public List<Trigger> Applied = new();
        public Dictionary<int, float> Cooldowns;
        public int? SurfaceX, SurfaceY;
        public Route Flight;
    }

    /// <summary>回阵次数与最近一段真实尾迹。</summary>
    internal sealed class Route
    {
        public float Start;
        public int Round;
        public Point Turn, Home, Anchor;
        public List<Point> Trail = new();
    }
}

internal sealed partial class SpellSortie
{
    internal SpellFlightArchive.Route CaptureRoute()
    {
        var save = new SpellFlightArchive.Route { Start = start, Round = round, Home = home, Turn = turn, Anchor = anchor };
        for (int i = Samples - 1; i >= 0; i--) save.Trail.Add(Past(i));
        return save;
    }

    internal void RestoreRoute(SpellFlightArchive.Route save)
    {
        start = save.Start;
        round = save.Round;
        turn = save.Turn;
        home = save.Home;
        anchor = save.Anchor;
        Samples = head = 0;
        foreach (var point in save.Trail) Record(point);
    }
}

public sealed partial class SpellInstance
{
    /// <summary>接触记录中的目标在持久层只使用永久编号。</summary>
    internal SpellFlightArchive.Member CaptureMember(Func<long, long> identity)
    {
        var member = new SpellFlightArchive.Member
        {
            Resource=Recipe.PaymentResource,
            Shape = Step.Shape.GetType().FullName, Index = Step.Index, Slot = Step.FormationIndex, MemberIndex = Step.Member, Leads = Step.LeadsWave,
            Origin = Step.Origin, Aim = Step.Aim, Axis = (Vector3)Step.Forward, CastAxis = (Vector3)Step.CastForward,
            Start = Step.Start, Target = identity(Step.TargetId), Share = Step.EffectShare, Permission = Step.FollowPermission,
            TransitAge = TransitAge, Outlet = SourceOutlet,
            Started = Started, Released = Released, Paid = EffectPaid, Locked = AimLocked, Preparation = PreparationAt,
            Nominal = NominalOrigin, Facing = (Vector3)NominalForward, Anchor = OpeningAnchor, Ring = RingRadius,
            Departure = departureVelocity, Correction = nativeVelocityCorrection, Pause = PausedSeconds,
            Duration = Duration, Age = Frame.Age, Position = Frame.Position, Velocity = Frame.Velocity,
            Forward = (Vector3)Frame.Forward, Pulse = NextPulse, Penetrations = PenetrationsLeft,
            Size = RemainingSize, Force = RemainingForce, Area = StoredArea, Barrier = Barrier, Pledge = Pledge,
            SurfaceX = LastSurface?.x, SurfaceY = LastSurface?.y, NextSurface = NextSurfaceAt,
            Cooldowns = cooldowns == null ? null : new(cooldowns), Flight = Sortie?.CaptureRoute()
        };
        foreach (long id in touched) member.Touched.Add(identity(id));
        foreach (var key in applied)
            member.Applied.Add(new SpellFlightArchive.Trigger { Rule = key.Rule, Target = identity(key.Target) });
        return member;
    }

    internal static SpellInstance ResumeMember(SpellRecipe recipe, SpellFlightArchive.Member data,
        ISpellWorld world, Func<long, long> resolve)
    {
        var step = new CastStep(data.Origin, data.Aim, data.Axis.XY, data.Start, data.Index, resolve(data.Target),
            recipe.Shape, data.Trail is {Length:>0}, data.Slot, data.Leads, data.CastAxis.XY, data.Share, data.Permission, world, data.MemberIndex);
        var part = new SpellInstance(recipe, step, data.Trail?.Length??0, recipe.PreparedTraits)
        {
            Ended=data.Retired, TransitAge = data.TransitAge, SourceOutlet = data.Outlet,
            Started = data.Started, Released = data.Released, EffectPaid = data.Paid, AimLocked = data.Locked,
            PreparationAt = data.Preparation, NominalOrigin = data.Nominal, NominalForward = data.Facing.XY,
            OpeningAnchor = data.Anchor, RingRadius = data.Ring, departureVelocity = data.Departure,
            nativeVelocityCorrection = data.Correction, PausedSeconds = data.Pause, Duration = data.Duration,
            NextPulse = data.Pulse, PenetrationsLeft = data.Penetrations, RemainingSize = data.Size,
            RemainingForce = data.Force, StoredArea = data.Area, Barrier = data.Barrier, Pledge = data.Pledge,
            NextSurfaceAt = data.NextSurface, cooldowns = data.Cooldowns
        };
        if (data.SurfaceX is int x && data.SurfaceY is int y) part.LastSurface = new Vector2Int(x, y);
        var frame = part.FrameAt(data.Position, data.Age);
        part.Frame = new SpellFrame(data.Position, data.Forward.XY, frame.Size, frame.Age, frame.Progress, step.Index,
            data.Velocity, step.Aim, frame.LandedAge, frame.ContactSize, tension: frame.Tension);
        foreach (long id in data.Touched) part.touched.Add(resolve(id));
        foreach (var key in data.Applied) part.applied.Add((key.Rule, resolve(key.Target)));
        if (data.Flight != null)
        {
            part.Sortie = new SpellSortie(part, (ISpellFormationWorld)world);
            part.Sortie.RestoreRoute(data.Flight);
        }
        return part;
    }
}

public sealed partial class SpellRunner
{
    /// <summary>仅在接触已提交的边界取得独立飞行段。没有持久归属的目标不能借用别人的序号。</summary>
    internal bool CaptureFlight(SpellFlightArchive save, Func<long, long> identity,SpellRecipe root)
    {
        if (cancelled || waiting != 0 || (parts.Count==0 && delayed.Count==0 && pending.Count==0) ||
            formations is { Count: > 0 } || transferredGround is { Count: > 0 }) return false;
        save.Time = current;
        save.Next = nextIndex;
        foreach (var part in parts)
        {
            if (part.Ended || part.AwaitingPenetration || !part.Released && part.NotifyRelease!=null ||
                part.Station != null || part.PreviousRoute != null || part.Neighbour != null ||
                !SaveStage(save,root,part,identity,false)) return false;
        }
        if (delayed.Count>0 && !SaveDelays(save,root,identity)) return false;
        var seen = new HashSet<(int Group, EffectRule Rule)>();
        // 隔阵碰撞可能先耗尽一面屏障，随后才轮到所属执行器读最后一批触点。
        // 已退场的挡面只供分发回执，不会再占位、承伤或出手。
        var retained = pending.Count > 0 ? new HashSet<int>(save.Parts.Select(row => row.Index)) : null;
        foreach (var item in pending)
        {
            var e = item.Event;
            if (!SpellFlightArchive.Receipt.Supports(e.Kind, e.Subject, e.Target) ||
                e.Ground != null || e.Tiles != null || e.GuardHeld != null) return false;
            var part = item.Part;
            if (retained.Add(part.Step.Index))
            {
                if (!part.Ended || !part.Released || part.Station != null || part.PreviousRoute != null ||
                    part.Recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still ||
                    part.Recipe.ConstructedBarrier <= 0f && part.Recipe.Contact.Barrier <= 0f ||
                    !SaveStage(save, root, part, identity, true)) return false;
                SaveRules(part, part.Recipe.ContactEvents, true);
                SaveRules(part, part.Recipe.Effects, false);
            }
            (save.Pending ??= new()).Add(new()
            {
                Member = part.Step.Index, Kind = e.Kind, Subject = e.Subject, Position = e.Point,
                Target = identity(e.Target), Amount = e.Amount, Direction = (Vector3)e.Direction,
                From = e.From, Foot = (Vector3?)e.RecipientFoot, Velocity = e.AppliedVelocity
            });
        }
        // 规则按配方中的位置恢复。一次触发可能覆盖多个阵位，不能按法体分别重置。
        foreach (var part in parts)
        {
            SaveRules(part, part.Recipe.ContactEvents, true);
            SaveRules(part, part.Recipe.Effects, false);
        }
        return true;

        void SaveRules(SpellInstance part, IReadOnlyList<EffectRule> rules, bool contact)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                int group = part.Step.Index - part.Step.FormationIndex;
                if (!seen.Add((group, rule))) continue;
                SpellFlightArchive.Trigger Add()
                {
                    var point = new SpellFlightArchive.Trigger
                        { Member = part.Step.Index, Contact = contact, Rule = i, Formation = group };
                    save.Triggers.Add(point);
                    return point;
                }
                if (castEffects?.Contains(rule) == true) Add().Once = true;
                if (stageCounts != null && stageCounts.TryGetValue((group, rule), out int limit)) Add().Count = limit;
                if (formationEffects != null)
                    foreach (var key in formationEffects)
                        if (key.Rule == rule && key.Formation == group) Add().Target = identity(key.Target);
                if (damageGates != null && damageGates.TryGetValue((group, rule), out var gate))
                    gate.Capture(Add, identity);
            }
        }
    }

    private SpellInstance FindReceiver(int index, Dictionary<int, SpellInstance> retired) =>
        retired != null && retired.TryGetValue(index, out var found) ? found :
            parts.First(p => p.Step.Index == index);

    /// <summary>在局部编号重建后接回原调度，不重复发送释放、接触与支付。</summary>
    internal SpellRecipe ResumeFlight(SpellFlightArchive save, SpellRecipe recipe, Func<long, long> resolve,
        IReadOnlyDictionary<int, SpellRecipe> borrowed = null)
    {
        if (recipe.PreparedTraits == null) recipe = RecipeComposer.Compose(recipe);
        if (!recipe.Allocated && World is ISpellScaleSource scale) recipe = scale.Allocate(recipe, 0);
        current = save.Time;
        nextIndex = save.Next;
        Dictionary<int,SpellInstance> retired=null;
        foreach (var member in save.Parts)
        {
            var stage = member.Loan == null ? ResolveStage(member, recipe) :
                borrowed != null && borrowed.TryGetValue(member.Index, out var copy)
                    ? copy : throw new InvalidOperationException("在途法体缺少借来的阵位");
            if (member.Slot<0 || member.Slot >= save.Next || stage.Companions != null &&
                (stage.CastOrder == null || member.Slot >= stage.CastOrder.Length))
                throw new InvalidOperationException("原阵位已经不存在");
            var definition = stage.MemberAt(member.Slot);
            if (member.Shape != null && member.Shape != definition.Shape.GetType().FullName)
                throw new InvalidOperationException("阵位对应的法体已改变");
            var part=SpellInstance.ResumeMember(definition,member,World,resolve);
            if(member.Retired)(retired??=new()).Add(member.Index,part);
            else parts.Add(part);
        }
        if (save.Delayed!=null)ResumeDelays(save,retired,resolve);
        if (save.Pending != null)
            foreach (var item in save.Pending)
            {
                if (!SpellFlightArchive.Receipt.Supports(item.Kind, item.Subject, item.Target) ||
                    !(item.Amount >= 0 && item.Amount < float.PositiveInfinity))
                    throw new InvalidOperationException("待分发的接触记录无效");
                var part = FindReceiver(item.Member, retired);
                pending.Enqueue((part, new SpellEvent(item.Kind, item.Position, resolve(item.Target),
                    item.Amount, item.Direction.XY, item.Subject, item.From,
                    recipientFoot: item.Foot?.XY, appliedVelocity: item.Velocity)));
            }
        foreach (var trigger in save.Triggers)
        {
            var member = FindReceiver(trigger.Member, retired).Recipe;
            var rule = (trigger.Contact ? member.ContactEvents : member.Effects)[trigger.Rule];
            var key = (trigger.Formation, rule);
            if (trigger.Once) (castEffects ??= new()).Add(rule);
            else if (trigger.Count > 0) (stageCounts ??= new())[key] = trigger.Count;
            else if (trigger.Hit)
            {
                damageGates ??= new();
                if (!damageGates.TryGetValue(key, out var gate)) damageGates[key] = gate = new(rule.DamageFrequency);
                gate.Restore(trigger, resolve);
            }
            else (formationEffects ??= new()).Add((trigger.Formation, rule, resolve(trigger.Target)));
        }
        return recipe;
    }
}
