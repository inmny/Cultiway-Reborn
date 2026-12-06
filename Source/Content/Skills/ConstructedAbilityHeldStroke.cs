using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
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
        out bool released, out bool active, out int stage, string mark = "tip")
    {
        hand = tip = default;
        forward = default;
        released = active = false;
        stage = -1;
        foreach (RunningCast running in casts)
        {
            if (running.Id != castId || !running.BodyControlled || running.Body?.Weapon == null ||
                running.Cast.BodyPose is not { } pose || running.Cast.Plan.Body.WeaponForm is not { } form) continue;
            var body = running.Cast.Plan.Body;
            foreach (var anchor in FormResources.Load(form).Anchors)
            {
                if (anchor.Id != mark) continue;
                tip = body.HeldWeaponMatrix(in pose).MultiplyPoint3x4(anchor.Transform.GetColumn(3));
                hand = pose.Hand;
                tip.z -= simulation.terrain?.Sample(tip.x, tip.y) ?? 0f;
                hand.z -= simulation.terrain?.Sample(hand.x, hand.y) ?? 0f;
                forward = running.Direction;
                released = running.Cast.Age >= body.ReleaseAt;
                active = running.Cast.Phase == AbilityCastPhase.Active;
                stage = running.Cast.BodyStage;
                return true;
            }
            break;
        }
        return false;
    }
}
