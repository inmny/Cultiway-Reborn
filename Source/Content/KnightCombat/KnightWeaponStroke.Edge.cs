using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>同一组刀锋笔画可沿短刃、长柄或其变式走动。采样来自本招真实持物。</summary>
internal sealed partial class KnightWeaponStroke : IInkTarget
{
    /// <summary>使用锋面画法的兵器。</summary>
    private bool HasEdge => weapon is "sword" or "spear";
    /// <summary>两种刃面沿用法术的亮度层次。</summary>
    private Pigment Metal => weapon == "sword" ? Pigment.Steel : Pigment.Jade;
    /// <summary>本场的相机和笔画额度。</summary>
    private SpellInkBatch InkBatch => (local ? scene.Casts : Batch).Ink;
    /// <summary>演武和小世界各自的画布支点。</summary>
    private Transform canvasRoot;
    /// <summary>取实际编译后的末段，变式可改变拍数。</summary>
    private int lastStage;
    /// <summary>实际出刃前最后一个姿势，只作为本拍弧光的起点。</summary>
    private StrokeSample? ready;
    /// <summary>快招之间先露出空隙，重击和长距离突进保留较长的余形。</summary>
    private float EdgeLife => maneuver switch
    {
        KnightManeuver.Flurry => .154f,
        KnightManeuver.Heavy or KnightManeuver.Charge or KnightManeuver.Skyfall => .255f,
        _ => .202f
    };

    bool IInkTarget.Visible(SpellInkBatch batch, in InkPose pose, float margin, out float detail)
    {
        detail = 1;
        if (air.IsPreview) return true;
        return canvasRoot != null && canvasRoot.gameObject.activeInHierarchy &&
            batch.InView(pose, local ? (Vector2)canvasRoot.position : Vector2.zero, margin, out detail);
    }

    void IInkTarget.Apply(InkLines lines)
    {
        if (Ended || lines.Marks.Count==0) return;
        Vector2 corner = origin + new Vector2(-1, 1) * (CanvasSize / (2 * CanvasDensity));
        lines.Append(air,ground,corner,CanvasDensity,local?localFoot.y:foot.y);
        // 异步笔画在直接刃轨之后归并。即便本拍没有旧轨迹、画布曾经清空，也要提交新落笔。
        air.Publish();
        ground.Publish();
    }

    /// <summary>同一动作的不同拍只改变亮面和余势的份量，不改变碰撞体。</summary>
    /// <param name="stage">当前作用段。</param>
    private float Accent(int stage) => maneuver switch
    {
        KnightManeuver.Guard or KnightManeuver.Withdraw => .82f,
        KnightManeuver.Heavy or KnightManeuver.Skyfall or KnightManeuver.RushStop => 1.44f,
        KnightManeuver.Flurry or KnightManeuver.Split or KnightManeuver.Lift =>
            stage == lastStage ? 1.49f : .89f + .18f * stage,
        KnightManeuver.Charge or KnightManeuver.Advance => 1.22f,
        _ => 1.06f
    };

    /// <summary>主图和局部场共用采样时机。起势只亮兵锋，实际挥出才留下轨迹。</summary>
    /// <param name="action">已推进的动作。</param><param name="hand">握点。</param><param name="tip">锋尖。</param>
    /// <param name="direction">出手方向。</param><param name="time">本招经过秒数。</param><param name="pose">持物变换。</param>
    private void ReadPose(AbilityCast action, Vector3 hand, Vector3 tip, Vector2 direction, float time, Matrix4x4 pose)
    {
        Echo(action,hand,tip,direction,time,pose);
        var body = action.Plan.Body;
        int stage = action.BodyStage;
        lastStage = body.StageCount - 1;
        bool active = action.Phase == AbilityCastPhase.Active;
        if (HasEdge && action.Age < body.ActiveFrom)
        {
            float progress = Mathf.Clamp01(action.Age / Mathf.Max(.01f, body.ActiveFrom));
            Vector2 at = InkPose.Project(Vector3.Lerp(hand, tip, .45f + .55f * progress));
            InkBatch.Add(this, InkPatterns.Gather, new(at, direction, default, time, progress, .66f * Accent(0), (int)castId),
                Metal, 1, true);
        }
        if (HasEdge)
        {
            if (active && ready is { } from && time - from.At < .075f && from.Stage == stage)
                path.Add(from);
            ready = !active && action.Age < body.ActiveFrom
                ? new StrokeSample(hand, tip, direction, time, stage, default, default) : null;
        }
        if (active || action.Age >= body.ReleaseAt && (maneuver is KnightManeuver.Ground or KnightManeuver.Skyfall ||
            weapon == "shield" && maneuver is KnightManeuver.Cover or KnightManeuver.Counter or KnightManeuver.Bash ||
            weapon == "axe" && maneuver == KnightManeuver.Pull))
            SampleWeapon(hand, tip, direction, time, stage, pose, active);
        else previousGroundSample = null;
    }

    /// <summary>分段连出真实刃路。刃向与路径重合时使用直进笔画，避免投影成一条细线。</summary>
    /// <param name="time">本招经过秒数。</param><param name="linger">余形寿命。</param>
    private void DrawEdge(float time, float linger)
    {
        if (path.Count == 0) return;
        Vector2 previous = default, priorAxis = default;
        int priorStage = -1;
        for (int i = 0; i < path.Count; i++)
        {
            var sample = path[i];
            Vector2 tip = InkPose.Project(sample.Tip);
            Vector2 axis = (tip - InkPose.Project(sample.Hand)).normalized;
            if (axis == default) axis = sample.Forward.normalized;
            if (axis == default) continue;
            float fade = Mathf.Clamp01((time - sample.At) / linger);
            float weight = Accent(sample.Stage);
            Vector2 step = tip - previous;
            int seed = (int)castId + sample.Stage * 17;
            if (i > 0 && priorStage == sample.Stage && step.sqrMagnitude > .0006f)
            {
                bool swing = Mathf.Abs(Vector2.Dot(axis, step.normalized)) < .91f &&
                    (maneuver is KnightManeuver.Sweep or KnightManeuver.Heavy or KnightManeuver.CloseSweep or KnightManeuver.CheckAdvance ||
                     maneuver == KnightManeuver.Lift && sample.Stage == 0 ||
                     weapon == "sword" && maneuver is KnightManeuver.Split or KnightManeuver.Flurry or KnightManeuver.Turn);
                if (swing)
                    InkBatch.Add(this, InkPatterns.EdgeSweep, new(previous, step, priorAxis, time, fade, weight, seed, axis), Metal, 1, false);
                else
                    InkBatch.Add(this, InkPatterns.EdgeWake, new(previous, step, Vector2.Perpendicular(step.normalized),
                        time, fade, weight, seed), Metal, 1, false);
            }
            if (i == path.Count - 1 || sample.Stage != path[i + 1].Stage)
                InkBatch.Add(this, InkPatterns.Edge, new(tip, axis, Vector2.Perpendicular(axis), time, fade, weight, seed), Metal, 1.7f, false);
            previous = tip;
            priorAxis = axis;
            priorStage = sample.Stage;
        }
    }

    /// <summary>实伤、挡实和破甲各按接触回执作画，碎光可以随人群密度裁减。</summary>
    /// <param name="point">实际触点。</param><param name="forward">出手方向。</param><param name="age">接触后秒数。</param>
    /// <param name="stage">作用段。</param><param name="guard">发生拦截。</param><param name="armor">发生破甲。</param>
    private void DrawEdgeContact(Vector3 point, Vector2 forward, float age, int stage, bool guard, bool armor)
    {
        Vector2 axis = forward.normalized;
        if (axis == default || age < 0) return;
        if (maneuver == KnightManeuver.Lift && stage == 0) axis = (axis * .28f + Vector2.up).normalized;
        var pose = new InkPose(InkPose.Project(point), axis, Vector2.Perpendicular(axis), age,
            Mathf.Clamp01(age / .26f), Accent(stage), (int)castId + stage);
        Pigment flash = armor || guard ? Pigment.Bronze : Metal;
        InkBatch.Add(this, guard ? InkPatterns.Deflect : InkPatterns.Cut, pose, flash, 1.5f, false);
        InkBatch.Add(this, InkPatterns.Sparks, pose, flash, 1.5f, true);
    }
}
