using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让搭索沿用引风步的站姿和整段地面阻碍判定。</summary>
internal sealed partial class WindStepCast
{
    /// <summary>核对人物是否能从原版地面主动迈步。</summary>
    /// <param name="actor">本次施术者。</param>
    internal static bool CanStartGroundStep(Actor actor) => CanStand(actor);

    /// <summary>核对直线经过的每格地面、模型和实际屏障。</summary>
    /// <param name="actor">本次施术者。</param>
    /// <param name="map">施放所属的原版地图。</param>
    /// <param name="from">人物目前的真实脚点。</param>
    /// <param name="to">准备迈到的点选坐标。</param>
    /// <param name="scope">可选的任务地面许可。</param>
    /// <param name="abilityId">查询地面许可使用的法术编号。</param>
    internal static bool GroundStepPathIsOpen(Actor actor, MapBox map, Vector2 from, Vector2 to,
        ConstructionWorldScope scope, string abilityId) => PathIsOpen(actor, map, from, to, scope, abilityId);
}
