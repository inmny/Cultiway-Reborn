using Cultiway.Content;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Core;

/// <summary>一次原地转换的明确选项，解决旧出生特性累积的问题。</summary>
public struct ActorTransformationOptions
{
    /// <summary>转换后是否应用目标亚种的出生特性；组合身体驱动的形态切换必须关闭，避免特性反复累积。</summary>
    public bool ApplyTargetBirthTraits;

    /// <summary>转换后是否重新检查角色可获得修炼体系；妖兽切换形态必须关闭，避免化形后意外接入其他体系。</summary>
    public bool RecheckCultisyses;

    /// <summary>游戏其他系统调用的默认行为：应用出生特性并重新检查修炼体系。</summary>
    public static ActorTransformationOptions Default => new()
    {
        ApplyTargetBirthTraits = true,
        RecheckCultisyses = true,
    };

    /// <summary>共用身体驱动的形态切换：不重放出生特性、不重新检查修炼体系。</summary>
    public static ActorTransformationOptions MorphSwitch => new()
    {
        ApplyTargetBirthTraits = false,
        RecheckCultisyses = false,
    };
}

/// <summary>
///     在保留角色实体、原版数据和模组扩展数据的前提下，更换角色的生物形态。
/// </summary>
public static class ActorTransformationService
{
    /// <summary>
    ///     把现有角色原地转换为目标生物。角色身份、关系、物品和全部扩展组件不会迁移或重建。
    /// </summary>
    public static Actor TransformInPlace(Actor actor, ActorAsset targetAsset)
    {
        return TransformInPlace(actor, targetAsset, ActorTransformationOptions.Default);
    }

    /// <summary>
    ///     按明确选项把现有角色原地转换为目标生物。角色身份、关系、物品和全部扩展组件不会迁移或重建。
    ///     共用层自身不授予任何形态特性，因此没有需要登记的旧来源。
    /// </summary>
    public static Actor TransformInPlace(Actor actor, ActorAsset targetAsset, in ActorTransformationOptions options)
    {
        if (actor == null || actor.isRekt() || targetAsset == null) return null;

        var resources = ResourceRatios.Capture(actor);
        // 与原版新建生物一致。龙等形态没有亚种皮肤表，不能为它们创建亚种。
        var targetSubspecies = targetAsset.can_have_subspecies
            ? ResolveTargetSubspecies(actor, targetAsset, actor.isSapient()) : null;

        // setAsset 只改资产和单位集合。换成需要预制体的形态时同步重建原版行为与动画。
        bool rebuild = actor.asset.avatar_prefab != targetAsset.avatar_prefab ||
            actor.asset.is_boat != targetAsset.is_boat || targetAsset.has_avatar_prefab && !actor.avatar;
        if (rebuild) DetachBody(actor);
        actor.setAsset(targetAsset);
        if (rebuild) actor.addChildren();
        actor.setSubspecies(targetSubspecies);
        if (targetSubspecies == null)
        {
            // 转换前排队的成年和孵化事件会读取旧亚种。新形态直接采用自身年龄状态。
            actor.batch.c_events_become_adult.Remove(actor);
            actor.batch.c_events_hatched.Remove(actor);
            actor.calcAgeStates();
        }
        if (options.ApplyTargetBirthTraits && targetSubspecies != null) ApplyTargetBirthTraits(actor, targetSubspecies);

        actor.data.head = -1;
        if (targetSubspecies?.hasPhenotype() == true) actor.generatePhenotypeAndShade();
        actor.setFlying(targetAsset.flying);
        actor.setShowShadow(targetAsset.shadow);
        actor.clearGraphicsFully();
        actor.setTransformed();

        var actorExtend = actor.GetExtend();
        if (actorExtend != null)
        {
            // 换身者不继承新物种的出生天赋，也不以新身份再入一次门。
            var settings = targetAsset.GetExtend<ActorAssetExtend>();
            if (settings.birth_cultisys_id == null && settings.must_have_element_root && !actorExtend.HasElementRoot())
            {
                actorExtend.AddComponent(ElementRoot.Roll());
            }
            if (options.RecheckCultisyses && settings.birth_cultisys_id == null)
                Cultisyses.RecheckAvailableCultisyses(actorExtend);
            actorExtend.MarkCultiwayStatsDirty(false);
            actorExtend.MarkCultiwaySkillCacheDirty(false);
        }

        if (actor.canUseItems() && !actor.hasWeapon()) actor.generateDefaultSpawnWeapons(false);
        actor.setStatsDirty();
        actor.updateStats();
        resources.Restore(actor);
        actor.city?.setCitizensDirty();
        return actor;
    }

    /// <summary>只释放与旧形体绑定的原版对象，保留角色身份和 AI 实例。</summary>
    private static void DetachBody(Actor actor)
    {
        actor.batch.c_sprite_animations.Remove(actor);
        actor.batch.c_update_children.Remove(actor);
        actor.checkSimpleComponentListDispose(actor.children_pre_behaviour);
        actor.checkComponentListDispose(actor.children_special);
        actor.children_pre_behaviour = null;
        actor.dict_pre_behaviour = null;
        actor.children_special = null;
        actor._dict_special = null;
        actor.sprite_animation = null;
        if (actor.avatar) Object.Destroy(actor.avatar);
        actor.avatar = null;
    }

    private static Subspecies ResolveTargetSubspecies(Actor actor, ActorAsset targetAsset, bool requireSapient)
    {
        var subspecies = World.world.subspecies.getNearbySpecies(targetAsset, actor.current_tile, out _,
            requireSapient);
        if (subspecies != null) return subspecies;

        subspecies = World.world.subspecies.newSpecies(targetAsset, actor.current_tile);
        if (requireSapient) subspecies.makeSapient();
        return subspecies;
    }

    private static void ApplyTargetBirthTraits(Actor actor, Subspecies targetSubspecies)
    {
        foreach (var trait in targetSubspecies.getActorBirthTraits().getTraits())
        {
            actor.addTrait(trait, true);
        }
    }

    /// <summary>永久变更前后的资源比例。升阶只交接生命，其他资源仍按各体系实际消耗。</summary>
    internal readonly struct ResourceRatios
    {
        private readonly float health;
        private readonly float mana;
        private readonly float stamina;
        private readonly float nutrition;
        private readonly float happiness;

        private ResourceRatios(float health, float mana, float stamina, float nutrition, float happiness)
        {
            this.health = health;
            this.mana = mana;
            this.stamina = stamina;
            this.nutrition = nutrition;
            this.happiness = happiness;
        }

        public static ResourceRatios Capture(Actor actor)
        {
            return new ResourceRatios(
                GetRatio(actor.getHealth(), actor.getMaxHealth()),
                GetRatio(actor.getMana(), actor.getMaxMana()),
                GetRatio(actor.getStamina(), actor.getMaxStamina()),
                GetRatio(actor.getNutrition(), actor.getMaxNutrition()),
                Mathf.InverseLerp(actor.getMinHappiness(), actor.getMaxHappiness(), actor.getHappiness()));
        }

        public void Restore(Actor actor)
        {
            actor.setHealth(Scale(health, actor.getMaxHealth()));
            actor.setMana(Scale(mana, actor.getMaxMana()));
            actor.setStamina(Scale(stamina, actor.getMaxStamina()));
            actor.setNutrition(Scale(nutrition, actor.getMaxNutrition()));
            actor.setHappiness(Mathf.RoundToInt(Mathf.Lerp(actor.getMinHappiness(), actor.getMaxHappiness(),
                happiness)));
        }

        /// <summary>只承接新增的生命容量。交接期间实际遭受的损伤、治疗和死亡仍然有效。</summary>
        internal void ExpandHealth(Actor actor, int previousMaximum)
        {
            int maximum = actor.getMaxHealth();
            if (maximum <= previousMaximum || previousMaximum <= 0 || !actor.isAlive() || actor.getHealth() <= 0) return;
            int added = Scale(health, maximum) - Scale(health, previousMaximum);
            if (added > 0) actor.setHealth(Mathf.Min(maximum, actor.getHealth() + added));
        }

        private static float GetRatio(int value, int maximum)
        {
            return maximum > 0 ? Mathf.Clamp01((float)value / maximum) : 0f;
        }

        private static int Scale(float ratio, int maximum)
        {
            return Mathf.RoundToInt(ratio * maximum);
        }
    }
}
