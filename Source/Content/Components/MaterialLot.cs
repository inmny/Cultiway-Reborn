using System;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>随实物保存的可转移结构。磨成粉后保留亲和，失去依赖连续结构的用途。</summary>
[Flags]
public enum MaterialStructure
{
    None = 0, Grain = 1, ThunderVein = 2, Fibre = 4, Living = 8, Writable = 16, Mineral = 32, Thread = 64
}

/// <summary>同一来源的份量按百分份结算。每份加工产物拥有独立身份。</summary>
public struct MaterialLot : IComponent
{
    /// <summary>来源世界和个体。旧材料只记可以确认的资料。</summary>
    public string Origin;
    /// <summary>本批与上道工序批号。</summary>
    public string Batch, Parent;
    /// <summary>实际器官或采收部位。</summary>
    public string Part;
    /// <summary>当前工序形态。</summary>
    public string Form;
    /// <summary>剩余份量和本次工序损耗。</summary>
    public int Units, Loss;
    /// <summary>可保留的物理结构。</summary>
    public MaterialStructure Structure;
    /// <summary>导灵与活性均为单位材料的相对值。</summary>
    public float Conduction, Activity;
}

/// <summary>定型时保存的材料明细。仅保存直接来源，转手和存读无需再查原料实体。</summary>
public struct CraftIngredients : IComponent
{
    /// <summary>按实际投入顺序保存份额。</summary>
    public MaterialLot[] Inputs;
}
