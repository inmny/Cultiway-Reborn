using System.Text;
using Cultiway.Abstract;
using Cultiway.Content.Components;
using Cultiway.Patch;
using NeoModLoader.General.Game.extensions;
using strings;

namespace Cultiway.Content;

// 虽然没有这么拼的，但是方便
public class BaseStatses : ExtendLibrary<BaseStatAsset, BaseStatses>
{
    [AssetId(nameof(MaxWakan))]public static BaseStatAsset MaxWakan { get; private set; }
    [AssetId(nameof(WakanRegen))] public static BaseStatAsset WakanRegen { get; private set; }
    [AssetId(nameof(MaxSpirit))] public static BaseStatAsset MaxSpirit { get; private set; }
    /// <summary>单位每月自然恢复的 mana。</summary>
    [AssetId(nameof(ManaRegen))] public static BaseStatAsset ManaRegen { get; private set; }
    /// <summary>单位每月自然恢复的精神力。</summary>
    [AssetId(nameof(SpiritRegen))] public static BaseStatAsset SpiritRegen { get; private set; }
    /// <summary>骑士的斗气上限（突破资源）。</summary>
    [AssetId(nameof(MaxVigor))] public static BaseStatAsset MaxVigor { get; private set; }
    /// <summary>妖兽的妖力上限。</summary>
    [AssetId(nameof(MaxYaoPower))] public static BaseStatAsset MaxYaoPower { get; private set; }
    /// <summary>妖兽每月自然恢复的妖力。</summary>
    [AssetId(nameof(YaoPowerRegen))] public static BaseStatAsset YaoPowerRegen { get; private set; }
    /// <summary>骑士的闪避几率（自定义 stat；WorldBox 无原生闪避数值）。</summary>
    [AssetId(nameof(KnightEvasion))] public static BaseStatAsset KnightEvasion { get; private set; }
    /// <summary>单位抵消外力与攻击击退效果的内部抗性。</summary>
    [AssetId(S.knockback_reduction)] public static BaseStatAsset KnockbackReduction { get; private set; }
    /// <summary>凝神构造对主动吐纳每次吸收量的加成。</summary>
    [AssetId(nameof(MeditationFocus))] public static BaseStatAsset MeditationFocus { get; private set; }
    /// <summary>装备、功法和长期状态提供的额外韧性。</summary>
    [AssetId(nameof(Poise))] public static BaseStatAsset Poise { get; private set; }
    /// <summary>每世界秒额外恢复的韧性。</summary>
    [AssetId(nameof(PoiseRecovery))] public static BaseStatAsset PoiseRecovery { get; private set; }
    /// <summary>护体状态提供的暂时抗打断能力。</summary>
    [AssetId(nameof(Stability))] public static BaseStatAsset Stability { get; private set; }
    private static StringBuilder all_stats_ids = new();
    internal static string AllStatsIds => all_stats_ids.ToString();
    protected override bool AutoRegisterAssets() => true;
    protected override void OnInit()
    {
        Stability.hidden = Poise.hidden = PoiseRecovery.hidden = true;
        Stability.translation_key = Stability.id;
        Poise.translation_key = Poise.id;
        PoiseRecovery.translation_key = PoiseRecovery.id;
        MeditationFocus.hidden = true;
        MeditationFocus.translation_key = MeditationFocus.id;
        KnockbackReduction.hidden = true;
        KnockbackReduction.translation_key = KnockbackReduction.id;

        PatchWindowCreatureInfo.RegisterInfoDisplay((ae, sb) =>
        {
            if (!ae.HasCultisys<Xian>()) return;
            var wakan = ae.GetCultisys<Xian>().wakan;
            sb.AppendLine($"灵气: {wakan} / {ae.Base.stats[MaxWakan.id]}");
        });
        
        AssetManager.base_stats_library.ForEach<BaseStatAsset, BaseStatsLibrary>(asset =>
        {
            if (all_stats_ids.Length > 0)
            {
                all_stats_ids.Append(',');
            }

            all_stats_ids.Append('”');
            all_stats_ids.Append(asset.id);
            all_stats_ids.Append('”');
        });
    }
}
