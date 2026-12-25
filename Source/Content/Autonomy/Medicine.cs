using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using strings;

namespace Cultiway.Content.Autonomy;

/// <summary>城库、宗门和个人均先核对正式服用资格，再按本次活动判断受益。</summary>
internal static class Medicine
{
    internal const string LastDose = "Cultiway.Medicine.LastDose";

    /// <summary>以自身寿元衡量衰老程度，避免让年轻人领走延寿药。</summary>
    internal static bool NearLifespan(Actor actor) => actor.stats[S.lifespan] > 0 &&
        actor.getAge() >= actor.stats[S.lifespan] * .8f;

    /// <summary>个人可接受一枚备用药。真正服用时必须有对应的活动。</summary>
    internal static int Value(ActorExtend owner, Entity item, string job = null, bool stock = false)
    {
        if (!item.IsAvailable() || !item.TryGetComponent(out Elixir pill) || owner.Base.isBaby() ||
            owner.E.HasComponent<ElixirCourse>() || pill.Type == null ||
            pill.Type.consumable_check_action?.Invoke(owner, item, ref pill) == false) return 0;
        var actor = owner.Base;
        if (pill.Parts != null)
        {
            foreach (var part in pill.Parts)
            {
                if (part.Action == DoseAction.Health && actor.getHealth() < actor.getMaxHealth()) return 100;
                if (part.Action == DoseAction.Spell && actor.has_attack_target && actor.isEnemyTargetAlive()) return 95;
                if (part.Action == DoseAction.Spirit && owner.HasCultisys<Xian>() &&
                    owner.GetCultisys<Xian>().wakan < owner.GetWakanRestoreLimit()) return 75;
            }
        }
        if (pill.Type.effect_type == ElixirEffectType.Restore)
            return actor.getHealth() < actor.getMaxHealth() || new ElixirProfile(item).Kind is MedicineKind.Mind or MedicineKind.Marrow ? 100 : 75;
        if (pill.Type.effect_type == ElixirEffectType.DataGain) return 60;
        if (!item.TryGetComponent(out StatusOverwriteStats effect) || effect.stats == null) return 0;
        if (pill.Type.ExtendsLife && NearLifespan(actor)) return 90;
        var stats = effect.stats;
        bool wounded = actor.getHealth() < actor.getMaxHealth();
        bool fighting = actor.has_attack_target && actor.isEnemyTargetAlive();
        if (wounded && (stats[WorldboxGame.BaseStats.HealthRegen.id] > 0 || stats[S.health] > 0)) return 90;
        bool learning = job == ActorJobs.MagicWebResearcher.id || job == ActorJobs.ElixirFinder.id ||
            job == ActorJobs.CultibookResearcher.id || job == ActorJobs.ElixirCrafter.id ||
            job == ActorJobs.ArtifactCrafter.id || job == ActorJobs.MagicSpellResearcher.id;
        if (stats[S.intelligence] > 0 && (learning || job == ActorJobs.CultivationProgression.id)) return 70;
        if (owner.TryGetComponent(out Xian xian) && xian.wakan < actor.stats[BaseStatses.MaxWakan.id] * .8f &&
            (stats[BaseStatses.WakanRegen.id] > 0 || stats[BaseStatses.MaxWakan.id] > 0)) return 65;
        if (owner.HasCultisys<Magic>() && actor.getMana() < actor.getMaxMana() && stats[S.mana] > 0) return 65;
        if (fighting && (stats[S.damage] > 0 || stats[S.armor] > 0 || stats[S.attack_speed] > 0 ||
            stats[S.accuracy] > 0 || stats[S.critical_chance] > 0 || stats[S.speed] > 0)) return 85;
        if (!stock) return 0;
        if (stats[S.intelligence] > 0 && owner.HasCultisys<Xian>()) return 35;
        return actor.isWarrior() && (stats[S.damage] > 0 || stats[S.armor] > 0 || stats[S.attack_speed] > 0 ||
            stats[S.accuracy] > 0 || stats[S.speed] > 0 || stats[S.critical_chance] > 0) ? 25 : 0;
    }

    /// <summary>只消耗真实获益的一丸，交给原有耐药和分段疗程处理。</summary>
    internal static bool TryUse(ActorExtend owner, string job = null)
    {
        if (!Cultiway.Const.GeneralSettings.EnableElixirSystems || !owner.HasItem<Elixir>()) return false;
        Actor actor = owner.Base;
        actor.data.get(LastDose, out float last, float.NaN);
        if (!float.IsNaN(last) && ElixirCourse.Now(actor) - last < 3 * WorldCalendar.DaySeconds) return false;
        int score = 0;
        Entity best = default;
        var inventory = owner.E.GetRelations<InventoryRelation>();
        for (int i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i].item;
            int value = Value(owner, item, job);
            if (value <= score) continue;
            best = item;
            score = value;
        }
        if (best.IsNull || !owner.TryConsumeElixir(best)) return false;
        actor.data.set(LastDose, (float)ElixirCourse.Now(actor));
        return true;
    }
}
