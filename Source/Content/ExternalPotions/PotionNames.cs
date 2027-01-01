using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>魔药只在显示时按人物种族取别名。特性、配方和存档仍共用原编号。</summary>
internal static class PotionNames
{
    /// <summary>东人和鬼族使用中式译名。没有对应译名或人物时沿用通用文本。</summary>
    /// <param name="actor">名称所指的人物，世界公共条目可传空。</param>
    /// <param name="key">魔药文本中去掉公共前缀的部分。</param>
    internal static string Text(Actor actor, string key)
    {
        const string prefix = "Cultiway.Potion.";
        var species = actor?.asset;
        if (species != null && (species == Actors.EasternHuman || species == Actors.Gui))
        {
            string eastern = prefix + "Eastern." + key;
            if (LMTools.Has(eastern)) return LocalizedTextManager.getText(eastern);
        }
        return LocalizedTextManager.getText(prefix + key);
    }
}
