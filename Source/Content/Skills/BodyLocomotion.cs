using System.Linq;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>身体动作的实际脚下与足底锚点；预测只计算数字，确认后才移动人物。</summary>
internal sealed partial class BodyLocomotion
{
    /// <summary>可选实际模型阻挡；只在主线程预测中查询，不依赖显示回调。</summary>
    internal static System.Func<Vector3, Vector3, float, bool> ObstacleAllowed;

    /// <summary>瞬时放置只检查终点，不继承步行时允许离开重叠的例外。</summary>
    internal static System.Func<Vector3, float, bool> DestinationAllowed;

    /// <summary>实际模型的可站立表面；输入脚下、半径、允许的最高表面，不存在时返回负无穷。</summary>
    internal static System.Func<Vector3, float, float, float> SurfaceHeight;

    /// <summary>实际表面的稳定建筑身份、世界高度与模型内高度。</summary>
    internal static System.Func<Vector3, float, float, BodySurfaceContact> SurfaceContact;

    /// <summary>按稳定建筑身份和模型内高度恢复承托；当前位置与半径仍使用世界单位。</summary>
    internal static System.Func<Vector2, float, long, float, BodySurfaceContact> SavedSurface;

    /// <summary>实际模型的顶棚；输入脚下、半径、身体原上端，不存在时返回正无穷。</summary>
    internal static System.Func<Vector3, float, float, float> CeilingHeight;

    /// <summary>本次实际人物，只在主线程查询原版通行规则。</summary>
    private readonly Actor actor;
    /// <summary>局部格网独占通行检查，避开主图同坐标的建筑和水面。</summary>
    private readonly Core.SubWorlds.Runtime.SubWorldCombat space;

    /// <summary>共同动作和已经采集的固定身体。</summary>
    private readonly CompiledBodyAction action;

    /// <summary>另一套实际身体，空值只有原版参考身体。</summary>
    private readonly BodyFit fit;

    /// <summary>起势坐标系，路径不因人物转身被重复旋转。</summary>
    private readonly Vector3 forward, side;

    /// <summary>起势锁定的前进尺度。横向步态仍按身体尺寸计算。</summary>
    private readonly float? forwardStepScale;

    /// <summary>接续的短踏步与原步法在同一次脚点求解中推进。</summary>
    private readonly Vector3 lead;
    private readonly float leadSeconds;

    /// <summary>只在确认后替换的完整运动与落脚状态。</summary>
    private State current;

    /// <summary>最后确认写入原版的离地高度，外部只改高度也会失去旧运动控制。</summary>
    private float expectedHeight;
    /// <summary>一次有限步法只报告一个实际到达结果。</summary>
    private bool reportedArrival;

    /// <summary>同一时点的实际人物脚下及支撑输入。</summary>
    internal readonly struct Pose
    {
        /// <summary>实际人物脚下，含共同地表与离地高度。</summary>
        internal readonly Vector3 Root;

        /// <summary>已由世界锚点换算的足底，不把接地足底随人物一起平移。</summary>
        internal readonly BodySupportPose Support;

        /// <summary>结果确认后实际留在空中的累计时间。</summary>
        internal readonly float ResponseDelay;

        /// <summary>保存同一时刻的数值。</summary>
        /// <param name="root">人物脚下。</param><param name="support">实际支撑。</param>
        /// <param name="responseDelay">实际空中等待。</param>
        internal Pose(Vector3 root, BodySupportPose support, float responseDelay)
        {
            Root = root;
            Support = support;
            ResponseDelay = responseDelay;
        }
    }

    /// <summary>一份可复制的完整预测，不引用可变原始资料。</summary>
    private struct State
    {
        /// <summary>共同动作时间及该时刻实际体高。</summary>
        internal float Age, Height;

        /// <summary>最后已确认小段的实际竖直速度，碰到承托或顶棚时为零。</summary>
        internal float VerticalSpeed;

        /// <summary>已经确认的平面速度，结果后的空中运动只继承这个实际速度。</summary>
        internal Vector3 PlanarSpeed;

        /// <summary>本次结果后在空中等待的世界秒数。</summary>
        internal float ResponseDelay;

        /// <summary>腾起时的实际地面基准及本时刻离地比例，空中不跟着下方山坡突然升降。</summary>
        internal float FlightGround, Rise, RequestedZ;

        /// <summary>制作过程是否仍处于这次腾起中。</summary>
        internal bool Airborne;

        /// <summary>本次高度被实际地面或顶棚截停。</summary>
        internal bool HeightBlocked;
        /// <summary>被墙面或地形截去的那段步法不会在后续补走。</summary>
        internal bool FootworkClipped;

        /// <summary>人物及两足的实际世界位置。</summary>
        internal Vector3 Root, Left, Right;

        /// <summary>足底是否正在提供地面支撑。</summary>
        internal bool LeftPlanted, RightPlanted;

        /// <summary>非人身体各实际足的世界锚点；不用人形双足替代。</summary>
        internal BodyFootPose[] Feet;
        /// <summary>该候选的真实非人身体和承托，与落脚同时确认。</summary>
        internal BodyJointFrame Joint;
    }

    /// <summary>从真实起势建立双足，不读取三维显示回调。</summary>
    /// <param name="actor">实际人物。</param><param name="action">本次共同动作。</param>
    /// <param name="frame">已采集的身体及起势脚下。</param><param name="terrain">共同地表。</param>
    /// <param name="joint">实际非人身体，空值为人形。</param>
    /// <param name="mirrorFootwork">本次是否使用步法的另一侧。</param>
    internal BodyLocomotion(Actor actor, CompiledBodyAction action, in BodyFrame frame, AbilityHeightField terrain,
        BodyJointBinding joint = null, bool mirrorFootwork = false, Vector2 footworkLead = default,
        Core.SubWorlds.Runtime.SubWorldCombat space = null)
    {
        this.space = space;
        this.actor = actor;
        this.action = action;
        fit = frame.Fit;
        lead = footworkLead;
        leadSeconds = Mathf.Clamp(action.ReleaseAt + .045f, .12f, .26f);
        footworkSide = mirrorFootwork ? -1f : 1f;
        forward = frame.Forward;
        side = Vector3.Cross(forward, Vector3.forward);
        if (action.Construction.FootworkTargetDistance > 0f)
            forwardStepScale = Mathf.Clamp(frame.AimDistance, 0f, action.Construction.FootworkTargetDistance);
        this.joint = joint;
        naturalFeet = joint?.NaturalFeet(frame.Joint, frame.Foot, forward, frame.Height);
        current = new State
        {
            Root = frame.Foot, Height = frame.Height,
            FlightGround = SupportFloor(terrain, frame.Foot, frame.Foot.z + .00001f, frame.Height * .16f)
        };
        UpdateFeet(ref current, action.Support(0f), terrain);
        expectedHeight = frame.Foot.z - Ground(terrain, frame.Foot);
    }

    /// <summary>外部搬运后不再让旧步法把人物拉回原路径。</summary>
    internal bool OwnsPosition => Vector2.Distance(actor.current_position, current.Root) < .0001f &&
        Mathf.Abs(actor.position_height - expectedHeight) < .0001f;

    /// <summary>承托消失的交接只同步实际离地高度，不重跑旧步法。</summary>
    /// <param name="height">刚刚发布的原版离地高度。</param>
    internal void AcceptHeight(float height) => expectedHeight = height;

    /// <summary>最后确认的根点，不用新地面把旧世界高度直接吸回地表。</summary>
    internal Vector3 Root => current.Root;

    /// <summary>实际小段的完整速度，交还受力时不丢掉平面惯性。</summary>
    internal Vector3 Velocity => current.PlanarSpeed + Vector3.forward * current.VerticalSpeed;

    /// <summary>原先站稳的承托消失时才转入下落，制作腾起不冒充失去支撑。</summary>
    /// <param name="terrain">本轮共同地表。</param>
    internal bool LostSupport(AbilityHeightField terrain) => !current.Airborne && !response.HasValue &&
        SupportFloor(terrain, current.Root, current.Root.z + .0001f, current.Height * .16f, current.Height * 1.04f) <
        current.Root.z - current.Height * .2f;

    /// <summary>空中中断继承已确认的实际速度，不再读取可能已经被碰撞截停的制作曲线。</summary>
    internal float VerticalSpeed => current.VerticalSpeed;

    /// <summary>初始双足也必须实际可达，不能等到取得控制和支付后才让身体求解抛出错误。</summary>
    /// <param name="terrain">受理时已采集的共同地表。</param>
    internal bool CanStart(AbilityHeightField terrain) =>
        (joint == null || action.Support(0f).Parts.Select(foot => foot.Part).SequenceEqual(naturalFeet.Select(foot => foot.Part))) &&
        CanStand(Calculate(0f, current.Height, terrain), terrain);

    /// <summary>预测任一共同时间，不修改人物或已经确认的锚点。</summary>
    /// <param name="age">施放世界秒数。</param><param name="height">本步体高。</param>
    /// <param name="terrain">本轮共同地表。</param>
    internal Pose Sample(float age, float height, AbilityHeightField terrain) =>
        Describe(Calculate(age, height, terrain));

    /// <summary>真实接触边界已经确认后，才一起提交脚下和落脚。</summary>
    /// <param name="age">已经确认的时间。</param><param name="height">本步实际体高。</param>
    /// <param name="terrain">本轮共同地表。</param>
    internal Pose Commit(float age, float height, AbilityHeightField terrain)
    {
        current = Calculate(age, height, terrain);
        expectedHeight = current.Root.z - Ground(terrain, current.Root);
        return Describe(current);
    }

    /// <summary>到达由实际提交的位置、完整行程与落脚来确认。</summary>
    internal bool TakeArrival()
    {
        if (reportedArrival || response.HasValue || current.Airborne || current.FootworkClipped ||
            action.Construction.FootworkTravel <= .01f ||
            current.Age < action.Construction.FootworkEnd + (action.HoldAt <= action.Construction.FootworkEnd
                ? action.HoldUntil - action.HoldAt : 0f)) return false;
        reportedArrival = true;
        return true;
    }

    /// <summary>依次推进局部曲线、原版阻挡和实际足底，失败的位移不会在下一步补跳过去。</summary>
    /// <param name="age">请求的共同时间。</param><param name="height">本步体高。</param>
    /// <param name="terrain">共同地表。</param>
    private State Calculate(float age, float height, AbilityHeightField terrain)
    {
        State value = current;
        if (height != value.Height)
        {
            value.Left = value.Root + (value.Left - value.Root) * (height / value.Height);
            value.Right = value.Root + (value.Right - value.Root) * (height / value.Height);
            value.Height = height;
        }

        if (response.HasValue) return CalculateResponse(age, value, terrain);
        age = Mathf.Clamp(age, value.Age, action.Duration);
        while (value.Age < age)
        {
            float next = Mathf.Min(age, value.Age + Mathf.Min(.02f,
                action.FootworkStep(value.Age) / Mathf.Max(1f, Mathf.Max(height, forwardStepScale ?? height))));
            if (next <= value.Age) next = age;
            action.Footwork(value.Age, out Vector3 before, out _);
            action.Footwork(next, out Vector3 after, out _);
            Vector3 requested = value.Root + FootworkDelta(after - before, height);
            if (value.Age < leadSeconds && lead.sqrMagnitude > .00001f)
                requested += lead * (LeadAt(next) - LeadAt(value.Age));
            BodySupportPose support = action.Support(next);
            State candidate = value;
            candidate.Age = next;
            candidate.Airborne = support.Rise > .000001f;
            if (candidate.Airborne && !value.Airborne)
                candidate.FlightGround =
                    SupportFloor(terrain, value.Root, value.Root.z + .00001f, height * .16f);
            candidate.Root = requested;
            SetHeight(ref candidate, support, terrain);
            UpdateFeet(ref candidate, support, terrain);
            if (!Allowed(value, candidate, terrain))
            {
                // 二分只处理这一小段，已受阻的剩余行程随时间流逝，不积成下一次瞬移。
                float low = 0f, high = 1f;
                for (int i = 0; i < 18; i++)
                {
                    float middle = (low + high) * .5f;
                    State trial = candidate;
                    trial.Root = Vector3.Lerp(value.Root, requested, middle);
                    SetHeight(ref trial, support, terrain);
                    UpdateFeet(ref trial, support, terrain, value);
                    if (Allowed(value, trial, terrain)) low = middle;
                    else high = middle;
                }

                candidate.Root = Vector3.Lerp(value.Root, requested, low);
                candidate.FootworkClipped |= ((Vector2)(candidate.Root - requested)).sqrMagnitude > .000001f;
                SetHeight(ref candidate, support, terrain);
                UpdateFeet(ref candidate, support, terrain, value);
            }

            candidate.PlanarSpeed = (candidate.Root - value.Root) / (candidate.Age - value.Age);
            candidate.PlanarSpeed.z = 0f;
            candidate.VerticalSpeed = candidate.HeightBlocked
                ? 0f
                : (candidate.Root.z - value.Root.z) / (candidate.Age - value.Age);
            value = candidate;
        }

        // 本轮没有推进时间时仍允许更新地表；已经截停的高度不能在返回前又被制作曲线覆盖。
        if (age == current.Age)
        {
            SetHeight(ref value, action.Support(age), terrain);
            UpdateFeet(ref value, action.Support(age), terrain);
        }

        return value;
    }

    /// <summary>接地足保持世界锚点，抬起后跟随共同身体，重新落脚才取得新锚点。</summary>
    /// <param name="value">本时刻完整身体。</param><param name="support">制作的同刻足底。</param>
    /// <param name="terrain">实际地表。</param><param name="previous">试探阻挡时沿用原落脚状态。</param>
    private void UpdateFeet(ref State value, BodySupportPose support, AbilityHeightField terrain,
        State? previous = null)
    {
        if (joint != null) { UpdateNamedFeet(ref value, support, terrain, previous); return; }
        State old = previous ?? value;
        Quaternion heading = Quaternion.AngleAxis(Angles(value).x, Vector3.forward);
        Vector3 root = value.Root;
        float height = value.Height;
        bool airborne = value.Airborne;
        value.Left = Foot(old.Left, support.LeftFoot, old.LeftPlanted && support.LeftPlanted);
        value.Right = Foot(old.Right, support.RightFoot, old.RightPlanted && support.RightPlanted);
        value.LeftPlanted = support.LeftPlanted;
        value.RightPlanted = support.RightPlanted;

        Vector3 Foot(Vector3 anchor, Vector3 local, bool planted)
        {
            Vector3 point = planted ? anchor : root + heading * Map(local) * height;
            float floor = SupportFloor(terrain, point, Mathf.Max(root.z, anchor.z) + .00001f, height * .035f);
            point.z = planted ? floor :
                airborne ? Mathf.Max(floor, root.z + local.z * height) : floor + local.z * height;
            return point;
        }
    }

    /// <summary>原版墙格、水域和熔岩规则，以及固定腿骨共同限制实际根点。</summary>
    /// <param name="from">已确认的起点。</param><param name="to">本次候选。</param>
    /// <param name="terrain">实际地表。</param>
    private bool Allowed(in State from, in State to, AbilityHeightField terrain)
    {
        if (space != null)
        {
            if (!space.Contains(to.Root) || !space.ClearPath(from.Root, to.Root)) return false;
            var cell = Vector2Int.FloorToInt(to.Root);
            if (!to.Airborne && space.Wet(cell) && !space.Wet(Vector2Int.FloorToInt(from.Root)) &&
                actor?.isWaterCreature() != true) return false;
            return CanStand(to, terrain);
        }
        if (!CanTranslate(from.Root, to.Root, to.Height, terrain) ||
            !ConstructedAbilityService.GroundMovementAllowed(actor, from.Root, to.Root, to.Height)) return false;
        WorldTile start = World.world.GetTileSimple((int)from.Root.x, (int)from.Root.y),
            end = World.world.GetTileSimple((int)to.Root.x, (int)to.Root.y);
        float rise = to.Root.z - Ground(terrain, to.Root);
        if (to.Airborne && Ground(terrain, to.Root) >
            to.RequestedZ + .000001f &&
            Vector2.Distance(from.Root, to.Root) > .000001f) return false;
        if (end != start)
        {
            if (rise <= .000001f && end.Type.ocean && !start.Type.liquid && !actor.isWaterCreature()) return false;
            if (rise <= .000001f && end.Type.lava && !start.Type.lava && !actor.isImmuneToFire()) return false;
        }

        if (joint == null && !to.LeftPlanted && !to.RightPlanted) return true;
        return CanStand(to, terrain);
    }

    /// <summary>自走和被带动共用地图边界、墙格及已接入的真实模型阻挡。</summary>
    /// <param name="from">该小段真实起点。</param><param name="to">本次候选终点。</param>
    /// <param name="height">实际体高。</param><param name="terrain">共同地表。</param>
    internal static bool CanTranslate(Vector3 from, Vector3 to, float height, AbilityHeightField terrain)
    {
        if (ObstacleAllowed?.Invoke(from, to, height) == false) return false;
        Vector2 point = to;
        if (!Toolbox.inMapBorder(ref point)) return false;
        WorldTile start = World.world.GetTileSimple((int)from.x, (int)from.y),
            end = World.world.GetTileSimple((int)to.x, (int)to.y);
        bool leavingBlock = start.Type.block && (!start.Type.mountains || end.Type.mountains);
        return end == start || !end.Type.block || leavingBlock || to.z - Ground(terrain, to) > end.Type.block_height;
    }

    /// <summary>在最低合法髋高仍无法连到地面足底时停止根点，不能伸长腿或拖动已踩实的脚。</summary>
    /// <param name="value">候选身体及已固定的足底。</param>
    /// <param name="terrain">同轮实际地表。</param>
    private bool CanStand(in State value, AbilityHeightField terrain)
    {
        if (joint != null)
            return value.Joint.Supported;
        float minimum = .125f - CompiledBodyAction.HipHeight;
        Vector3 left = Local(value.Left - value.Root) / value.Height,
            right = Local(value.Right - value.Root) / value.Height;
        if (value.LeftPlanted) minimum = Mathf.Max(minimum, left.z + .125f - CompiledBodyAction.HipHeight);
        if (value.RightPlanted) minimum = Mathf.Max(minimum, right.z + .125f - CompiledBodyAction.HipHeight);
        if (fit != null)
        {
            if (value.LeftPlanted) minimum = Mathf.Max(minimum, left.z + fit.LeftMinimum - fit.LeftHip.z);
            if (value.RightPlanted) minimum = Mathf.Max(minimum, right.z + fit.RightMinimum - fit.RightHip.z);
        }

        Quaternion turn =
            Quaternion.AngleAxis(Angles(value).x + Angles(value).y, Vector3.forward);
        return Leg(left, true, value.LeftPlanted) && Leg(right, false, value.RightPlanted);

        bool Leg(Vector3 foot, bool leftSide, bool planted)
        {
            if (!planted) return true;
            Vector3 centre = Vector3.forward * (CompiledBodyAction.HipHeight + minimum);
            if (Vector3.Distance(centre, foot) > CompiledBodyAction.LegReach - .00001f) return false;
            BodyLegFit native = BodyLegFit.Native(leftSide);
            if (!Fits(native.Hip, native.Upper + native.Lower)) return false;
            return fit == null || Fits(leftSide ? fit.LeftHip : fit.RightHip, leftSide ? fit.LeftLeg : fit.RightLeg);

            bool Fits(Vector3 hip, float length)
            {
                Vector3 rotated = Local(turn * Map(hip)) + Vector3.forward * minimum;
                return Vector3.Distance(rotated, foot) <= length * BodyJointSolver.Extension - .00001f;
            }
        }
    }

    /// <summary>最后才把世界足底换成固定起势方向中的数值输入，工作线程不访问人物。</summary>
    /// <param name="value">已经完成的同刻身体。</param>
    private Pose Describe(in State value) => new(value.Root, joint != null
        ? new BodySupportPose(value.Feet, value.Rise, Angles(value).x, value.Joint)
        : new BodySupportPose(Local(value.Left - value.Root) / value.Height, Local(value.Right - value.Root) / value.Height,
            value.Rise, value.LeftPlanted, value.RightPlanted), value.ResponseDelay);

    /// <summary>地面移动跟随真实地表，空中保留起跳基准，提前碰到地面时不穿入地表。</summary>
    /// <param name="value">本时刻完整运动。</param><param name="support">同刻制作高度。</param>
    /// <param name="terrain">共同地表。</param>
    private void SetHeight(ref State value, BodySupportPose support, AbilityHeightField terrain)
    {
        Vector3 previous = value.Root;
        float floor = SupportFloor(terrain, value.Root,
            value.Root.z + (value.Airborne ? .00001f : value.Height * .2f), value.Height * .16f,
            value.Height * 1.04f);
        float baseline = floor;
        if (value.Airborne)
        {
            action.Flight(value.Age, out float progress, out float until);
            action.Footwork(value.Age, out Vector3 here, out _);
            action.Footwork(until, out Vector3 landing, out _);
            float destination = SupportFloor(terrain, value.Root + FootworkDelta(landing - here, value.Height),
                value.FlightGround + .00001f, value.Height * .16f, value.Height * 1.04f);
            baseline = Mathf.Lerp(value.FlightGround, destination, Mathf.SmoothStep(0f, 1f, progress));
        }

        value.RequestedZ = baseline + support.Rise * (action.Construction.RiseInWorldUnits ? 1f : value.Height);
        value.Root.z = Mathf.Max(floor, value.RequestedZ);
        value.HeightBlocked = value.RequestedZ < floor;
        if (space == null && value.Root.z > previous.z && CeilingHeight != null)
        {
            float ceiling = CeilingHeight(value.Root, value.Height * .16f, previous.z + value.Height * 1.04f);
            float capped = Mathf.Max(floor, Mathf.Min(value.Root.z, ceiling - value.Height * 1.04f - .00001f));
            value.HeightBlocked |= capped < value.Root.z;
            value.Root.z = capped;
        }

        value.Rise = (value.Root.z - floor) / value.Height;
    }

    /// <summary>小世界的脚点以本格为零。主世界才查询原版地形和活动建筑。</summary>
    private float SupportFloor(AbilityHeightField terrain, Vector3 point, float maximum, float radius, float clearance = 0f) =>
        space == null ? Floor(terrain, point, maximum, radius, clearance) : 0f;

    /// <summary>同一地表上叠加实际承托，模型表面不得高于本步可到达高度。</summary>
    /// <param name="terrain">共同地表。</param><param name="point">查询脚下。</param>
    /// <param name="maximum">允许的最高表面。</param><param name="radius">实际支撑半径。</param>
    /// <param name="clearance">大于零时还须容纳完整身体，逐足查询为零。</param>
    internal static float Floor(AbilityHeightField terrain, Vector3 point, float maximum, float radius,
        float clearance = 0f)
    {
        // 从可到达的最高表面向下选择；不能为了踩上台阶把头挤进顶棚。
        float ground = Ground(terrain, point);
        while (maximum > ground)
        {
            float surface = SurfaceHeight?.Invoke(point, radius, maximum) ?? float.NegativeInfinity;
            if (!(surface > ground)) break;
            if (clearance <= 0f || CeilingHeight == null ||
                surface + clearance <=
                CeilingHeight(point, radius, surface + clearance * (.2f / 1.04f) + .0001f) + .00001f) return surface;
            maximum = surface - .001f;
        }

        return ground;
    }

    /// <summary>制作坐标转地图方向。</summary><param name="value">前、侧、高。</param>
    private Vector3 Map(Vector3 value) => forward * value.x + side * value.y + Vector3.forward * value.z;

    /// <summary>让短踏步的起止速度连续。</summary>
    private float LeadAt(float time) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / leadSeconds));

    /// <summary>只对步法前进量应用起势时的目标尺度。</summary>
    private Vector3 FootworkDelta(Vector3 delta, float height) =>
        ProjectStep(delta, height, forward, side, forwardStepScale, footworkSide);

    /// <summary>身体局部的前、侧、上位移统一按出手方向、体型和目标距离投影。</summary>
    internal static Vector3 ProjectStep(Vector3 delta, float height, Vector3 forward, Vector3 side,
        float? targetDistance, float mirror) =>
        forward * (delta.x * (targetDistance ?? height)) + side * (delta.y * height * mirror) +
        (targetDistance.HasValue ? Vector3.zero : Vector3.forward * (delta.z * height));

    /// <summary>本次局部步法采用的左右方向。</summary>
    private readonly float footworkSide;

    /// <summary>地图方向转固定制作坐标。</summary><param name="value">地图位移。</param>
    private Vector3 Local(Vector3 value) => new(Vector3.Dot(value, forward), Vector3.Dot(value, side), value.z);

    /// <summary>只读已经采集的共同地表。</summary><param name="terrain">本轮地表。</param><param name="point">地图位置。</param>
    private static float Ground(AbilityHeightField terrain, Vector3 point) => terrain?.Sample(point.x, point.y) ?? 0f;
}
