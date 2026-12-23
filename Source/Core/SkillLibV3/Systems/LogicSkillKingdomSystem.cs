using System.Collections.Generic;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.Components;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Core.SkillLibV3.Systems;

/// <summary>在轨迹、范围效果和碰撞处理前修正已解散的攻击阵营。</summary>
internal sealed class LogicSkillKingdomSystem : QuerySystem<SkillContext, SkillEntity>
{
    /// <summary>遍历结束后再回收失去归属的技能，避免遍历期间修改实体结构。</summary>
    private readonly List<Entity> expired = new();

    /// <summary>只检查正在运行的技能。</summary>
    public LogicSkillKingdomSystem()
    {
        Filter.WithoutAnyTags(Tags.Get<TagPrefab, TagInactive, TagRecycle>());
    }

    /// <summary>保留有效的阵营快照，失效时重新绑定或走正常消散流程。</summary>
    protected override void OnUpdate()
    {
        expired.Clear();
        Query.ForEachEntity((ref SkillContext context, ref SkillEntity _, Entity entity) =>
        {
            if ((context.AttackKingdom ?? context.SourceKingdom) is not { asset: null }) return;
            if (context.TryResolveAttackKingdom(out var kingdom))
            {
                context.AttackKingdom = kingdom;
                return;
            }
            if (entity.TryGetComponent(out SkillAnimationLifecycleState state) &&
                state.Phase == SkillAnimationPhase.Dissipation) return;
            expired.Add(entity);
        });
        foreach (var entity in expired)
            entity.AddTag<TagRecycle>();
    }
}
