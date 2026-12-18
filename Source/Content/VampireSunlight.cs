using Cultiway.Patch;
using strings;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>血族沿用原版恐光检查，日灼单独结算，封棺时保留同一名角色。</summary>
internal static class VampireSunlight
{
    /// <summary>棺眠状态和角色存档共用的标记。</summary>
    private const string CoffinId = "Cultiway.VampireCoffin";
    /// <summary>日灼沿用燃烧的外观和免疫条件，只有日灼结束才尝试封棺。</summary>
    private static StatusAsset sunburn;
    /// <summary>提前在主线程加载，绘制角色时只读取贴图。</summary>
    internal static Sprite CoffinSprite { get; private set; }

    /// <summary>登记棺眠和日晒反应。其他恐光生物仍执行原来的地貌和纪元判定。</summary>
    internal static void Init()
    {
        CoffinSprite = SpriteTextureLoader.getSprite("cultiway/vampire/coffin");
        var coffin = new StatusAsset
        {
            id = CoffinId,
            locale_id = "status_title_vampire_coffin",
            locale_description = "status_description_vampire_coffin",
            path_icon = "cultiway/vampire/coffin",
            duration = 60f,
            action_interval = 1f,
            action = CheckWake,
            action_get_hit = (self, _, _) => Wake(self.a)
        };
        coffin.base_stats.addTag("frozen_ai");
        coffin.base_stats.addTag("immovable");
        coffin.base_stats.addTag("ignore_fights");
        coffin.base_stats.addTag("stop_idle_animation");
        AssetManager.status.add(coffin);

        // 原版燃烧还用于普通火灾，单独登记日灼，避免重复扣血和普通火焰触发封棺。
        var fire = WorldboxGame.StatusEffects.Burning;
        sunburn = AssetManager.status.clone("Cultiway.VampireSunburn", fire.id);
        // 原版克隆会跳过运行时贴图和材质，日灼绘制需要同时绑定两者。
        sunburn.sprite_list = fire.sprite_list;
        sunburn.material = fire.material;
        sunburn.need_visual_render = sunburn.material != null && sunburn.sprite_list is { Length: > 0 };
        sunburn.locale_id = "status_title_vampire_sunburn";
        sunburn.locale_description = "status_description_vampire_sunburn";
        sunburn.duration = 3.5f;
        sunburn.decision_id = null;
        sunburn.cancel_actor_job = false;
        sunburn.action = null;
        sunburn.action_finish = AfterFire;

        var trait = AssetManager.traits.get(S_Trait.heliophobia);
        var original = trait.action_special_effect;
        trait.action_special_effect = (self, tile) => IsVampire(self.a)
            ? Expose(self.a) : original(self, tile);
        Actors.Bloodsucker.action_on_load += Restore;
        Actors.Bloodthirsty.action_on_load += Restore;
    }

    /// <summary>只处理鲜血贵族和渴血者，不按阵营影响野兽或猎魔人。</summary>
    /// <param name="actor">待检查的角色。</param>
    private static bool IsVampire(Actor actor) =>
        actor != null && (actor.asset == Actors.Bloodsucker || actor.asset == Actors.Bloodthirsty);

    /// <summary>保留原版有日照伤害的纪元，并补入奇迹和冰封。</summary>
    private static bool Sunlit => World.world_era is { } age &&
        (age.flag_light_damage || age.id is "age_hope" or "age_sun" or "age_wonders" or "age_ice");

    /// <summary>查询实际棺眠状态，角色死亡或状态结束后恢复正常外形。</summary>
    /// <param name="actor">正在活动或绘制的角色。</param>
    internal static bool IsSealed(Actor actor) => IsVampire(actor) && actor.isAlive() &&
        actor.getStatusesDict().TryGetValue(CoffinId, out var status) && !status.is_finished;

    /// <summary>室内、船内和失去行动能力时不触发日晒。已有火焰不续时。</summary>
    /// <param name="actor">本轮触发恐光的血族。</param>
    private static bool Expose(Actor actor)
    {
        if (!Sunlit || !actor.isAlive() || actor.current_tile == null || actor.isInsideSomething() ||
            actor.is_unconscious || actor.is_ai_frozen || actor.isInMagnet() || IsSealed(actor) ||
            actor.hasStatus(S_Status.burning) || actor.hasStatus(sunburn.id) ||
            actor.isImmuneToFire() || actor.is_invincible || actor.hasStatus("invincible")) return false;
        if (!actor.addStatusEffect(sunburn)) return false;

        // 日灼是血族自身弱点。点燃时直接走原版受伤和死亡流程，避开无来源攻击的境界判定。
        PatchActor.getHit_snapshot(actor, actor.getMaxHealthPercent(.1f), pFlash: true,
            pAttackType: AttackType.Fire, pSkipIfShake: false, pCheckDamageReduction: false);
        return true;
    }

    /// <summary>日灼结束后，仍处于日照下的自由血族可以封棺，不抢走玩家控制。</summary>
    /// <param name="self">刚结束日灼的角色。</param>
    /// <param name="tile">火焰熄灭的位置。</param>
    private static bool AfterFire(BaseSimObject self, WorldTile tile)
    {
        if (!self.isActor() || !IsVampire(self.a) || !Sunlit || tile == null || tile.isOnFire() ||
            tile.Type.liquid || self.hasStatus(S_Status.burning) || !self.a.hasTrait(S_Trait.heliophobia)) return false;
        var actor = self.a;
        if (actor.isFighting() || actor.isInsideSomething() || actor.isInMagnet() || actor.under_forces || IsSealed(actor) ||
            actor.is_ai_frozen || actor.is_unconscious || ControllableUnit.isControllingUnit(actor)) return false;
        return Seal(actor);
    }

    /// <summary>终止当前活动并记录休眠，保留身份、修为、装备和生命值。</summary>
    /// <param name="actor">准备封棺的血族。</param>
    private static bool Seal(Actor actor)
    {
        if (!actor.addStatusEffect(CoffinId, pColorEffect: false)) return false;
        actor.cancelAllBeh();
        actor.data.set(CoffinId, true);
        return true;
    }

    /// <summary>棺眠时由状态本身检查纪元，避免冻结行动后无法醒来。</summary>
    /// <param name="self">棺中角色。</param>
    /// <param name="tile">角色所在位置。</param>
    private static bool CheckWake(BaseSimObject self, WorldTile tile)
    {
        var actor = self.a;
        if (!Sunlit || !IsVampire(actor) || !actor.hasTrait(S_Trait.heliophobia) ||
            ControllableUnit.isControllingUnit(actor)) return Wake(actor);
        var status = actor.getStatusesDict()[CoffinId];
        if (status.getRemainingTime() < 10) status.setDuration(60f);
        return true;
    }

    /// <summary>解除封棺，同时清掉读档标记。</summary>
    /// <param name="actor">受到伤害或日照结束的角色。</param>
    private static bool Wake(Actor actor)
    {
        actor.data.removeBool(CoffinId);
        actor.finishStatusEffect(CoffinId);
        return true;
    }

    /// <summary>从角色存档恢复临时状态，首次状态检查时重新核对纪元。</summary>
    /// <param name="actor">完成读档的血族。</param>
    private static void Restore(Actor actor)
    {
        actor.data.get(CoffinId, out bool sealedBeforeSave);
        if (sealedBeforeSave && !Seal(actor)) actor.data.removeBool(CoffinId);
    }
}
