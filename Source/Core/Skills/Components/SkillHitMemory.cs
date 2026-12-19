using System.Collections.Generic;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills.Components;

/// <summary>
/// 记录一个法术实体已经命中的对象，供单次挥砍等不可重复命中的轨迹使用。
/// </summary>
public struct SkillHitMemory : IComponent
{
    public HashSet<long> TargetIds;
    public Dictionary<long, float> NextHitTimes;

    /// <summary>原版人物和建筑可有相同编号，跨形体共用同一去重键。</summary>
    internal static long Key(BaseSimObject target) => unchecked((target.getID() << 1) | (target.isActor() ? 0L : 1L));

    public static SkillHitMemory Create()
    {
        return new SkillHitMemory
        {
            TargetIds = new HashSet<long>(),
            NextHitTimes = new Dictionary<long, float>()
        };
    }
}
