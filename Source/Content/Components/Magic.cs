using Cultiway.Abstract;
using Cultiway.Core.Libraries;
using Friflo.Json.Fliox;

namespace Cultiway.Content.Components;

public struct Magic : ICultisysComponent
{
    public int   level;
    public float spirit;
    /// <summary>当前等级的修习经历。</summary>
    public Practice practice;
    /// <summary>所属职业组织的个人记录。</summary>
    public Fellowship school;
    /// <summary>个人核心模型的法术族和见效次数。</summary>
    public string core;
    public long mastery;

    /// <summary>仅在实际研究、合招或研读后分配。随现有修炼存档保存。</summary>
    public Lineage research;

    [Ignore]
    public BaseCultisysAsset Asset => Cultisyses.Magic;
    [Ignore]
    public int CurrLevel
    {
        get => level;
        set => level = value;
    }
}
