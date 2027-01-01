using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Const;
using static Cultiway.Content.Visuals.PixelFx.InkPatterns;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.ExternalPotions;

/// <summary>六途径只在此处选画稿。画面取当前持有者和锁定区，不把城仓、未服成品或称号当作已掌权。</summary>
internal static class PotionAspects
{
    /// <summary>与途径枚举同序。主相与佩物使用相同的画材。</summary>
    private static readonly AspectStyle[] styles =
    [
        Style("生命", T.Bud, Pigment.WildBough, Grove, T.GreenRod, Regalia.Vines),
        Style("野兽", T.Paw, Pigment.Bronze, Predator, T.WildCrown, Regalia.Horns),
        Style("灾祸", T.Pinion, Pigment.Arc, StormBird, T.ThunderKeep, Regalia.Storm),
        Style("恶魔", T.BloodPetal, ContactInk.Blood, Horned, T.RiverCup, Regalia.Bloodstream),
        Style("混沌", T.Iris, Pigment.Moon, DeepEye, T.VoidShell, Regalia.Abyss),
        Style("奇迹", T.TimeSand, Pigment.Spirit, HourWorm, T.SandTree, Regalia.Clock)
    ];

    /// <summary>同一件权柄作为主印和配对副印时，轮廓、用色与动作都取自同一行资料。</summary>
    private static AspectStyle Style(string name, global::PixelFx.PixelImage sign, Pigment color, InkPattern body,
        global::PixelFx.PixelImage relic, Regalia motion) =>
        new(name, sign, color, MantleOf(body, relic, motion), Carry(relic, motion));

    /// <summary>只冻结进度、位阶、主从形和隐匿期限。没有序列的权柄生物只显实物，不占神位。</summary>
    /// <param name="actor">当前世界实际显示的人物。</param>
    internal static AspectView Read(Actor actor)
    {
        if (!GeneralSettings.EnableSkillSystems || PotionWorld.Get(actor) is not { } p) return default;
        double now = PotionWorld.TimeOf(actor);
        bool hidden = p.HiddenUntil > now || p.Mask > 0 && p.FormUntil > now;
        var seal = p.Pillar ? SealStage.Paired : p.Divine ? SealStage.Throne :
            p.BoundAuthority ? SealStage.Bound : p.Attuning ? SealStage.Binding :
            p.Active || PotionWorld.Book.Held(actor.id, p.Path, 0, false) != null ? SealStage.Held : SealStage.None;
        int step = p.AuthorityOnly ? 0 : 9 - p.Rank;
        int rite = p.Active ? 100 * p.DisplayProgress / p.Goal : -1;
        bool crowned = p.Rank == 1 && PotionTitle.Read(actor.id, p).Honor == PotionHonor.AngelKing;
        var state = new AspectState(step, p.Digestion, seal, p.AuthorityProgress, rite, crowned, hidden, p.AuthorityOnly);
        return new AspectView(styles[(int)p.Path], state, p.Pillar ? styles[(int)p.Partner] : null);
    }
}
