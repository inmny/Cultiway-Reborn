using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ConstructedAbilityService
{
    /// <summary>将真实接触世界高度转换成原版俯视用的离地高度。</summary>
    internal static Vector3 RelativeContact(Vector3 point)
    {
        point.z -= simulation.terrain?.Sample(point.x, point.y) ?? 0f;
        return point;
    }

    /// <summary>从已经确认的姿态读取持物刀尖及握点，画面与碰撞使用同一件器物。</summary>
    /// <param name="castId">已经受理的施放。</param>
    /// <param name="hand">实际握点的地图位置及离地高度。</param>
    /// <param name="tip">实际锋尖的地图位置及离地高度。</param>
    /// <param name="forward">锁定的地图来向。</param>
    /// <param name="released">本招已经出手。</param>
    /// <param name="active">实际处于这一拍的作用窗口。</param>
    /// <param name="stage">当前作用段编号。</param>
    /// <param name="mark">要读取的兵器挂点。</param>
    internal static bool TryReadHeldStroke(long castId, out Vector3 hand, out Vector3 tip, out Vector2 forward,
        out bool released, out bool active, out int stage, string mark = null) =>
        TryReadHeldStrokePose(castId, out hand, out tip, out forward, out released, out active, out stage, out _, mark);

    /// <summary>同时交回器物本拍的变换，供画法在实际握持角度下找边缘。</summary>
    internal static bool TryReadHeldStrokePose(long castId, out Vector3 hand, out Vector3 tip, out Vector2 forward,
        out bool released, out bool active, out int stage, out Matrix4x4 weaponPose, string mark = null)
    {
        hand = tip = default;
        forward = default;
        weaponPose = default;
        released = active = false;
        stage = -1;
        foreach (RunningCast running in casts)
        {
            if (running.Id != castId || !running.BodyControlled || running.Body?.Weapon == null ||
                running.Cast.BodyPose is not { } pose || running.Cast.Plan.Body.WeaponForm == null) continue;
            var body = running.Cast.Plan.Body;
            Matrix4x4 matrix = body.HeldWeaponMatrix(pose);
            stage = running.Cast.BodyStage;
            if ((mark == null ? running.Body.StrokePoint(matrix, pose.Hand, running.Cast.Age) : running.Body.WeaponAnchorAt(matrix, mark)) is { } anchor)
            {
                tip = anchor;
                hand = pose.Hand;
                tip.z -= simulation.terrain?.Sample(tip.x, tip.y) ?? 0f;
                hand.z -= simulation.terrain?.Sample(hand.x, hand.y) ?? 0f;
                forward = running.Direction;
                released = running.Cast.Age >= body.ReleaseAt;
                active = running.Cast.Phase == AbilityCastPhase.Active;
                weaponPose = matrix;
                return true;
            }
            break;
        }
        return false;
    }
}
