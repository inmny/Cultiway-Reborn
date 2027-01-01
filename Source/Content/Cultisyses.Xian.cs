using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Cultiway.Const;
using Cultiway.Content.AIGC;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.Patch;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;
using strings;
using UnityEngine;

namespace Cultiway.Content;

public partial class Cultisyses
{
    /// <summary>仙道体系资产及其境界、属性和进阶规则入口。</summary>
    public static CultisysAsset<Xian> Xian { get; private set; }

    /// <summary>没有命理指定体系时默认允许选择的仙道体系标识集合。</summary>
    private static readonly HashSet<string> _default_xian = new(StringComparer.Ordinal) { nameof(Xian) };

    private void InitXian()
    {
        var progression = CreateXianProgressionProfile();
        Xian = (CultisysAsset<Xian>)Add(new CultisysAsset<Xian>(nameof(Xian), 20, new Xian(), progression,
            detailed_levels:
            [
                GetQiRefinementDetailedLevel,
                GetFoundationDetailedLevel,
                GetJindanDetailedLevel,
                GetYuanyingDetailedLevel, GetHuashenDetailedLevel, null, null, null,
                null, null,
                null, null, null, null, null, null, null, null,
                null, null,
            ]));
        ProgressionService.Register(Xian);
        Xian.ConfigureOnAcquired(InitializeXianState);
        Xian.DisplayDetailProvider = AppendXianDisplayDetails;
        SetupXianDisplayStyle();
        LoadStatsForXian();


        RegisterAcquisitionRule(Xian.id, TryAcquireXian);
        ActorExtend.RegisterCachedStatsBuilder([Hotfixable](ae, stats) =>
        {
            if (!ae.TryGetComponent(out Xian xian)) return;

            var curr_level = xian.CurrLevel;

            stats.mergeStats(Xian.LevelAccumBaseStats[curr_level]);
            if (CoreFormationEffectResolver.TryGetFormation(ae, out var achievement))
                MergeCoreFormationStats(stats, achievement.Snapshot, achievement.Strength);
            if (ae.TryGetComponent(out Yuanshen currentYuanshen))
                stats[WorldboxGame.BaseStats.SoulRegen.id] += 1f + currentYuanshen.stage * 0.5f;

            // 主修按掌握度折算，兼修提供部分属性。
            var mainCultibook = ae.GetMainCultibook();
            if (mainCultibook != null)
            {
                var mastery = ae.GetMainCultibookMastery();
                // 根据掌握程度应用属性加成（0-100%映射到0-1）
                stats.MergeStats(mainCultibook.FinalStats, mastery / 100f);
                if (ae.TryGetComponent(out ActorCultibookState practice) && practice.Notes?.Aids != null)
                    foreach (string id in practice.Notes.Aids)
                    {
                        var aid = Libraries.Manager.CultibookLibrary.get(id);
                        if (aid != null && aid != mainCultibook)
                            stats.MergeStats(aid.FinalStats, Math.Min(100,ae.GetMaster(aid)) * .002f);
                    }
            }
            
            
            //ae.tmp_all_skills.UnionWith(Xian.Skills[curr_level]);
        });
        PatchWindowCreatureInfo.RegisterInfoDisplay((a, sb) =>
        {
            if (a.HasCultisys<Xian>())
            {
                ref var xian_info = ref a.GetCultisys<Xian>();
                sb.AppendLine($"{xian_info.Asset.GetName()}: {xian_info.Asset.GetLevelName(xian_info.CurrLevel)}");
            }

            if (a.HasComponent<XianBase>())
            {
                ref XianBase xian_base = ref a.GetComponent<XianBase>();
                sb.AppendLine("筑基情况:");
                sb.AppendLine($"\t精: {xian_base.jing}");
                sb.AppendLine($"\t气: {xian_base.qi}");
                sb.AppendLine($"\t神: {xian_base.shen}");
                sb.AppendLine($"\t火: {xian_base.fire}");
                sb.AppendLine($"\t木: {xian_base.wood}");
                sb.AppendLine($"\t土: {xian_base.earth}");
                sb.AppendLine($"\t金: {xian_base.iron}");
                sb.AppendLine($"\t水: {xian_base.water}");
            }

            if (a.HasComponent<Jindan>())
            {
                ref Jindan jindan = ref a.GetComponent<Jindan>();
                sb.AppendLine($"金丹: {jindan.GetName()}");
            }

            if (a.HasComponent<Yuanying>())
            {
                ref Yuanying yuanying = ref a.GetComponent<Yuanying>();
                sb.AppendLine($"元婴: {yuanying.GetName()}");
            }

            if (a.HasComponent<Yuanshen>())
            {
                ref Yuanshen yuanshen = ref a.GetComponent<Yuanshen>();
                sb.AppendLine($"元神: {yuanshen.GetName()}");
            }
        });
    }

    /// <summary>向通用修炼体系详情追加仙道资源与阶段性结构。</summary>
    private static void AppendXianDisplayDetails(ActorExtend actor, ICollection<CultisysDisplayLine> lines)
    {
        ref var xian = ref actor.GetCultisys<Xian>();
        if (actor.HasElementRoot())
        {
            ref var root = ref actor.GetElementRoot();
            lines.Add(new CultisysDisplayLine(
                Xian.DisplayStyle.category_label_key,
                string.Format("Cultiway.CultisysTooltip.Format.ElementRoot".Localize(),
                    root.Type.GetName(Xian), root.GetStrength())));
        }
        lines.Add(CultisysDisplayLine.CreateProgress(
            "Cultiway.CultisysTooltip.Resource.Wakan",
            xian.wakan,
            actor.Base.stats[BaseStatses.MaxWakan.id],
            "cultiway/icons/iconWakan",
            "#009EC7"));

        if (SchoolPractice.Read(actor) is { } line)
        {
            lines.Add(new CultisysDisplayLine("Cultiway.Line.Title",string.Format("Cultiway.Line.Desc".Localize(),
                line.Generation,line.Mentor ?? "Cultiway.Line.Self".Localize(),line.Pupils,line.Speaker ?? "—",line.Remedies,line.Choices)));
            if (line.Problem != null || line.Warning != null || line.Former != null)
                lines.Add(new CultisysDisplayLine("Cultiway.Line.Trial",string.Format("Cultiway.Line.Trace".Localize(),
                    line.Former ?? "—",("Cultiway.Line."+(line.Problem ?? line.Warning ?? "None")).Localize(),
                    line.Errors,line.Tested,line.Attempts,line.Lost?"Cultiway.Line.Missing".Localize():"")));
        }
        if (CultivateMethods.Active(actor)?.Course is ArtCourse art && ArtCourse.Read(actor,art.Key) is {} ledger)
        {
            lines.Add(new CultisysDisplayLine("Cultiway.Art.Title",string.Format((art.Key+".Progress").Localize(),
                ledger.Days,ledger.Begun,ledger.Completed,ledger.Reviewed,ledger.Effective,ledger.Missed)));
            lines.Add(new CultisysDisplayLine("Cultiway.Art.Result",art.Tradition?.Describe(actor,art.Key) ?? string.Format("Cultiway.Art.Account".Localize(),
                ledger.Subject??"—",ledger.Paid,ledger.Benefit,ledger.Last,ledger.Aftercare)));
        }
        if (BrushCourse.Read(actor) is { } brush)
        {
            lines.Add(new CultisysDisplayLine("Cultiway.Brush.Title",string.Format("Cultiway.Brush.Hand".Localize(),
                brush.Days,brush.Ready,brush.Changes,brush.Received)));
            if (OpportunityWorld.Current.WorkBy(actor,brush) is { } work)
                lines.Add(new CultisysDisplayLine("Cultiway.Brush.Original",string.Format("Cultiway.Brush.Entry".Localize(),
                    work.Signature,work.Holder==0 ? "Cultiway.Brush.Lost".Localize() :
                        World.world.units.get(work.Holder)?.getName() ?? work.Holder.ToString(),work.Stage,work.Supply,work.Editions,work.Path.Length,work.Chamber,
                    ("Cultiway.Brush."+(work.Offered?"Offered":"Held")).Localize(),work.Space==0
                        ? $"({work.Site%MapBox.width}, {work.Site/MapBox.width})" : $"#{work.Space} · {work.Site}")));
        }
        if (WayInsight.Read(actor) is { } notes)
        {
            void Fact(string key,params object[] values) => lines.Add(new CultisysDisplayLine(
                "Cultiway.WayInsight.Title",string.Format(("Cultiway.WayInsight."+key).Localize(),values)));
            if (notes.Games>0 || notes.Study>0) Fact("Board",notes.Games,notes.Shared,notes.Failures,notes.Study);
            if (notes.Journey>0) Fact("Road",notes.Legs,notes.Journey,Math.Max(0,6-notes.Stay));
            if (notes.Sources!=0) Fact("Kept",notes.Spent);
            if (notes.Openings>0) Fact("Spare",notes.Openings);
            if (notes.Last!=0) Fact("Case",("Cultiway.WayInsight.Site"+notes.Last).Localize(),notes.Cost,notes.Kept,notes.Otherwise);
            if (notes.Hints!=0) Fact(WayInsight.Connected(notes)?"Together":"Pending");
        }

        CoreFormationSnapshot qiFormation = actor.GetComponent<QiRefinementState>().formation;
        string qiName = qiFormation.IsFinalized
            ? qiFormation.canonical_name
            : qiFormation.IsValid
                ? "Cultiway.RealmPage.QiRefinement.Forming".Localize()
                : "Cultiway.RealmPage.QiRefinement.Unformed".Localize();
        lines.Add(new CultisysDisplayLine(
            "Cultiway.CultisysTooltip.Xian.QiRefinement",
            string.Format("Cultiway.CultisysTooltip.Format.QiRefinement".Localize(),
                qiName,
                qiFormation.IsFinalized ? qiFormation.quality.GetName() : "--",
                qiFormation.IsValid ? qiFormation.refinement : 0,
                qiFormation.IsValid ? qiFormation.strength : 0f)));

        if (actor.TryGetComponent(out XianBase xianBase))
        {
            int completed = CountFoundationParts(ref xianBase);
            CoreFormationSnapshot foundation = xianBase.formation;
            lines.Add(new CultisysDisplayLine(
                "Cultiway.CultisysTooltip.Xian.Foundation",
                string.Format("Cultiway.CultisysTooltip.Format.Foundation".Localize(),
                    foundation.IsFinalized
                        ? foundation.canonical_name
                        : "Cultiway.RealmPage.Foundation.Forming".Localize(),
                    foundation.IsFinalized ? foundation.quality.GetName() : "--",
                    completed,
                    xianBase.GetStrength())));
        }
        if (actor.HasComponent<Jindan>())
        {
            ref var jindan = ref actor.GetComponent<Jindan>();
            lines.Add(new CultisysDisplayLine(
                "Cultiway.CultisysTooltip.Xian.Jindan",
                string.Format("Cultiway.CultisysTooltip.Format.Jindan".Localize(), jindan.GetName(),
                    jindan.GetQuality().GetName(), jindan.stage, jindan.strength)));
        }
        if (actor.HasComponent<Yuanying>())
        {
            ref var yuanying = ref actor.GetComponent<Yuanying>();
            lines.Add(new CultisysDisplayLine(
                "Cultiway.CultisysTooltip.Xian.Yuanying",
                string.Format("Cultiway.CultisysTooltip.Format.Yuanying".Localize(), yuanying.GetName(),
                    yuanying.GetQuality().GetName(), yuanying.strength)));
        }
        if (actor.HasComponent<Yuanshen>())
        {
            ref var yuanshen = ref actor.GetComponent<Yuanshen>();
            lines.Add(new CultisysDisplayLine(
                "Cultiway.CultisysTooltip.Xian.Yuanshen",
                string.Format("Cultiway.CultisysTooltip.Format.Yuanshen".Localize(), yuanshen.GetName(),
                    yuanshen.GetQuality().GetName(), yuanshen.stage, yuanshen.strength)));
        }
        if (BalefulWindTribulationSkillService.TryGetProgress(
                actor,
                out int wavesSurvived,
                out int totalWaves))
        {
            lines.Add(CultisysDisplayLine.CreateProgress(
                "Cultiway.CultisysTooltip.Xian.BalefulWindTribulation",
                wavesSurvived,
                totalWaves,
                "cultiway/icons/element_root/entropy",
                "#7E57C2"));
        }
    }

    /// <summary>把组合快照中的属性系数按当前金丹或元婴强度写入角色属性。</summary>
    private static void MergeCoreFormationStats(BaseStats target, CoreFormationSnapshot formation, float strength)
    {
        foreach (var stat in formation.stats ?? [])
        {
            if (string.IsNullOrEmpty(stat.stat_id) || stat.value == 0f) continue;
            target[stat.stat_id] += stat.value * strength;
        }
    }

    /// <summary>按仙道的种族、灵根和设置约束，为尚未修仙的角色接入仙道。</summary>
    private static bool TryAcquireXian(ActorExtend ae) => AdmitXian(ae, false);

    /// <summary>实际传授可跨种族引气。骑士靠师授入门，仍须有自己的灵根。</summary>
    internal static bool AdmitXian(ActorExtend ae, bool taught)
    {
        if (!ProgressionService.CanPractice(ae) || ae.HasCultisys<Xian>() || !ae.HasElementRoot()) return false;
        if (!taught && ae.HasCultisys<Knight>()) return false;
        if (!taught && !GetAvailableCultisysIds(ae).Contains(nameof(Xian))) return false;
        ElementRoot elementRoot = ae.GetElementRoot();
        if (!taught && !ContentSetting.AllXian && elementRoot.Type == ModClass.L.ElementRootLibrary.Common) return false;

        ae.NewCultisys(Xian);
        // 初得仙道时偶有能从自然声息入门者。读档和改修不重抽。
        if (ae.Base.asset.civ && FortuneSample.Mix(World.world.map_stats.life_dna, ae.Base.id, 7919) % 32 == 0)
            ae.Base.addTrait(ActorTraits.StringHeart.id);
        else if (ae.Base.asset.civ)
        {
            var nature = FortuneSample.Mix(World.world.map_stats.life_dna, ae.Base.id, 7921) % 96;
            if (nature < 2) ae.Base.addTrait(ActorTraits.Strategist.id);
            else if (nature < 4) ae.Base.addTrait(ActorTraits.Mercy.id);
            else if (nature < 7) ae.Base.addTrait(ActorTraits.Wanderer.id);
            else if (nature < 10) ae.Base.addTrait(ActorTraits.Deliberate.id);
            else if (nature < 16)
            {
                ae.Base.addTrait(nature < 13 ? ActorTraits.PenHeart.id : ActorTraits.Painter.id);
                ae.Base.addTrait(ActorTraits.Publisher.id);
            }
            else if (nature < 22)
            {
                ae.Base.addTrait(nature<19?ActorTraits.FireStudent.id:ActorTraits.Physician.id);
                ae.Base.addTrait(ActorTraits.Almoner.id);
            }
            else if(nature<30)
            {
                ae.Base.addTrait((nature<24?ActorTraits.SmithHeart:nature<26?ActorTraits.SealHeart:nature<28?ActorTraits.ArrayHeart:ActorTraits.DollHeart).id);
                ae.Base.addTrait(ActorTraits.Artisan.id);
            }
            else if (nature < 36)
            {
                ae.Base.addTrait(nature == 35 ? ActorTraits.HiveHeart.id : nature < 33 ? ActorTraits.SeedHeart.id : ActorTraits.BeastHeart.id);
                ae.Base.addTrait(ActorTraits.Nurture.id);
                if (nature < 33 && (ae.Base.id & 1) == 0) ae.Base.addTrait(ActorTraits.KeepShop.id);
            }
            else if (nature < 42)
            {
                ae.Base.addTrait((nature == 37 ? ActorTraits.TeaHeart : nature < 38 ? ActorTraits.HearthHeart : nature < 40 ? ActorTraits.MaltHeart : ActorTraits.SilkHeart).id);
                ae.Base.addTrait((nature < 40 ? ActorTraits.SharedTable : ActorTraits.Artisan).id);
                if (nature < 40 && (ae.Base.id & 1) == 0) ae.Base.addTrait(ActorTraits.KeepShop.id);
            }
            else if (nature < 48)
            {
                ae.Base.addTrait((nature < 44 ? ActorTraits.LotsHeart : nature < 46 ? ActorTraits.SurveyHeart : ActorTraits.StarHeart).id);
                ae.Base.addTrait(ActorTraits.ReadSigns.id);
            }
            else if (nature < 54)
            {
                ae.Base.addTrait((nature < 50 ? ActorTraits.OreHeart : nature < 52 ? ActorTraits.PaperHeart : ActorTraits.StillHeart).id);
                ae.Base.addTrait(ActorTraits.KeepShop.id);
            }
            if (nature >= 54 && nature < 66)
            {
                ae.Base.addTrait(ActorTraits.Freight.id);
                if (nature % 2 == 0) ae.Base.addTrait(ActorTraits.ForeignMarket.id);
            }
            if (nature % 3 == 0) ae.Base.addTrait(ActorTraits.SailTrade.id);
            if (nature >= 66 && nature < 78) ae.Base.addTrait(ActorTraits.Underwrite.id);
            // 有买料意愿的修士只在能付全价、带有主材且缺成品时发单。
            if (nature < 54 && nature % 2 == 0)
            {
                ae.Base.addTrait(ActorTraits.Commission.id);
                if (nature % 4 == 0) ae.Base.addTrait(ActorTraits.VisitFair.id);
                if (nature % 6 == 0) ae.Base.addTrait(ActorTraits.EntrustGoods.id);
                if (nature % 18 == 0) ae.Base.addTrait(ActorTraits.DepositOrder.id);
                if (nature % 8 == 0 || nature % 6 == 0) ae.Base.addTrait(ActorTraits.ForeignMarket.id);
            }
        }
        if (ae.Base.asset.civ && GeneralSettings.EnableCultibookSystems)
        {
            var choice = FortuneSample.Mix(World.world.map_stats.life_dna,ae.Base.id,7927);
            bool interested = PracticeCourse.First(ae) != null;
            if (choice % (interested ? 4u : 48u) == 0) ae.Base.addTrait(ActorTraits.Seeker.id);
            if (interested && choice % 5 == 0 && ae.sect == null) ae.Base.addTrait(ActorTraits.OpenSource.id);
        }
        ModClass.I.WorldRecord.CheckAndLogFirstLevelup(Xian.id, ae, ref ae.GetCultisys<Xian>());
        if (ae.Base.asset == Actors.Plant)
        {
            PlantNameGenerator.Instance.NewNameGenerateRequest(GetPlantNameParams(ae,
                Xian.GetLevelName(ae.GetCultisys<Xian>().CurrLevel), elementRoot.Type.GetName()), ae.Base);
        }
        CultivationAchievementService.OnXianAcquired(ae);
        return true;
    }

    private static void SetupXianDisplayStyle()
    {
        Xian.DisplayStyle = new ElementRootDisplayStyle
        {
            category_label_key   = "Cultiway.ERStyle.Xian.Category",
            components_label_key = "Cultiway.ERStyle.Xian.Components",
            overall_label_key    = "Cultiway.ERStyle.Xian.Overall",
            page_title_key       = "ElementRootPage",
            stage_count          = 4,
            level_per_stage      = 9,
            stage_name_keys      = Enumerable.Range(0, 4)
                .Select(i => $"Cultiway.Stage.{i}").ToArray(),
            level_name_keys      = Enumerable.Range(0, 9)
                .Select(i => $"Cultiway.Level.{i}").ToArray(),
            level_format         = "{stage}阶{level}",
            element_root_name_prefix = "Cultiway.ER",
            element_root_desc_prefix = "Cultiway.ER"
        };
    }

    /// <summary>
    ///     声明仙道从炼气到化神的完整进阶图；化神后的境界尚无规则，不生成空过渡。
    /// </summary>
    private static CultisysProgressionProfile<Xian> CreateXianProgressionProfile()
    {
        var profile = new CultisysProgressionProfile<Xian>
        {
            TransferExtraState = TransferXianExtraState
        };

        var circulateQi = new ProgressionTransitionAsset<Xian>(
            "xian.circulate_qi", ProgressionKind.Minor, XianLevels.QiRefinement, XianLevels.QiRefinement)
        {
            IsApproaching = IsXianApproachingBreakthrough,
            ResolveNatural = ResolveQiCirculation,
            ResolveGrant = ResolveQiCirculation
        };
        circulateQi.Require("Cultiway.Check.FullWakan", RequireFullWakan);
        circulateQi.Require("Cultiway.Check.ElementRoot", RequireElementRoot);
        circulateQi.SuccessCosts.Add(ApplyQiLayerCost);
        circulateQi.Transformations.Add(ApplyQiCirculation);

        var enterFoundation = new ProgressionTransitionAsset<Xian>(
            "xian.enter_foundation", ProgressionKind.Major, XianLevels.QiRefinement, XianLevels.XianBase)
        {
            IsApproaching = IsXianApproachingBreakthrough,
            ResolveNatural = ResolveSuccess,
            ResolveGrant = ResolveSuccess
        };
        enterFoundation.Require("Cultiway.Check.FullWakan", RequireFullWakan);
        enterFoundation.Require("Cultiway.Check.ElementRoot", RequireElementRoot);
        enterFoundation.Require("Cultiway.Check.QiFoundationReady", RequireQiFoundationReady);
        enterFoundation.SuccessCosts.Add(ApplyQiFoundationCost);
        enterFoundation.Transformations.Add(CreateFoundationEmbryo);

        var qiRefinementRealm = new RealmProgressionAsset<Xian>(XianLevels.QiRefinement);
        qiRefinementRealm.Transitions.Add(circulateQi);
        qiRefinementRealm.Transitions.Add(enterFoundation);
        qiRefinementRealm.SelectForQuery = SelectQiRefinementTransition;
        qiRefinementRealm.SelectForNaturalAttempt = SelectQiRefinementTransition;
        qiRefinementRealm.SelectForMajorGrant = SelectQiRefinementGrantTransition;
        qiRefinementRealm.SynchronizationEffects.Add(NormalizeQiRefinementRealm);
        profile.AddRealm(qiRefinementRealm);

        var buildFoundation = new ProgressionTransitionAsset<Xian>(
            "xian.build_foundation", ProgressionKind.Minor, XianLevels.XianBase, XianLevels.XianBase)
        {
            IsApproaching = IsXianApproachingBreakthrough,
            ResolveNatural = ResolveFoundationStep,
            ResolveGrant = ResolveFoundationStep
        };
        buildFoundation.Require("Cultiway.Check.FullWakan", RequireFullWakan);
        buildFoundation.Require("Cultiway.Check.ElementRoot", RequireElementRoot);
        buildFoundation.SuccessCosts.Add(ApplyFoundationStepCost);
        buildFoundation.Transformations.Add(ApplyFoundationStep);

        var formJindan = new ProgressionTransitionAsset<Xian>(
            "xian.form_jindan", ProgressionKind.Major, XianLevels.XianBase, XianLevels.Jindan)
        {
            IsApproaching = IsXianApproachingBreakthrough,
            ResolveNatural = ResolveJindan,
            ResolveGrant = ResolveGrantedJindan
        };
        formJindan.Require("Cultiway.Check.FullWakan", RequireFullWakan);
        formJindan.Require("Cultiway.Check.ElementRoot", RequireElementRoot);
        formJindan.Transformations.Add(ApplyJindanTransformation);
        formJindan.Rewards.Add(ApplyJindanReward);
        formJindan.FailureEffects.Add(ClearWakanAfterBreakthroughFailure);

        var foundationRealm = new RealmProgressionAsset<Xian>(XianLevels.XianBase);
        foundationRealm.Transitions.Add(buildFoundation);
        foundationRealm.Transitions.Add(formJindan);
        foundationRealm.SelectForQuery = SelectFoundationTransition;
        foundationRealm.SelectForNaturalAttempt = SelectFoundationTransition;
        foundationRealm.SelectForMajorGrant = SelectFoundationTransition;
        foundationRealm.SynchronizationEffects.Add(NormalizeFoundationRealm);
        profile.AddRealm(foundationRealm);

        var refineJindan = new ProgressionTransitionAsset<Xian>(
            "xian.refine_jindan", ProgressionKind.Minor, XianLevels.Jindan, XianLevels.Jindan)
        {
            IsApproaching = IsXianApproachingBreakthrough,
            ResolveNatural = ResolveJindanRefinement,
            ResolveGrant = ResolveGrantedJindanRefinement
        };
        refineJindan.Require("Cultiway.Check.FullWakan", RequireFullWakan);
        refineJindan.Require("Cultiway.Check.Jindan", RequireJindan);
        refineJindan.SuccessCosts.Add(ApplyJindanRefinementCost);
        refineJindan.Transformations.Add(ApplyJindanRefinement);
        refineJindan.Rewards.Add(ApplyJindanRefinementReward);
        refineJindan.FailureEffects.Add(ClearWakanAfterBreakthroughFailure);
        refineJindan.NoProgressEffects.Add(ApplyJindanRefinementCapCost);

        var formYuanying = new ProgressionTransitionAsset<Xian>(
            "xian.form_yuanying", ProgressionKind.Major, XianLevels.Jindan, XianLevels.Yuanying)
        {
            IsApproaching = IsXianApproachingBreakthrough,
            ResolveNatural = ResolveYuanying,
            ResolveGrant = ResolveGrantedYuanying
        };
        formYuanying.Require("Cultiway.Check.FullWakan", RequireFullWakan);
        formYuanying.Require("Cultiway.Check.Jindan", RequireJindan);
        formYuanying.Require("Cultiway.Check.SeedAwakeningReady", RequireSeedAwakeningReady);
        formYuanying.Transformations.Add(ApplyYuanyingTransformation);
        formYuanying.Rewards.Add(ApplyYuanyingReward);

        var jindanRealm = new RealmProgressionAsset<Xian>(XianLevels.Jindan);
        jindanRealm.Transitions.Add(refineJindan);
        jindanRealm.Transitions.Add(formYuanying);
        jindanRealm.SelectForQuery = SelectJindanTransitionForQuery;
        jindanRealm.SelectForNaturalAttempt = SelectJindanTransitionForAttempt;
        jindanRealm.SelectForMajorGrant = SelectJindanTransitionForGrant;
        jindanRealm.SynchronizationEffects.Add(NormalizeJindanRealm);
        profile.AddRealm(jindanRealm);

        var refineYuanying = new ProgressionTransitionAsset<Xian>(
            "xian.refine_yuanying", ProgressionKind.Minor, XianLevels.Yuanying, XianLevels.Yuanying)
        {
            IsApproaching = IsYuanyingRefinementApproaching,
            ResolveNatural = ResolveYuanyingRefinement,
            ResolveGrant = ResolveGrantedYuanyingRefinement
        };
        refineYuanying.Require("Cultiway.Check.FullWakan", RequireFullWakan);
        refineYuanying.Require("Cultiway.Check.Yuanying", RequireYuanying);
        refineYuanying.SuccessCosts.Add(ApplyYuanyingRefinementCost);
        refineYuanying.Transformations.Add(ApplyYuanyingRefinement);
        refineYuanying.Rewards.Add(ApplyYuanyingRefinementReward);
        refineYuanying.FailureEffects.Add(ClearWakanAfterBreakthroughFailure);

        var ascendHuashen = new ProgressionTransitionAsset<Xian>(
            BalefulWindTribulationStage.TransitionId, ProgressionKind.Major, XianLevels.Yuanying,
            XianLevels.Huashen)
        {
            IsApproaching = IsXianApproachingBreakthrough,
            ResolveNatural = ResolveSuccess,
            ResolveGrant = ResolveSuccess,
            Challenge = new BalefulWindTribulationStage()
        };
        ascendHuashen.Require("Cultiway.Check.FullWakan", RequireFullWakan);
        ascendHuashen.Require("Cultiway.Check.Yuanying", RequireYuanying);
        ascendHuashen.Require("Cultiway.Check.NinefoldYuanying", RequireNinefoldYuanying);
        ascendHuashen.SuccessCosts.Add(ApplyHuashenCost);
        ascendHuashen.Transformations.Add(ApplyHuashenTransformation);

        var yuanyingRealm = new RealmProgressionAsset<Xian>(XianLevels.Yuanying);
        yuanyingRealm.Transitions.Add(refineYuanying);
        yuanyingRealm.Transitions.Add(ascendHuashen);
        yuanyingRealm.SelectForQuery = SelectYuanyingTransition;
        yuanyingRealm.SelectForNaturalAttempt = SelectYuanyingTransition;
        yuanyingRealm.SelectForMajorGrant = SelectYuanyingTransition;
        yuanyingRealm.SynchronizationEffects.Add(NormalizeYuanyingRealm);
        profile.AddRealm(yuanyingRealm);

        var refineYuanshen = new ProgressionTransitionAsset<Xian>(
            "xian.refine_yuanshen", ProgressionKind.Minor, XianLevels.Huashen, XianLevels.Huashen)
        {
            IsApproaching = IsYuanshenRefinementApproaching,
            ResolveNatural = ResolveYuanshenRefinement,
            ResolveGrant = ResolveGrantedYuanshenRefinement
        };
        refineYuanshen.Require("Cultiway.Check.FullWakan", RequireFullWakan);
        refineYuanshen.Require("Cultiway.Check.Yuanshen", RequireYuanshen);
        refineYuanshen.SuccessCosts.Add(ApplyYuanshenRefinementCost);
        refineYuanshen.Transformations.Add(ApplyYuanshenRefinement);
        refineYuanshen.FailureEffects.Add(ApplyYuanshenRefinementFailure);

        var huashenRealm = new RealmProgressionAsset<Xian>(XianLevels.Huashen);
        huashenRealm.Transitions.Add(refineYuanshen);
        huashenRealm.SelectForQuery = SelectHuashenTransition;
        huashenRealm.SelectForNaturalAttempt = SelectHuashenTransition;
        huashenRealm.SelectForMajorGrant = SelectHuashenTransition;
        huashenRealm.SynchronizationEffects.Add(NormalizeHuashenRealm);
        profile.AddRealm(huashenRealm);

        return profile;
    }

    /// <summary>灵气达到预突破比例时允许 AI 调度进阶任务。</summary>
    private static bool IsXianApproachingBreakthrough(ActorExtend actor, CultisysAsset<Xian> cultisys,
                                                       ref Xian component)
    {
        var maxWakan = actor.Base.stats[BaseStatses.MaxWakan.id];
        return maxWakan > 0f
               && component.wakan / maxWakan > XianSetting.CommonPreUpgradeWakanRatio;
    }

    /// <summary>自然突破要求当前灵气接近角色灵气上限。</summary>
    private static ProgressionGateResult RequireFullWakan(ActorExtend actor, CultisysAsset<Xian> cultisys,
                                                           ref Xian component)
    {
        return component.wakan >= actor.Base.stats[BaseStatses.MaxWakan.id] - 0.1f
            ? ProgressionGateResult.Satisfied
            : ProgressionGateResult.NotReady("xian.wakan_not_full");
    }

    /// <summary>要求角色具有灵根；缺失灵根属于无法自然恢复的硬性阻断。</summary>
    private static ProgressionGateResult RequireElementRoot(ActorExtend actor, CultisysAsset<Xian> cultisys,
                                                             ref Xian component)
    {
        return actor.HasElementRoot()
            ? ProgressionGateResult.Satisfied
            : ProgressionGateResult.Blocked("xian.element_root_missing");
    }

    /// <summary>用于没有随机失败和额外载荷的固定成功过渡。</summary>
    private static ProgressionResolution ResolveSuccess(ActorExtend actor, CultisysAsset<Xian> cultisys,
                                                         ref Xian component)
    {
        return ProgressionResolution.Success();
    }

    /// <summary>境界突破或淬炼失败时清空灵气。</summary>
    private static void ClearWakanAfterBreakthroughFailure(ActorExtend actor, CultisysAsset<Xian> cultisys,
                                                      ref Xian component, object payload)
    {
        WakanResourceService.Clear(actor, ref component);
    }

    /// <summary>传承仙道体系时复制修炼实践、个人资源及各境界的完整成果谱系。</summary>
    private static void TransferXianExtraState(ActorExtend source, ActorExtend target,
                                               ref Xian sourceComponent, ref Xian targetComponent)
    {
        target.GetComponent<CultivationPracticeState>() =
            source.GetComponent<CultivationPracticeState>().DeepClone();
        target.GetComponent<CultivationResourceState>() = source.GetComponent<CultivationResourceState>();
        TransferQiRefinementState(source, target);
        TransferFoundation(source, target);
        TransferJindan(source, target);
        TransferYuanying(source, target);
        TransferYuanshen(source, target);
        BalefulWindTribulationSkillService.Cleanup(target);
    }

    private void LoadStatsForXian()
    {
        var csv = CSVUtils.ReadCSV(File.ReadAllText(Path.Combine(ModClass.I.GetDeclaration().FolderPath,
            XianSetting.StatsPath)));
        var offset = 0;
        var keys = csv[offset++];
        _ = csv[offset++];
        for (int i = 0; i < Xian.LevelNumber; i++)
        {
            var line = csv[i + offset];
            var stats = Xian.LevelBaseStats[i];
            stats.clear();
            for (int j = 0; j < keys.Length; j++)
            {
                var key = keys[j];
                if (!AssetManager.base_stats_library.Contains(key)) continue;

                stats[key] = float.Parse(line[j]);
            }
        }

        Xian.UpdateAccumStats();
    }

    private static string[] GetPlantNameParams(ActorExtend ae, params string[] cultivationFactors)
    {
        List<string> param = new();
        foreach (var factor in cultivationFactors)
        {
            if (string.IsNullOrEmpty(factor)) continue;
            param.Add(factor);
        }

        var traits = GetPlantTraitNames(ae);
        if (traits.Count > 0)
        {
            StringBuilder sb = new();
            sb.Append(PlantNameGenerator.TraitPrefix);
            for (int i = 0; i < traits.Count; i++)
            {
                sb.Append(traits[i]);
                if (i < traits.Count - 1) sb.Append('、');
            }
            param.Add(sb.ToString());
        }

        return param.ToArray();
    }

    private static List<string> GetPlantTraitNames(ActorExtend ae)
    {
        List<string> traits = new();
        var data = ae.Base.data;
        if (data?.saved_traits == null || data.saved_traits.Count == 0) return traits;

        foreach (var trait_id in data.saved_traits)
        {
            var trait_asset = AssetManager.traits.get(trait_id);
            if (trait_asset == null) continue;
            if (trait_asset.group_id == ActorTraitGroups.System.id) continue;
            var name = trait_asset.getTranslatedName();
            if (string.IsNullOrEmpty(name)) continue;

            traits.Add(name);
        }
        traits.Shuffle();
        if (traits.Count >= 3) traits = traits.GetRange(0, 3);

        traits.Sort((a, b) => string.Compare(a, b, StringComparison.Ordinal));
        return traits;
    }

    /// <summary>三境淬炼共用一次判定。药力提高能力，气运决定取样，受理后再提交花费。</summary>
    /// <param name="actor">本轮正式尝试的修士。</param>
    /// <param name="stage">当前淬炼层数。</param>
    /// <param name="reward">需要额外品质时按本次取样构造成果。</param>
    /// <param name="minimum">当前境界允许的最低有效智力。</param>
    private static ProgressionResolution ResolveNaturalRefinement(ActorExtend actor, int stage,
        Func<float, object> reward = null, float minimum = 0)
    {
        float ability = Math.Max(minimum, new PathSupport(actor).Refine(actor.GetStat(S.intelligence)) * NaturalAttempt.Factor(actor));
        var attempt = new Fortune(actor, FortuneUse.Practice);
        bool passed = attempt.NormalGate(ability / (stage + 1d), true, out bool changed);
        var result = passed
            ? ProgressionResolution.Success(reward?.Invoke(attempt.Quality(ability / (10f + ability))))
            : ProgressionResolution.Failure();
        return result.OnAttempt(attempt.Payment(changed));
    }
}
