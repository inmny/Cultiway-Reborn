using Cultiway.Abstract;
using Cultiway.Core.Language;
using NeoModLoader.General;

namespace Cultiway.Content;
[Dependency(typeof(HistoryGroups))]
public class WorldLogs : ExtendLibrary<WorldLogAsset, WorldLogs>
{
    public static WorldLogAsset LogCultisysLevelup { get; private set; }
    /// <summary>魔药高序列与称号晋升。</summary>
    public static WorldLogAsset LogPotionPromotion { get; private set; }
    /// <summary>生命真神占据血脉后代的身体。</summary>
    public static WorldLogAsset LogPotionRebirth { get; private set; }
    public static WorldLogAsset LogSectFounded { get; private set; }
    /// <summary>化神修士开辟洞天时的宗门事件。</summary>
    public static WorldLogAsset LogSectDomainOpened { get; private set; }
    public static WorldLogAsset LogSectJoined { get; private set; }
    public static WorldLogAsset LogSectPromoted { get; private set; }
    public static WorldLogAsset LogSectSuccession { get; private set; }
    public static WorldLogAsset LogSectLeaderDead { get; private set; }
    public static WorldLogAsset LogSectLeaderKilled { get; private set; }
    public static WorldLogAsset LogSectScriptureContributed { get; private set; }
    public static WorldLogAsset LogSectLecture { get; private set; }
    public static WorldLogAsset LogDemonAscension { get; private set; }
    public static WorldLogAsset LogBalefulWindTribulationStarted { get; private set; }
    public static WorldLogAsset LogBalefulWindTribulationSurvived { get; private set; }
    public static WorldLogAsset LogBalefulWindTribulationFailed { get; private set; }
    public static WorldLogAsset LogYuanyingEscape { get; private set; }
    public static WorldLogAsset LogYuanyingPossessionSuccess { get; private set; }
    public static WorldLogAsset LogYuanyingPossessionFailure { get; private set; }

    // ===== 妖兽玩法日志 =====
    public static WorldLogAsset LogYaoAwakened { get; private set; }
    public static WorldLogAsset LogYaoQuenchedBlood { get; private set; }
    public static WorldLogAsset LogYaoOrganDigested { get; private set; }
    public static WorldLogAsset LogYaoOrganRejected { get; private set; }
    public static WorldLogAsset LogYaoCoreCondensed { get; private set; }
    public static WorldLogAsset LogYaoCoreCracked { get; private set; }
    public static WorldLogAsset LogYaoTribulationStarted { get; private set; }
    public static WorldLogAsset LogYaoTribulationSucceeded { get; private set; }
    public static WorldLogAsset LogYaoTribulationRetreated { get; private set; }
    public static WorldLogAsset LogYaoHumanTransformation { get; private set; }
    public static WorldLogAsset LogYaoAtavism { get; private set; }
    public static WorldLogAsset LogYaoSolidified { get; private set; }
    public static WorldLogAsset LogYaoNirvanaStarted { get; private set; }
    public static WorldLogAsset LogYaoNirvanaReborn { get; private set; }
    public static WorldLogAsset LogYaoTailLife { get; private set; }
    public static WorldLogAsset LogYaoBirthResolved { get; private set; }

    public static WorldLogAsset LogPhenomenon { get; private set; }
    public static WorldLogAsset LogExpedition { get; private set; }
    public static WorldLogAsset LogTeaching { get; private set; }

    private static void SetupNews(WorldLogAsset asset, HistoryGroupAsset group, UnityEngine.Color color)
    {
        asset.group = group.id;
        asset.path_icon = group.icon_path;
        asset.locale_id = "Cultiway.WorldLog.News";
        asset.color = color;
        asset.text_replacer = (WorldLogMessage message, ref string text) =>
        {
            text = Core.Chronicles.Narrator.Phenomenon(message.special1);
            AssetManager.world_log_library.updateText(ref text, message, "$actor$", 2);
            AssetManager.world_log_library.updateText(ref text, message, "$place$", 3);
        };
    }

    protected override bool AutoRegisterAssets() => true;
    protected override void OnInit()
    {
        SetupNews(LogPhenomenon,HistoryGroups.Phenomena,Toolbox.color_log_warning);
        SetupNews(LogExpedition,HistoryGroups.Expeditions,Toolbox.color_log_good);
        SetupNews(LogTeaching,HistoryGroups.Teachings,Toolbox.color_log_neutral);
        LogCultisysLevelup.locale_id = "Cultiway";
        LogCultisysLevelup.path_icon = "cultiway/icons/iconCultivation";
        LogCultisysLevelup.color = Toolbox.color_log_warning;
        LogCultisysLevelup.group = HistoryGroups.Cultivations.id;
        Bind(LogCultisysLevelup, null, "$actor$", "$realm$");

        LogPotionPromotion.locale_id = "Cultiway.WorldLog.PotionPromotion";
        LogPotionPromotion.path_icon = Systems.Render.PotionDropRenderSystem.Flask;
        LogPotionPromotion.color = Toolbox.color_log_good;
        LogPotionPromotion.group = HistoryGroups.Cultivations.id;
        Bind(LogPotionPromotion, "$actor$", "$value$");
        LogPotionRebirth.locale_id = "Cultiway.WorldLog.PotionRebirth";
        LogPotionRebirth.path_icon = Systems.Render.PotionDropRenderSystem.Flask;
        LogPotionRebirth.color = Toolbox.color_log_good;
        LogPotionRebirth.group = HistoryGroups.Cultivations.id;
        Bind(LogPotionRebirth, "$actor$", "$value$");
        SetupSectLog(LogSectFounded, "Cultiway.WorldLog.SectFounded", "cultiway/icons/iconSect", Toolbox.color_log_good);
        SetupSectLog(LogSectDomainOpened, "Cultiway.WorldLog.SectDomainOpened", "cultiway/icons/iconSect",
            Toolbox.color_log_good);
        SetupSectLog(LogSectJoined, "Cultiway.WorldLog.SectJoined", "cultiway/icons/iconMasterApprentice", Toolbox.color_log_good);
        SetupSectLog(LogSectPromoted, "Cultiway.WorldLog.SectPromoted", "ui/icons/iconInterestingPeople", Toolbox.color_log_good);
        SetupSectLog(LogSectSuccession, "Cultiway.WorldLog.SectSuccession", "ui/Icons/iconKings", Toolbox.color_log_warning);
        SetupSectLog(LogSectLeaderDead, "Cultiway.WorldLog.SectLeaderDead", "ui/icons/iconDead", Toolbox.color_log_warning);
        SetupSectLog(LogSectLeaderKilled, "Cultiway.WorldLog.SectLeaderKilled", "ui/icons/actor_traits/iconKingslayer", Toolbox.color_log_warning);
        SetupSectLog(LogSectScriptureContributed, "Cultiway.WorldLog.SectScriptureContributed", "ui/icons/iconBooks", Toolbox.color_log_good);
        SetupSectLog(LogSectLecture, "Cultiway.WorldLog.SectLecture", "cultiway/icons/iconCultivation", Toolbox.color_log_good);

        LogDemonAscension.locale_id = "Cultiway.WorldLog.DemonAscension";
        LogDemonAscension.path_icon = "cultiway/icons/iconCultivation";
        LogDemonAscension.color = Toolbox.color_log_warning;
        LogDemonAscension.group = HistoryGroups.Cultivations.id;
        Bind(LogDemonAscension, "$actor$", "$daemon$");

        SetupCultivationActorLog(LogBalefulWindTribulationStarted,
            "Cultiway.WorldLog.BalefulWindTribulationStarted", Toolbox.color_log_warning);
        SetupCultivationActorLog(LogBalefulWindTribulationSurvived,
            "Cultiway.WorldLog.BalefulWindTribulationSurvived", Toolbox.color_log_good);
        SetupCultivationActorLog(LogBalefulWindTribulationFailed,
            "Cultiway.WorldLog.BalefulWindTribulationFailed", Toolbox.color_log_warning);

        SetupPossessionLog(LogYuanyingEscape, "Cultiway.WorldLog.YuanyingEscape", Toolbox.color_log_warning);
        SetupPossessionLog(LogYuanyingPossessionSuccess, "Cultiway.WorldLog.YuanyingPossessionSuccess",
            Toolbox.color_log_good);
        SetupPossessionLog(LogYuanyingPossessionFailure, "Cultiway.WorldLog.YuanyingPossessionFailure",
            Toolbox.color_log_warning);

        // 妖兽日志：主体 + 结果的固定两段式文本。
        SetupYaoLog(LogYaoAwakened, "Cultiway.WorldLog.YaoAwakened", Toolbox.color_log_good, "cultiway/icons/iconCultivation");
        SetupYaoLog(LogYaoQuenchedBlood, "Cultiway.WorldLog.YaoQuenchedBlood", Toolbox.color_log_good, "cultiway/icons/iconCultivation");
        SetupYaoLog(LogYaoOrganDigested, "Cultiway.WorldLog.YaoOrganDigested", Toolbox.color_log_good, "cultiway/icons/iconCultivation");
        SetupYaoLog(LogYaoOrganRejected, "Cultiway.WorldLog.YaoOrganRejected", Toolbox.color_log_warning, "cultiway/icons/iconCultivation");
        SetupYaoLog(LogYaoCoreCondensed, "Cultiway.WorldLog.YaoCoreCondensed", Toolbox.color_log_good, "cultiway/icons/achievements/nascent_soul_formed");
        SetupYaoLog(LogYaoCoreCracked, "Cultiway.WorldLog.YaoCoreCracked", Toolbox.color_log_warning, "cultiway/icons/achievements/nascent_soul_formed");
        SetupYaoLog(LogYaoTribulationStarted, "Cultiway.WorldLog.YaoTribulationStarted", Toolbox.color_log_warning, "cultiway/icons/element_root/entropy");
        SetupYaoLog(LogYaoTribulationSucceeded, "Cultiway.WorldLog.YaoTribulationSucceeded", Toolbox.color_log_good, "cultiway/icons/element_root/entropy");
        SetupYaoLog(LogYaoTribulationRetreated, "Cultiway.WorldLog.YaoTribulationRetreated", Toolbox.color_log_warning, "cultiway/icons/element_root/entropy");
        SetupYaoLog(LogYaoHumanTransformation, "Cultiway.WorldLog.YaoHumanTransformation", Toolbox.color_log_good, "cultiway/icons/iconCultivation");
        SetupYaoLog(LogYaoAtavism, "Cultiway.WorldLog.YaoAtavism", Toolbox.color_log_good, "cultiway/icons/iconCultivation");
        SetupYaoLog(LogYaoSolidified, "Cultiway.WorldLog.YaoSolidified", Toolbox.color_log_good, "cultiway/icons/iconCultivation");
        SetupYaoLog(LogYaoNirvanaStarted, "Cultiway.WorldLog.YaoNirvanaStarted", Toolbox.color_log_warning, "cultiway/icons/iconCultivation");
        SetupYaoLog(LogYaoNirvanaReborn, "Cultiway.WorldLog.YaoNirvanaReborn", Toolbox.color_log_good, "cultiway/icons/iconCultivation");
        SetupYaoLog(LogYaoTailLife, "Cultiway.WorldLog.YaoTailLife", Toolbox.color_log_good, "cultiway/icons/iconCultivation");
        SetupYaoLog(LogYaoBirthResolved, "Cultiway.WorldLog.YaoBirthResolved", Toolbox.color_log_good, "cultiway/icons/iconCultivation");
    }

    private static void SetupYaoLog(WorldLogAsset asset, string localeId, UnityEngine.Color color, string iconPath)
    {
        asset.locale_id = localeId;
        asset.path_icon = iconPath;
        asset.color = color;
        asset.group = HistoryGroups.Cultivations.id;
        Bind(asset, "$actor$", "$value$");
    }

    private static void SetupCultivationActorLog(WorldLogAsset asset, string localeId, UnityEngine.Color color)
    {
        asset.locale_id = localeId;
        asset.path_icon = "cultiway/icons/element_root/entropy";
        asset.color = color;
        asset.group = HistoryGroups.Cultivations.id;
        Bind(asset, "$actor$");
    }

    private static void SetupPossessionLog(WorldLogAsset asset, string localeId, UnityEngine.Color color)
    {
        asset.locale_id = localeId;
        asset.path_icon = "cultiway/icons/achievements/nascent_soul_formed";
        asset.color = color;
        asset.group = HistoryGroups.Cultivations.id;
        Bind(asset, "$actor$", "$host$");
    }

    private static void SetupSectLog(WorldLogAsset asset, string localeId, string iconPath, UnityEngine.Color color)
    {
        asset.locale_id = localeId;
        asset.path_icon = iconPath;
        asset.color = color;
        asset.group = HistoryGroups.Sects.id;
        Bind(asset, "$sect$", "$actor$", "$value$");
    }

    /// <summary>原版负责颜色和定位。按已登记的角色套用通知短句，旧消息缺少短句时沿用原文。</summary>
    private static void Bind(WorldLogAsset asset, params string[] roles)
    {
        asset.text_replacer = (WorldLogMessage message, ref string text) =>
        {
            string key = asset.locale_id;
            if (roles[0] == null) text = message.special1;
            var brief = Words.Term(key + ".Brief");
            if (brief.Length > 0) text = brief;
            for (int i = 0; i < roles.Length; i++)
                if (roles[i] != null) AssetManager.world_log_library.updateText(ref text, message, roles[i], i + 1);
        };
    }
}
