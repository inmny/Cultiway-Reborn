using Friflo.Engine.ECS;
using Friflo.Json.Fliox;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills.Shared.Visuals;

namespace Cultiway.Core.Skills.Shared.Components;
/// <summary>
/// 技能实体，在地图上出现的技能单体
/// </summary>
public struct SkillEntity : IComponent
{
    public SkillEntityAsset Asset;
    public Entity SkillContainer;
    public SkillVfxElementAsset VfxElement;
    /// <summary>从所属技能容器复制的运行时语义调色板。</summary>
    [Ignore]
    public SemanticColorPalette ColorPalette;
}
