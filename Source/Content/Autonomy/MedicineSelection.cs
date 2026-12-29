using System;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Autonomy;

/// <summary>库存、城库和人物都按实际作用评估。后台只读数值，选择顺序与串行一致。</summary>
internal static partial class Medicine
{
    /// <summary>本次用药的收益、配伍、药渣与目的，快照不含人物或实体。</summary>
    internal readonly struct Candidate(int value, float affinity, float impurity, float residue, bool clean, bool urgent)
    {
        /// <summary>危急时允许带风险的疗伤。能清除积毒的药有优先权。</summary>
        internal int Score()
        {
            if (value <= 0 || !clean && !urgent && (affinity < .8f || impurity >= .25f || residue + impurity >= .5f)) return 0;
            return Math.Max(1, (int)(value * affinity + (clean ? 90 * residue : 0) - 40 * impurity));
        }
    }

    /// <summary>只在主线程解读当下药力、实际身体与所处活动。</summary>
    private static Candidate Read(ActorExtend owner, Entity item, string job, bool stock)
    {
        if (!item.IsAvailable() || !item.TryGetComponent(out Elixir pill) || owner.Base.isBaby() || pill.Type == null ||
            pill.Type.consumable_check_action?.Invoke(owner, item, ref pill) == false) return default;
        var actor = owner.Base;
        var profile = new ElixirProfile(item);
        owner.TryGetComponent(out ElixirCourse active);
        var blend = active.Mix(profile);
        bool wounded = actor.getHealth() < actor.getMaxHealth();
        bool battle = actor.has_attack_target && actor.isEnemyTargetAlive();
        bool practice = owner.HasCultisys<Xian>();
        bool seeking = job == ActorJobs.CultivationProgression.id || practice &&
            owner.GetCultisys<Xian>().wakan >= actor.stats[BaseStatses.MaxWakan.id] * .95f;
        float waste = Refining.Waste(actor);
        bool clean = false, urgent = false;
        int best = 0;
        if (pill.Parts == null) best = BaseValue(owner, item, pill, job, stock);
        else foreach (var part in pill.Parts)
        {
            int score = part.Action switch
            {
                DoseAction.Health when wounded => actor.getHealthRatio() < .3f ? 180 : 105,
                DoseAction.Detox or DoseAction.Purify when Combat.CombatStatusEffects.HasStatus(actor, StatusEffects.Poison) => 150,
                DoseAction.Detox when waste > .15f => 130,
                DoseAction.Mend when MedicinePrinciples.Accepts(owner, part.Action) => 140,
                DoseAction.ClearMind when Combat.CombatStatusEffects.HasStatus(actor, StatusEffects.SoulTrauma) ||
                    Combat.CombatStatusEffects.HasStatus(actor, StatusEffects.Daze) => 120,
                DoseAction.Spell or DoseAction.Empower or DoseAction.Sustain when battle => 100,
                DoseAction.Focus or DoseAction.Conserve or DoseAction.Anchor when practice && seeking => 115,
                DoseAction.Longevity when NearLifespan(actor) && MedicinePrinciples.Accepts(owner, part.Action) => 160,
                DoseAction.Wash or DoseAction.Temper when practice && MedicinePrinciples.Accepts(owner, part.Action) =>
                    GrowthOutlook.Read(owner).NeedsSupply ? 88 : 65,
                DoseAction.Spirit when practice && owner.GetCultisys<Xian>().wakan < owner.GetWakanRestoreLimit() => 75,
                DoseAction.Formula => BaseValue(owner, item, pill, job, stock),
                _ => stock ? 20 : 0
            };
            clean |= part.Action == DoseAction.Detox;
            urgent |= score >= 150;
            best = Math.Max(best, score);
        }
        return new Candidate(best, blend.Efficiency, profile.Impurity + blend.Waste, waste, clean, urgent);
    }

    /// <summary>求药复用本人判定，不用药师自己的体质替代病人。</summary>
    internal static bool SafeFor(ActorExtend owner,Entity item)
    {
        owner.Base.data.get(LastDose,out float last,float.NaN);
        return (float.IsNaN(last) || DoseTrack.Now(owner.Base)-last>=3*WorldCalendar.DaySeconds) &&
            Read(owner,item,null,false).Score()>0;
    }

    /// <summary>小背包直接比较，较大批次只有已筛选出的药品参与共享线程池。</summary>
    private static Entity Select(ActorExtend owner, string job)
    {
        var inventory = owner.E.GetRelations<Core.Components.InventoryRelation>();
        Candidate[] candidates = inventory.Length >= 32 ? new Candidate[inventory.Length] : null;
        Entity[] items = candidates == null ? null : new Entity[inventory.Length];
        int count = 0, score = 0;
        Entity best = default;
        for (int i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i].item;
            if (item.IsNull || !item.HasComponent<Elixir>()) continue;
            var choice = Read(owner, item, job, false);
            if (candidates == null)
            {
                int value = choice.Score();
                if (value > score) { score = value; best = item; }
                continue;
            }
            candidates[count] = choice;
            items[count++] = item;
        }
        if (count == 0) return best;
        int[] scores = new int[count];
        if (count >= 32) SimulationWorkerPool.Instance.RunIndexed(0, count, i => scores[i] = candidates[i].Score());
        else for (int i = 0; i < count; i++) scores[i] = candidates[i].Score();
        for (int i = 0; i < count; i++)
            if (scores[i] > score) { score = scores[i]; best = items[i]; }
        return best;
    }
}
