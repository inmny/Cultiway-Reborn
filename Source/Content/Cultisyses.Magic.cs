using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.Patch;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.api.attributes;
using UnityEngine;

namespace Cultiway.Content;

public partial class Cultisyses
{
    /// <summary>魔法体系资产及其等级、属性和进阶规则入口。</summary>
    public static CultisysAsset<Magic> Magic { get; private set; }

    /// <summary>按魔法师等级缓存能够理解的最高法术环级。</summary>
    private static readonly int[] _maxSpellRingByLevel = new int[MagicSetting.LevelNumber];

    /// <summary>按魔法师等级缓存能够长期掌握的法术数量上限。</summary>
    private static readonly int[] _knownSpellCapacityByLevel = new int[MagicSetting.LevelNumber];

    /// <summary>取得指定魔法等级能够理解的最高法术环级。</summary>
    public static int GetMaxSpellRing(int level) => _maxSpellRingByLevel[level];

    /// <summary>取得指定魔法等级能够长期掌握的法术数量。</summary>
    public static int GetKnownSpellCapacity(int level) => _knownSpellCapacityByLevel[level];

    private void InitMagic()
    {
        Magic = (CultisysAsset<Magic>)Add(new CultisysAsset<Magic>(nameof(Magic), MagicSetting.LevelNumber,
            new Magic(), CreateMagicProgressionProfile()));
        Magic.IconPath = "cultiway/icons/iconMagic";
        ProgressionService.Register(Magic);
        Magic.DisplayDetailProvider = AppendMagicDisplayDetails;
        SetupMagicDisplayStyle();
        LoadStatsForMagic();

        RegisterAcquisitionRule(Magic.id, TryAcquireMagic);

        ActorExtend.RegisterCachedStatsBuilder([Hotfixable](ae, stats) =>
        {
            if (!ae.TryGetComponent(out Magic magic)) return;
            stats.mergeStats(Magic.LevelAccumBaseStats[magic.CurrLevel]);
        });

        ActorExtend.RegisterDefensePowerLevelResolver(MagicDefensePowerLevelResolver);

        PatchWindowCreatureInfo.RegisterInfoDisplay((a, sb) =>
        {
            if (!a.HasCultisys<Magic>()) return;
            ref var magic_info = ref a.GetCultisys<Magic>();
            sb.AppendLine($"{magic_info.Asset.GetName()}: {magic_info.Asset.GetLevelName(magic_info.CurrLevel)}");
            sb.AppendLine($"精神力: {magic_info.spirit} / {a.Base.stats[BaseStatses.MaxSpirit.id]}");
        });
    }

    /// <summary>向通用修炼体系详情追加魔法资源、环位与法术容量。</summary>
    private static void AppendMagicDisplayDetails(ActorExtend actor, ICollection<CultisysDisplayLine> lines)
    {
        ref var magic = ref actor.GetCultisys<Magic>();
        Society.Academy.Describe(actor, lines);
        Knowledge.Scholarship.Describe(actor.GetCultisys<Magic>().research, false, lines);
        Society.Vocation(actor, lines);
        if (magic.level < Magic.MaxUnlockedLevel)
            lines.Add(new CultisysDisplayLine("Cultiway.Check.Practice",
                $"{magic.practice.Earned(magic.level):0.#} / {Practice.Required(magic.level)}"));
        int level = magic.CurrLevel;
        if (actor.HasElementRoot())
        {
            ref var root = ref actor.GetElementRoot();
            lines.Add(new CultisysDisplayLine(
                Magic.DisplayStyle.category_label_key,
                string.Format("Cultiway.CultisysTooltip.Format.ElementRoot".Localize(),
                    root.Type.GetName(Magic), root.GetStrength())));
        }
        lines.Add(CultisysDisplayLine.CreateProgress(
            "Cultiway.CultisysTooltip.Resource.Spirit",
            magic.spirit,
            actor.Base.stats[BaseStatses.MaxSpirit.id],
            "cultiway/icons/iconMagic",
            "#8C59D9"));
        lines.Add(CultisysDisplayLine.CreateProgress(
            "Cultiway.CultisysTooltip.Resource.Mana",
            actor.Base.getMana(),
            actor.Base.getMaxMana(),
            "ui/icons/iconMana",
            "#27CDFF"));
        lines.Add(new CultisysDisplayLine(
            "Cultiway.CultisysTooltip.Magic.MaxRing",
            string.Format("Cultiway.CultisysTooltip.Format.Ring".Localize(), GetMaxSpellRing(level))));
        if (Preparation.Capacity(level) > 0)
            lines.Add(new CultisysDisplayLine("Cultiway.Check.Inscription", Preparation.Capacity(level).ToString()));
        if (Armament.Read(actor.Base, Armament.Focus) is > 0 and var focus)
            lines.Add(new CultisysDisplayLine("Cultiway.Check.Armament", $"{focus}/100"));
        if (!string.IsNullOrEmpty(magic.core))
            foreach (var entry in actor.E.GetRelations<MagicSpellKnowledgeRelation>())
            {
                if (entry.SkillContainer.IsNull || !PersonalCore.Applies(magic, MagicSpellProfile.ResolveReadOnly(entry.SkillContainer))) continue;
                lines.Add(new CultisysDisplayLine("Cultiway.Check.Core", Knowledge.Scholarship.SpellPage(entry.SkillContainer).Title));
                break;
            }
        if (MagicSpellProgressionService.Trial(actor, out var trial))
            lines.Add(new CultisysDisplayLine("Cultiway.Check.Trial", Knowledge.Scholarship.SpellPage(trial.SkillContainer).Title +
                $" {trial.Effective}/{trial.TotalCastCount}"));
        int known = actor.E.GetRelations<MagicSpellKnowledgeRelation>().Length;
        lines.Add(new CultisysDisplayLine(
            "Cultiway.CultisysTooltip.Magic.SpellCapacity",
            $"{known - (trial.TrialOf != null ? 1 : 0)} / {GetKnownSpellCapacity(level)}"));
    }

    private static void SetupMagicDisplayStyle()
    {
        Magic.DisplayStyle = new ElementRootDisplayStyle
        {
            category_label_key   = "Cultiway.ERStyle.Magic.Category",
            components_label_key = "Cultiway.ERStyle.Magic.Components",
            overall_label_key    = "Cultiway.ERStyle.Magic.Overall",
            page_title_key       = "Cultiway.ERStyle.Magic.PageTitle",
            stage_count          = 12,
            level_per_stage      = 3,
            stage_name_keys      = Enumerable.Range(0, 12)
                .Select(i => $"Cultiway.ERStyle.Magic.Stage.{i}").ToArray(),
            level_name_keys      =
            [
                "Cultiway.ERStyle.Magic.Level.0",
                "Cultiway.ERStyle.Magic.Level.1",
                "Cultiway.ERStyle.Magic.Level.2"
            ],
            level_format         = "{stage}{level}阶",
            element_root_name_prefix = "Cultiway.ER.Magic",
            element_root_desc_prefix = "Cultiway.ER.Magic"
        };
    }

    private void LoadStatsForMagic()
    {
        var csv = CSVUtils.ReadCSV(File.ReadAllText(Path.Combine(ModClass.I.GetDeclaration().FolderPath,
            MagicSetting.StatsPath)));
        var keys = csv[0];
        _ = csv[1];

        // 定位不属于 BaseStats 的魔法体系规则列。
        int maxSpellRingCol = -1;
        int knownSpellCapacityCol = -1;
        for (int j = 0; j < keys.Length; j++)
        {
            switch (keys[j])
            {
                case "MaxSpellRing":
                    maxSpellRingCol = j;
                    break;
                case "KnownSpellCapacity":
                    knownSpellCapacityCol = j;
                    break;
            }
        }

        for (int i = 0; i < Magic.LevelNumber; i++)
        {
            var line = csv[i + 2];
            var stats = Magic.LevelBaseStats[i];
            stats.clear();
            for (int j = 0; j < keys.Length; j++)
            {
                var key = keys[j];
                if (!AssetManager.base_stats_library.Contains(key)) continue;
                stats[key] = float.Parse(line[j]);
            }
            if (maxSpellRingCol >= 0)
            {
                _maxSpellRingByLevel[i] = int.Parse(line[maxSpellRingCol]);
            }
            if (knownSpellCapacityCol >= 0)
            {
                _knownSpellCapacityByLevel[i] = int.Parse(line[knownSpellCapacityCol]);
            }
        }

        Magic.UpdateAccumStats();
    }

    /// <summary>
    ///     魔法体系当前只有大等级进阶，每一级共用同一套精神力门槛与结算规则。
    /// </summary>
    private static CultisysProgressionProfile<Magic> CreateMagicProgressionProfile()
    {
        var profile = new CultisysProgressionProfile<Magic>();
        for (var level = 0; level < MagicSetting.LevelNumber - 1; level++)
        {
            var transition = new ProgressionTransitionAsset<Magic>(
                $"magic.level_{level}_to_{level + 1}", ProgressionKind.Major, level, level + 1)
            {
                IsApproaching = IsMagicApproachingBreakthrough,
                ResolveNatural = ResolveMagicBreakthrough,
                ResolveGrant = ResolveMagicBreakthrough
            };
            transition.Require("Cultiway.Check.FullSpirit", RequireFullSpirit);
            transition.Require("Cultiway.Check.Practice",
                (ActorExtend actor, CultisysAsset<Magic> asset, ref Magic state) => state.practice.Check(state.CurrLevel));
            transition.SuccessCosts.Add(ConsumeSpiritAfterBreakthrough);
            profile.AddRealm(new RealmProgressionAsset<Magic>(level)
            {
                Transitions = { transition }
            });
        }
        return profile;
    }

    /// <summary>按魔法体系的种族与灵根约束，为尚未成为魔法师的角色接入魔法体系。</summary>
    internal static bool TryAcquireMagic(ActorExtend ae) => AdmitMagic(ae, false);

    /// <summary>天赋与亲授共用入门资格，隔族亲授仍须有本人的灵根。</summary>
    internal static bool AdmitMagic(ActorExtend ae, bool taught)
    {
        if (!ProgressionService.CanPractice(ae) || ae.HasCultisys<Magic>() || !ae.HasElementRoot()) return false;
        if (!taught && !GetAvailableCultisysIds(ae).Contains(nameof(Magic))) return false;

        ae.NewCultisys(Magic);
        ModClass.I.WorldRecord.CheckAndLogFirstLevelup(Magic.id, ae, ref ae.GetCultisys<Magic>());
        return true;
    }

    /// <summary>精神力达到预突破比例时允许 AI 调度魔法进阶任务。</summary>
    private static bool IsMagicApproachingBreakthrough(ActorExtend actor, CultisysAsset<Magic> cultisys,
                                                       ref Magic component)
    {
        var maxSpirit = actor.Base.stats[BaseStatses.MaxSpirit.id];
        return maxSpirit > 0f
               && component.spirit / maxSpirit > MagicSetting.CommonPreUpgradeSpiritRatio;
    }

    /// <summary>自然进阶要求当前精神力接近角色精神力上限。</summary>
    private static ProgressionGateResult RequireFullSpirit(ActorExtend actor, CultisysAsset<Magic> cultisys,
                                                            ref Magic component)
    {
        return component.spirit >= actor.Base.stats[BaseStatses.MaxSpirit.id] - 0.1f
            ? ProgressionGateResult.Satisfied
            : ProgressionGateResult.NotReady("magic.spirit_not_full");
    }

    /// <summary>魔法等级在满足精神力门槛后固定成功，不生成额外结算载荷。</summary>
    private static ProgressionResolution ResolveMagicBreakthrough(ActorExtend actor,
        CultisysAsset<Magic> cultisys, ref Magic component)
    {
        return ProgressionResolution.Success();
    }

    /// <summary>自然魔法进阶成功后清空积累的精神力；直接授予和同步不会执行。</summary>
    private static void ConsumeSpiritAfterBreakthrough(ActorExtend actor, CultisysAsset<Magic> cultisys,
                                                       ref Magic component, object payload)
    {
        component.spirit = 0f;
        if (component.level != component.practice.Stage) component.practice = default;
    }

    /// <summary>
    /// 魔法 mana 护盾：PowerLevel 防御需消耗 mana 维持。
    /// mana 足够时以高一级 PowerLevel 防御，不足时完全取消防御（返回 0）。
    /// 非魔法生物或 gap<=0 时返回 null（不处理，回退默认）。
    /// </summary>
    private static float? MagicDefensePowerLevelResolver(ActorExtend target, float attacker_power_level, float damage)
    {
        if (!target.E.HasComponent<Magic>()) return null;

        var shield_power_level = target.GetPowerLevel() + 1;
        var gap = shield_power_level - attacker_power_level;
        if (gap <= 0) return null;

        // 按豁免量消耗 mana
        var absorbed = damage - Mathf.Log(Mathf.Max(damage, 1),
            Mathf.Pow(DamageCalcHyperParameters.PowerBase, gap));
        var mana_cost = Mathf.CeilToInt(absorbed * Mathf.Pow(MagicSetting.ManaShieldCostRatio, gap - 1));
        if (mana_cost > 0 && target.Base.getMana() >= mana_cost)
        {
            target.Base.setMana(target.Base.getMana() - mana_cost);
            return shield_power_level;
        }
        return 0;
    }
}
