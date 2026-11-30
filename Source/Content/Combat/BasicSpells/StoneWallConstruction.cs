using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ConstructedAbilityService
{
    /// <summary>按已支付的岩垒入口建立实体墙并取回本段编号，以匹配实际交锋。</summary>
    /// <param name="source">实际施术人。</param>
    /// <param name="definition">本阵位的实体墙资料。</param>
    /// <param name="target">实际墙心和地图许可。</param>
    /// <param name="resistance">墙的真实拦截容量。</param>
    /// <param name="normal">墙的正面朝向。</param>
    /// <param name="id">已经受理的构造编号。</param>
    internal static bool StartTrackedStoneWall(Actor source, AbilityDefinition definition, in ActiveAbilityTarget target,
        GetHitEvent resistance, Vector2 normal, out long id) =>
        Start(source.GetExtend(), ValidateDefinition(definition, cache: false), target, target.RuntimeData.Origin,
            out id, prepaid: true, sourceDamage: resistance, sourceDirection: normal, selectionAlreadyChecked: true);

    /// <summary>由真实撞点的世界高度换算出离地高度。</summary>
    /// <param name="point">确认的撞墙位置。</param>
    internal static Vector3 StoneWallContactHeight(Vector3 point)
    {
        point.z -= simulation?.terrain?.Sample(point.x, point.y) ?? 0f;
        return point;
    }
}
