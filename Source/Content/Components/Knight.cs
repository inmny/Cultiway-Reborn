using Cultiway.Abstract;
using Cultiway.Core.Libraries;
using Friflo.Json.Fliox;

namespace Cultiway.Content.Components;

/// <summary>骑士体系组件。level 为骑士等级(0-9)，vigor 为突破资源「斗气」。</summary>
public struct Knight : ICultisysComponent
{
    public int   level;
    public float vigor;

    /// <summary>当前等级的修习经历。</summary>
    public Practice practice;
    /// <summary>所属职业组织的个人记录。</summary>
    public Fellowship school;
    /// <summary>立誓对象、履行与重立进度。</summary>
    public Commitment oath;
    /// <summary>从战技和授业中形成的呼吸习惯。</summary>
    public Breathing breath;
    /// <summary>代表招式的稳定编号与近期实战的支持程度。</summary>
    public string signature;
    public int confidence;

    /// <summary>仅在实际研究、合招或研读后分配。随现有修炼存档保存。</summary>
    public Lineage training;

    [Ignore]
    public BaseCultisysAsset Asset => Cultisyses.Knight;

    [Ignore]
    public int CurrLevel
    {
        get => level;
        set => level = value;
    }
}
