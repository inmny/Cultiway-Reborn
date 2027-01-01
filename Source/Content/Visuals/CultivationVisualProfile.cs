using System.Collections.Generic;
using Cultiway.Core.Libraries;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>每套修炼体系可选自己的形状与颜色，常驻画面和短演出共用这些材料。</summary>
internal sealed class CultivationVisualProfile
{
    /// <summary>同一套播放流程中使用的不同画法。</summary>
    internal enum Form { Neutral, Xian, Magic, Knight, Yao }

    /// <summary>拱形星环、铆接铜盾、兽纹和爪痕可以在地图上直接辨认。</summary>
    internal static readonly PixelImage Rune = CultivationInk.Ink(
        "....3....", "...434...", "..32.23..", ".32.4.23.", "43.434.34",
        ".32.4.23.", "..32.23..", "...434...", "....3....");
    /// <summary>骑士盾徽的金属暗缘和中脊。</summary>
    internal static readonly PixelImage Shield = CultivationInk.Ink(
        ".2334332.", "234444332", "232342322", "232342322", "233343322",
        ".2344332.", ".1234321.", "..12321..", "...121...");
    /// <summary>妖修的兽面纹样，用于启灵与妖躯之前的常驻标记。</summary>
    internal static readonly PixelImage Beast = CultivationInk.Ink(
        "23.....32", "243...342", ".3433343.", ".3443443.", ".3233323.",
        "..23332..", "..34343..", "...232...", "....2....");
    /// <summary>同一爪印有三道错开的暗槽。</summary>
    internal static readonly PixelImage Claw = CultivationInk.Ink(
        "..4..4..4", ".43.43.43", ".32.32.32", "431431431", "32.32.32.", "1..1..1..");

    /// <summary>后续登记的体系自动得到通用的玉色印记。</summary>
    private static readonly CultivationVisualProfile Default = new(Form.Neutral, CultivationInk.Star,
        new Color(.65f, .94f, .84f), new Color(.97f, .94f, .71f));
    /// <summary>已制作专属画面的体系用自己的稳定编号选画法。</summary>
    private static readonly Dictionary<string, CultivationVisualProfile> Profiles = new()
    {
        [nameof(Cultisyses.Xian)] = new(Form.Xian, CultivationInk.Star,
            new Color(.60f, 1f, .88f), new Color(.66f, .96f, 1f)),
        [nameof(Cultisyses.Magic)] = new(Form.Magic, Rune,
            new Color(.66f, .61f, 1f), new Color(.51f, .92f, 1f)),
        [nameof(Cultisyses.Knight)] = new(Form.Knight, Shield,
            new Color(1f, .63f, .26f), new Color(1f, .87f, .54f)),
        [nameof(Cultisyses.Yao)] = new(Form.Yao, Beast,
            new Color(.61f, 1f, .58f), new Color(.96f, .43f, .47f))
    };

    /// <summary>体系的主色、反光和常驻纹样。</summary>
    internal readonly Color Primary, Highlight;
    /// <summary>体系常驻的标记。</summary>
    internal readonly PixelImage Emblem;
    /// <summary>动画对应的轮廓及运动。</summary>
    internal readonly Form Drawing;
    /// <summary>常驻画面按五档缓存，避免在每帧重新构造。</summary>
    private readonly RealmVisualDefinition[] stages = new RealmVisualDefinition[5];

    /// <summary>保存体系画风，并按从入门到高境界预备常驻画面。</summary>
    internal CultivationVisualProfile(Form form, PixelImage emblem, Color primary, Color highlight)
    {
        Drawing = form;
        Emblem = emblem;
        Primary = primary;
        Highlight = highlight;
        for (int i = 0; i < stages.Length; i++)
            stages[i] = new RealmVisualDefinition(i, primary, .21f + .063f * i, .33f + .07f * i,
                .98f + .20f * i, 4 + 2 * i, .46f + .09f * i, .04f + .02f * i);
    }

    /// <summary>外来身份也沿用原有五档光影，不创建虚构的修炼体系。</summary>
    /// <param name="tier">从初现到完整的五档。</param>
    internal RealmVisualDefinition Stage(int tier) => stages[Mathf.Clamp(tier, 0, stages.Length - 1)];

    /// <summary>已登记的修炼体系用固定画风，新增体系立即拥有共用画面。</summary>
    internal static CultivationVisualProfile For(BaseCultisysAsset system) =>
        Profiles.TryGetValue(system.id, out var profile) ? profile : Default;

    /// <summary>把体系自己的等级范围换成五档画面强度。仙道使用现已开放的五个境界。</summary>
    internal static int Tier(BaseCultisysAsset system, int level)
    {
        if (system == Cultisyses.Xian) return Mathf.Clamp(level, 0, 4);
        return Mathf.Clamp(Mathf.RoundToInt(level * 4f / Mathf.Max(1, system.LevelNumber - 1)), 0, 4);
    }

    /// <summary>仙道读取已有的逐境界配置，其他体系从自己的颜色和阶段取画稿。</summary>
    internal RealmVisualDefinition Realm(BaseCultisysAsset system, int level) =>
        (Drawing == Form.Xian ? RealmVisualManager.Instance.GetDefinitionForLevel(level) : null)
        ?? stages[Tier(system, level)];

    /// <summary>妖丹颜色跟随已结成的真实妖丹方向。</summary>
    internal static Color YaoCoreColor(string pattern) => pattern switch
    {
        "yao.core.water" => new Color(.52f, .91f, 1f),
        "yao.core.poison" => new Color(.73f, 1f, .44f),
        "yao.core.fire" => new Color(1f, .56f, .33f),
        "yao.core.earth" => new Color(.94f, .76f, .51f),
        _ => new Color(.77f, 1f, .68f)
    };
}
