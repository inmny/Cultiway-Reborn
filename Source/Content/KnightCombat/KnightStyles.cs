using Cultiway.Abstract;
using Cultiway.Content.Libraries;

namespace Cultiway.Content.KnightCombat;

/// <summary>注册骑士首批流派资产。</summary>
[Dependency(typeof(Cultisyses))]
public sealed class KnightStyles : ExtendLibrary<KnightStyleAsset, KnightStyles>
{
    /// <summary>训练时按相同顺序检查各流派，无需反复分配候选。</summary>
    internal static KnightStyleAsset[] TrainingStyles { get; private set; }

    public static KnightStyleAsset Guardian { get; private set; }

    public static KnightStyleAsset Lancer { get; private set; }

    public static KnightStyleAsset Duelist { get; private set; }

    /// <summary>使用实际铁盾的流派。</summary>
    public static KnightStyleAsset ShieldBearer { get; private set; }

    /// <summary>使用实际原版弓的流派。</summary>
    public static KnightStyleAsset Bowman { get; private set; }

    protected override bool AutoRegisterAssets() => true;
    protected override string Prefix() => "Cultiway.KnightStyle";

    protected override void OnInit()
    {
        Configure(
            Guardian,
            "Cultiway.KnightStyle.Guardian",
            "Cultiway.KnightStyle.Guardian.Description",
            0,
            new[] { "axe", "hammer" });
        Configure(
            Lancer,
            "Cultiway.KnightStyle.Lancer",
            "Cultiway.KnightStyle.Lancer.Description",
            1,
            new[] { "spear" });
        Configure(
            Duelist,
            "Cultiway.KnightStyle.Duelist",
            "Cultiway.KnightStyle.Duelist.Description",
            2,
            new[] { "sword" });
        Configure(ShieldBearer, ShieldBearer.id, ShieldBearer.id + ".Description", 3, ["shield"]);
        Configure(Bowman, Bowman.id, Bowman.id + ".Description", 4, ["bow"]);
        TrainingStyles = [Guardian, Lancer, Duelist, ShieldBearer, Bowman];
    }

    private static void Configure(
        KnightStyleAsset style,
        string nameKey,
        string descriptionKey,
        int sortOrder,
        string[] weaponGroups)
    {
        style.NameKey = nameKey;
        style.DescriptionKey = descriptionKey;
        style.IconPath = "cultiway/icons/iconKnight";
        style.SortOrder = sortOrder;
        style.MinimumKnightLevel = 0;
        style.WeaponGroups = weaponGroups;
    }
}
