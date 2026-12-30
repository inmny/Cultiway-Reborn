using System;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>随实物保存的可转移结构。磨成粉后保留亲和，失去依赖连续结构的用途。</summary>
[Flags]
public enum MaterialStructure
{
    None = 0, Grain = 1, ThunderVein = 2, Fibre = 4, Living = 8, Writable = 16, Mineral = 32, Thread = 64, Plume = 128,
    CrystalLattice = 256, MoonSilk = 512, Metal = 1024, Cold = 2048, Heat = 4096,
    Charged = 8192, Absorbent = 16384, Cloth = 32768, Carved = 65536, Harness = 131072, Barding = 262144, Reins = 524288, Rack = 1048576
}

/// <summary>同一来源的份量按百分份结算。每份加工产物拥有独立身份。</summary>
public struct MaterialLot : IComponent
{
    /// <summary>来源世界和个体。旧材料只记可以确认的资料。</summary>
    public string Origin;
    /// <summary>本批与上道工序批号。</summary>
    public string Batch, Parent;
    /// <summary>名匠终验留下的炉印。重新加工后不再当作原样。</summary>
    [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
    public long MakerSeal;
    /// <summary>实际器官或采收部位。</summary>
    public string Part;
    /// <summary>离开母体时的构造与取材部位。加工改变当前形态，保留原料特征。</summary>
    public int NaturalCode;
    /// <summary>传粉成功的谱系代数，最多四代。</summary>
    [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
    public int Strain;
    /// <summary>仅农圃卖入本城的整批可由当地店家按价取用。</summary>
    [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
    public long ConsignedCity;
    public bool NaturalSide;
    /// <summary>当前工序形态。</summary>
    public string Form;
    /// <summary>上一步实做工序的输入形态与部位。旧批次未记载时不猜前序。</summary>
    public string Procedure, PreviousForm, PreviousPart;
    /// <summary>剩余份量和本次工序损耗。</summary>
    public int Units, Loss;
    /// <summary>可拆式旗杆与旗面使用后保留的磨损。</summary>
    public int FittingWear;
    /// <summary>实际表达的生长等级。精炼和粉碎分别减少或增加杂质。</summary>
    public int Rank;
    public float Impurity;

    public readonly bool Supports(MaterialStructure required, int units = 1) =>
        Units >= units && (Structure & required) == required;

    public readonly bool Conductive => Conduction >= .5f && Units >= 20;
    public readonly bool IsInk => Units > 0 && (Form is "Powder" or "Pigment" && Conduction >= .5f ||
        Form is "Extract" or "Refined" && Activity >= .5f);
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
