using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Visuals.ActorActions;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>只保存当前观察者的一份焦点。读档、离场、选择确认时立即放弃。</summary>
    private static Walk watched;
    private static float watchedSince;

    /// <summary>只对最近绘制过的路人命中。脚点和身体共用一条竖直线段，重叠时原版同距优先。</summary>
    private static Walk Pick(Vector2 point, Actor original)
    {
        if (!MapBox.isRenderGameplay()) return null;
        float best = original == null ? .64f : Math.Min(.64f, Distance(point, original.current_position));
        Walk selected = null;
        int x = Mathf.FloorToInt(point.x), y = Mathf.FloorToInt(point.y);
        for (int column = x - 1; column <= x + 1; column++)
        for (int line = y - 2; line <= y + 1; line++)
        {
            var tile = World.world.GetTile(column, line);
            var city = tile?.zone?.city;
            if (city == null || !city.isAlive() || !streets.TryGetValue(city.data, out var district) ||
                !district.At.TryGetValue(tile.tile_id, out var candidates)) continue;
            foreach (var walk in candidates)
            {
                if (walk.Inside || walk.Row.People == 0 || walk.LastDraw < Time.frameCount - 2 || walk.Retired) continue;
                float d = Distance(point, walk.Position);
                if (d >= best) continue;
                selected = walk;
                best = d;
            }
        }
        return selected;

        static float Distance(Vector2 cursor, Vector2 foot)
        {
            Vector2 delta = cursor - foot;
            delta.y -= Mathf.Clamp(delta.y, 0, .72f);
            return delta.sqrMagnitude;
        }
    }

    /// <summary>悬停只读脚点，停留后保护行程，暂停时也允许挑选。</summary>
    internal static bool Observe(Vector2 point, Actor original, out Vector2 foot, out float scale)
    {
        var walk = Pick(point, original);
        foot = default;
        scale = 1;
        if (watched != walk)
        {
            watched = walk;
            watchedSince = Time.unscaledTime;
        }
        if (walk == null) return false;
        foot = walk.Position;
        scale = walk.Size;
        if (Time.unscaledTime - watchedSince >= .3f)
            walk.ProtectedUntil = World.world.getCurWorldTime() + 5;
        return true;
    }

    /// <summary>只在同一行程第一次看清时取名。预览与正式恢复共用一份资料。</summary>
    private static string ResidentName(Walk walk)
    {
        if (!string.IsNullOrEmpty(walk.Name)) return walk.Name;
        if (!string.IsNullOrEmpty(walk.Row.Identity))
            walk.Name = JsonConvert.DeserializeObject<ActorData>(walk.Row.Identity, JsonHelper.read_settings)?.name;
        if (string.IsNullOrEmpty(walk.Name))
            walk.Name = Patch.PatchNameGenerator.ResidentName(walk.Model, walk.Seed) ??
                walk.Model.generateName(MetaType.Unit, walk.Seed, walk.Model.data.sex);
        return walk.Name;
    }

    /// <summary>沿原版读回入口还原已出生的个人，不生成装备、出生事件或成就。</summary>
    private static Actor RestoreWalker(City city, Walk walk, WorldTile tile, int year)
    {
        var model = walk.Model;
        if (model?.data == null || !model.isAlive()) return null;
        var data = new ActorData
        {
            id = World.world.map_stats.getNextId("unit"), asset_id = walk.Row.Species,
            x = tile.x, y = tile.y, created_time = World.world.getCurWorldTime(),
            age_overgrowth = Math.Max(0, year - walk.Row.Year), name = ResidentName(walk),
            saved_traits = World.world.subspecies.get(walk.Row.Subspecies).getActorBirthTraits().getTraitsAsStrings(),
            subspecies = walk.Row.Subspecies, civ_kingdom_id = city.kingdom.id,
            culture = city.culture?.id ?? -1, religion = city.religion?.id ?? -1, language = city.language?.id ?? -1,
            sex = model.data.sex, head = model.data.head, phenotype_index = model.data.phenotype_index,
            phenotype_shade = model.data.phenotype_shade, health = 1
        };
        var actor = World.world.units.loadObject(data);
        if (actor == null) return null;
        // 沿用原版出生和成年特质池，只使用本人种子选择，重复显化沿用个人存档。
        uint seed = walk.Seed;
        void Develop(List<ActorTrait> pool, int count)
        {
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                seed = Mix(seed, walk.Row.Year, i);
                var trait = pool[(int)(seed % pool.Count)];
                if (actor.asset.traits_ignore?.Contains(trait.id) == true || trait.acquire_grow_up_sapient_only && !actor.isSapient()) continue;
                actor.addTrait(trait);
            }
        }
        Develop(AssetManager.traits.pot_traits_birth, actor.subspecies.getAmountOfRandomMutationsActorTraits());
        if (actor.isAdult()) Develop(AssetManager.traits.pot_traits_growup, (int)(seed % 3));
        actor.updateStats();
        actor.setHealth(actor.getMaxHealth());
        actor.setStamina(actor.getMaxStamina());
        actor.setMana(actor.getMaxMana());
        actor.setNutrition(Math.Max(0, actor.getMaxNutrition() - walk.Row.Shortfall));
        actor.timer_action = 0;
        return actor;
    }

    /// <summary>只有原版实际请求人物信息时才交接。暂停和播放都交给同一个人物提示。</summary>
    internal static bool DescribeResident()
    {
        var person = watched;
        if (person == null || person.Retired || person.Inside || person.Model?.data == null ||
            person.LastDraw < Time.frameCount - 2 || !person.Model.isAlive() || person.Tile.zone?.city is not { } city ||
            !PlayerConfig.optionBoolEnabled("tooltip_units") || !MapBox.isRenderGameplay()) return false;
        if (Time.unscaledTime - watchedSince < .3f) return true;
        if (lastVisitFrame != Time.frameCount && MakeRoom() &&
            Reveal(city, person, person.Row, Activation.Observation) is { } actor)
        {
            UnitSelectionEffect.setLastActor(actor);
            return false;
        }
        return true;
    }

    /// <summary>原版取消地图指向时也撤掉路人提示，保留个人短期观察记忆。</summary>
    internal static void LeaveCursor() => watched = null;

    /// <summary>磁铁只拾取实际扫过的室外个人。原版接管后的抛落沿用同一套物理。</summary>
    internal static Actor Lift(WorldTile tile)
    {
        if (tile?.zone?.city is not { } city || !streets.TryGetValue(city.data, out var district) ||
            !district.At.TryGetValue(tile.tile_id, out var candidates)) return null;
        foreach (var walk in candidates)
            if (!walk.Inside && !walk.Retired && walk.LastDraw >= Time.frameCount - 2 && walk.Model?.asset.can_be_moved_by_powers == true)
                return Reveal(city, walk, walk.Row);
        return null;
    }

    /// <summary>确认单人指令时优先沿用已交接的实体。</summary>
    internal static Actor Select(Vector2 point, Actor original)
    {
        var walk = Pick(point, original);
        return walk == null ? original : Reveal(walk.Tile.zone.city, walk, walk.Row) ?? original;
    }

    /// <summary>接续最近的一段移动或剩余工作动作。真实伤势已在名册交割时恢复。</summary>
    private static void ContinueJourney(Actor actor, Walk walk, bool visiting)
    {
        double now = World.world.getCurWorldTime();
        if (!string.IsNullOrEmpty(walk.Name) && string.IsNullOrEmpty(walk.Row.Identity))
            actor.setName(walk.Name, pTrack: false);
        if (walk.BurnUntil > now) actor.addStatusEffect("burning", (float)(walk.BurnUntil - now), pColorEffect: false);
        if (walk.Row.PoisonTicks > 0) actor.addStatusEffect("poisoned", walk.Row.PoisonTicks);
        if (walk.Row.SlowedUntil > now) actor.addStatusEffect("slow", (float)(walk.Row.SlowedUntil - now));
        if (visiting || walk.Inside || actor.isFighting() || actor.isInMagnet()) return;
        if (walk.Walking && walk.To != null)
        {
            var next = walk.To;
            if (walk.Phase == Journey.Return && walk.WayBack.Count > 0) next = walk.WayBack[0];
            else if (walk.Phase != Journey.Flee && streets.TryGetValue(actor.city.data, out var district))
            {
                for (int i = 0; i < 32; i++)
                {
                    var further = district.Network.Next(next, walk.Goal);
                    if (further == null || further == next || !Open(actor.city, further)) break;
                    next = further;
                }
            }
            if (next != null && next != actor.current_tile && Open(actor.city, next)) actor.goTo(next);
        }
        else if (walk.RestUntil > now && walk.Phase is Journey.Work or Journey.Return)
        {
            actor.timer_action = (float)(walk.RestUntil - now);
            if (walk.Task != Errand.Walk)
                ActorActions.Play(actor, ActorActionId.Work, ActorActionSource.Activity, duration: actor.timer_action);
        }
    }
}
