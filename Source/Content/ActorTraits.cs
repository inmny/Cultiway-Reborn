using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using strings;
using UnityEngine;

namespace Cultiway.Content;

[Dependency(typeof(ActorTraitGroups))]
public class ActorTraits : ExtendLibrary<ActorTrait, ActorTraits>
{
    // 拼多多砍价伤害机制的数据存储key
    private const string PDD_HISTORY_KEY = "cw.content.pdd_history";

    public static ActorTrait OpenSource { get; private set; }
    /// <summary>无主修时可从听声起步，学到其他主篇后服从本人选择。</summary>
    public static ActorTrait StringHeart { get; private set; }
    /// <summary>求师者愿多等几次求教，依托断绝后也会自行试着改修。</summary>
    public static ActorTrait Seeker { get; private set; }
    /// <summary>辨火、听脉和自愿施药。</summary>
    public static ActorTrait FireStudent { get; private set; }
    public static ActorTrait Physician { get; private set; }
    public static ActorTrait SmithHeart { get; private set; }
    public static ActorTrait SealHeart { get; private set; }
    public static ActorTrait ArrayHeart { get; private set; }
    public static ActorTrait DollHeart { get; private set; }
    /// <summary>寻种、听兽与愿意亲自用气护养。</summary>
    /// <summary>听虫与烹茶的入门偏好。</summary>
    public static ActorTrait HiveHeart { get; private set; }
    public static ActorTrait TeaHeart { get; private set; }
    public static ActorTrait SeedHeart { get; private set; }
    public static ActorTrait BeastHeart { get; private set; }
    /// <summary>灶上、窖中与机杼间的入道意愿。</summary>
    public static ActorTrait HearthHeart { get; private set; }
    public static ActorTrait MaltHeart { get; private set; }
    public static ActorTrait SilkHeart { get; private set; }
    /// <summary>三门天机心性分别从人事、山川与天时入道。</summary>
    public static ActorTrait LotsHeart { get; private set; }
    public static ActorTrait SurveyHeart { get; private set; }
    public static ActorTrait StarHeart { get; private set; }
    /// <summary>愿意用自己的真气推演，不代表愿意逆天改命。</summary>
    public static ActorTrait ReadSigns { get; private set; }
    /// <summary>愿取用自己的食材，也愿与友人分食。</summary>
    public static ActorTrait SharedTable { get; private set; }
    /// <summary>炼材三业、经营与托工意愿。</summary>
    public static ActorTrait OreHeart { get; private set; }
    public static ActorTrait PaperHeart { get; private set; }
    public static ActorTrait StillHeart { get; private set; }
    public static ActorTrait KeepShop { get; private set; }
    public static ActorTrait Commission { get; private set; }
    /// <summary>愿意带着原料前往本国宗门驻地，仍须另有托工意愿。</summary>
    public static ActorTrait VisitFair { get; private set; }
    /// <summary>出境、委托和押镖各自征求本人意愿。</summary>
    public static ActorTrait ForeignMarket { get; private set; }
    public static ActorTrait EntrustGoods { get; private set; }
    public static ActorTrait Freight { get; private set; }
    /// <summary>出海、要求独立托款和代客作保各须本人许可。</summary>
    public static ActorTrait SailTrade { get; private set; }
    public static ActorTrait DepositOrder { get; private set; }
    public static ActorTrait Underwrite { get; private set; }
    public static ActorTrait Nurture { get; private set; }
    public static ActorTrait Artisan { get; private set; }
    public static ActorTrait Almoner { get; private set; }
    /// <summary>笔下运气、对景行功与自愿使用随身材料。</summary>
    public static ActorTrait PenHeart { get; private set; }
    public static ActorTrait Painter { get; private set; }
    public static ActorTrait Publisher { get; private set; }
    /// <summary>乐于推演取舍。</summary>
    public static ActorTrait Strategist { get; private set; }
    /// <summary>推演时先替对方找活路。</summary>
    public static ActorTrait Mercy { get; private set; }
    /// <summary>在行脚换地间感受山水。</summary>
    public static ActorTrait Deliberate { get; private set; }
    public static ActorTrait Wanderer { get; private set; }
    public static ActorTrait Cultivator { get; private set; }
    public static ActorTrait PassiveXianCultivate { get; private set; }
    public static ActorTrait SignIn { get; private set; }
    public static ActorTrait Pdd {get; private set;}
    public static ActorTrait SkavenEvolution { get; private set; }
    [CloneSource(S_Trait.plague)]
    public static ActorTrait SkavenPlague { get; private set; }
    [GetOnly(S_Trait.immortal)]
    public  static ActorTrait Immortal { get; private set; }

    protected override bool AutoRegisterAssets() => true;
    protected override void OnInit()
    {
        OpenSource.group_id = ActorTraitGroups.Mind.id;
        OpenSource.path_icon = "cultiway/icons/traits/iconOpenSource";

        foreach (var trait in new[] { Strategist, Mercy, Wanderer, Deliberate, PenHeart, Painter, Publisher, Seeker, FireStudent, Physician, Almoner, Artisan, SmithHeart, SealHeart, ArrayHeart, DollHeart, HiveHeart, TeaHeart, SeedHeart, BeastHeart, Nurture, HearthHeart, MaltHeart, SilkHeart, SharedTable, LotsHeart, SurveyHeart, StarHeart, ReadSigns, OreHeart, PaperHeart, StillHeart, KeepShop, Commission, VisitFair, ForeignMarket, EntrustGoods, Freight, SailTrade, DepositOrder, Underwrite })
        {
            trait.group_id = ActorTraitGroups.Mind.id;
            trait.path_icon = "cultiway/icons/traits/iconCultivator";
            trait.rarity = Rarity.R2_Epic;
        }
        StringHeart.group_id = ActorTraitGroups.Mind.id;
        StringHeart.path_icon = "cultiway/icons/traits/iconCultivator";
        StringHeart.rarity = Rarity.R2_Epic;

        Cultivator.group_id = ActorTraitGroups.Mind.id;
        Cultivator.path_icon = "cultiway/icons/traits/iconCultivator";

        SkavenEvolution.group_id = ActorTraitGroups.Miscellaneous.id;
        SkavenEvolution.path_icon = "actors/species/other/Skaven/Skaven_LV13";
        SkavenEvolution.rarity = Rarity.R2_Epic;

        SkavenPlague.opposite_list = null;
        SkavenPlague.opposite_traits = null;
        SkavenPlague.action_special_effect = (actor, _) =>
        {
            ActionLibrary.tickPlagueInfection(actor.a);
            return true;
        };

        PassiveXianCultivate.group_id = ActorTraitGroups.System.id;
        PassiveXianCultivate.path_icon = "cultiway/icons/traits/iconPassiveXianCultivate";
        PassiveXianCultivate.special_effect_interval = TimeScales.SecPerMonth;
        PassiveXianCultivate.rarity = Rarity.R3_Legendary;
        PassiveXianCultivate.action_special_effect = (actor, tile) =>
        {
            ActorExtend ae = actor.a.GetExtend();
            if (!ae.HasCultisys<Xian>()) return false;
            CultivationEfficiencyResult efficiency = CultivationEfficiencyResolver.Resolve(ae);
            CultivationSettlementService.AbsorbAmbientWakan(ae, efficiency.FinalMultiplier);
            if (Cultisyses.Xian.CanScheduleProgression(ae)) Cultisyses.Xian.TryAdvanceNaturally(ae);

            return true;
        };

        SignIn.group_id = ActorTraitGroups.System.id;
        SignIn.path_icon = "cultiway/icons/traits/iconPassiveXianCultivate";
        SignIn.special_effect_interval = TimeScales.SecPerYear;
        SignIn.rarity = Rarity.R3_Legendary;
        SignIn.action_special_effect = (actor, tile) =>
        {
            var a = actor.a;
            var ae = a.GetExtend();
            if (!ae.HasElementRoot())
            {
                ae.AddComponent(ElementRoot.Roll());
                ae.MarkCultiwayStatsDirty();
                return true;
            }

            if (!ae.HasCultisys<Xian>())
            {
                if (!Core.Progression.ProgressionService.CanPractice(ae)) return false;
                ae.NewCultisys(Cultisyses.Xian);
                ae.MarkCultiwayStatsDirty();
                return true;
            }

            if (!a.hasStatus(WorldboxGame.StatusEffects.Caffeinated.id))
            {
                a.addStatusEffect(WorldboxGame.StatusEffects.Caffeinated.id, TimeScales.SecPerYear * 100);
                return true;
            }

            if (Randy.randomBool())
            {
                ref var er = ref ae.GetComponent<ElementRoot>();
                var composition = new float[8];
                for (var i = 0; i < 8; i++) composition[i] = Mathf.Max(er[i], Mathf.Abs(RdUtils.NextStdNormal()));
                er = new ElementRoot(composition);
                ae.MarkCultiwayStatsDirty();
            }
            else
            {
                ref var xian = ref ae.GetCultisys<Xian>();
                WakanResourceService.Set(ae, ref xian, a.stats[BaseStatses.MaxWakan.id]);
                Cultisyses.Xian.TryAdvanceNaturally(ae);
            }

            return true;
        };
    
        Pdd.group_id = ActorTraitGroups.System.id;
        Pdd.path_icon = "cultiway/icons/traits/iconPdd";
        Pdd.rarity = Rarity.R3_Legendary;
        ActorExtend.RegisterActionBeforeBeAttacked((ActorExtend self, BaseSimObject attacker, ref ElementComposition damage_composition, ref AttackType attack_type, ref float damage, ref bool ignore_damage_reduction) =>
        {
            if (!self.Base.hasTrait(Pdd.id)) return;

            float currentHealth = self.Base.data.health;
            float maxHealth = self.Base.stats[S.health];
            float healthPercent = currentHealth / maxHealth;

            float currentTime = WorldboxGame.I.GetWorldTime();

            self.Base.data.get(PDD_HISTORY_KEY, out string historyData);
            var history = ParsePddHistory(historyData);

            CleanExpiredAttackers(history, currentTime);

            long attackerId = attacker?.getData()?.id ?? -1;
            bool isNewAttacker = !history.ContainsKey(attackerId);
            int consecutiveAttacks = isNewAttacker ? 1 : history[attackerId].count + 1;
            history[attackerId] = (consecutiveAttacks, currentTime);

            self.Base.data.set(PDD_HISTORY_KEY, SerializePddHistory(history));

            float damagePercent = CalculatePddDamagePercent(healthPercent, consecutiveAttacks, isNewAttacker);

            damage = currentHealth * damagePercent;

            float stageBoundary = CalculateStageBoundary(healthPercent);
            float maxDamage = currentHealth - (maxHealth * stageBoundary);
            
            if (currentHealth <= 1f)
            {
                damage = 0f;
            }
            else
            {
                float minDamage = Mathf.Min(1f, currentHealth - 1f); 
                float maxAllowed = Mathf.Min(maxDamage, currentHealth - 1f);
                damage = Mathf.Clamp(damage, minDamage, maxAllowed);
            }

            ignore_damage_reduction = true;
        });
    }

    protected override void PostInit(ActorTrait asset)
    {
        if (asset.group_id == ActorTraitGroups.System.id)
        {
            var list = new List<string>();
            foreach (ActorTrait trait in cached_library.list)
            {
                if (trait.id       == asset.id) continue;
                if (trait.group_id == ActorTraitGroups.System.id) list.Add(trait.id);
            }

            asset.addOpposites(list);
        }
    }

    private static Dictionary<long, (int count, float lastTime)> ParsePddHistory(string data)
    {
        var result = new Dictionary<long, (int count, float lastTime)>();
        if (string.IsNullOrEmpty(data)) return result;

        string[] entries = data.Split('|');
        foreach (string entry in entries)
        {
            if (string.IsNullOrEmpty(entry)) continue;
            
            string[] parts = entry.Split(':');
            if (parts.Length == 3)
            {
                if (long.TryParse(parts[0], out long attackerId) &&
                    int.TryParse(parts[1], out int count) &&
                    float.TryParse(parts[2], out float lastTime))
                {
                    result[attackerId] = (count, lastTime);
                }
            }
        }
        return result;
    }
    private static string SerializePddHistory(Dictionary<long, (int count, float lastTime)> history)
    {
        var parts = new List<string>();
        foreach (var kvp in history)
        {
            parts.Add($"{kvp.Key}:{kvp.Value.count}:{kvp.Value.lastTime}");
        }
        return string.Join("|", parts);
    }
    private static void CleanExpiredAttackers(
        Dictionary<long, (int count, float lastTime)> history,
        float currentTime)
    {
        float expiryTime = currentTime - TimeScales.SecPerYear;
        var expiredKeys = history
            .Where(kvp => kvp.Value.lastTime < expiryTime)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var key in expiredKeys)
        {
            history.Remove(key);
        }
    }
    private static float CalculateStageBoundary(float healthPercent)
    {
        int stage = Mathf.Max(0, (int)Mathf.Ceil(-Mathf.Log10(Mathf.Max(healthPercent, 0.0000001f))) - 1);
        return Mathf.Pow(0.1f, stage + 1);
    }
    private static float CalculatePddDamagePercent(
        float healthPercent,
        int consecutiveAttacks,
        bool isNewAttacker)
    {
        int stage = Mathf.Max(0, (int)Mathf.Ceil(-Mathf.Log10(Mathf.Max(healthPercent, 0.0000001f))) - 1);
        
        float stageMultiplier = Mathf.Pow(0.1f, stage);
        
        if (isNewAttacker)
        {
            float minDamage = 0.05f * stageMultiplier;
            float maxDamage = 0.15f * stageMultiplier;
            return Randy.randomFloat(minDamage, maxDamage);
        }
        else
        {
            float baseDamage = 0.15f * stageMultiplier / consecutiveAttacks;
            float minDamage = 0.01f * stageMultiplier;
            return Mathf.Max(minDamage, baseDamage);
        }
    }

}
