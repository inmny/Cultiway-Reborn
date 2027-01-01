using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>天地诸法本有完整的阵位与接续。在同一张成品登记上增补开合的法相。</summary>
    private static void ElementCrests()
    {
        // 六脉的主线沿用与各卷相同的成品登记，架势跟随阵位和起手。
        Illustrate("sword",B.AncestorScabbard,P.Steel);
        Illustrate("body",B.AncestorYoke,P.Rock);
        Illustrate("strings",B.AncestorStrings,P.Glass);
        Illustrate("stones",B.AncestorRulers,P.Jade);
        Illustrate("crimson",B.AncestorSluice,new("#261420","#692134","#a52337","#fc533d","#fff7bb","#fb8564"));
        Illustrate("maw",B.AncestorEclipse,P.Moon);
        Illustrate(M.Metal,B.SwordVault,P.Bronze);
        Illustrate(M.Wood,B.Banyan,new("#1e2731","#194935","#438051","#9fd964","#fcffbb","#c3dc80"));
        Illustrate(M.Water,B.SkyTorrent,P.Glass);
        Illustrate(M.Fire,B.FireKite,P.Flame);
        Illustrate(M.Earth,B.MountainThrone,P.Rock);
        Illustrate(M.Lightning,B.DrumsAbove,P.Arc);
        Illustrate(M.Wind,B.HeavenFunnel,P.Spirit);
        Illustrate(M.Ice,B.PalaceOfWinter,P.Glass);
        Illustrate(M.Poison,B.PestilentCourt,new("#271933","#442954","#824680","#d085b6","#fff7d3","#c5f06a"));
        Illustrate(M.Yin,B.LunarLodge,new("#121b38","#282446","#484377","#817ed9","#dcfaff","#bea2ec"));
        Illustrate(M.Yang,B.SolarRegent,P.Bronze);
        Illustrate(M.Space,B.PalaceCorridor,P.Steel);
        Illustrate(M.Time,B.RiverOfYears,P.Jade);
        Illustrate(M.Chaos,B.FirstDivision,P.Steel);
    }
}
