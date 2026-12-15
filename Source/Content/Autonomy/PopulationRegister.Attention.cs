using System;
using Cultiway.Core;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;
using NeoModLoader.General;
using Newtonsoft.Json;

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

    /// <summary>原版悬停提示使用本地姓名和登记资料，第一次看清时命名，显化继承。</summary>
    internal static bool DescribeResident()
    {
        var person = watched;
        if (person == null || person.Retired || person.Inside || person.Model?.data == null ||
            person.LastDraw < Time.frameCount - 2 || !person.Model.isAlive() || person.Tile.zone?.city is not { } city ||
            !PlayerConfig.optionBoolEnabled("tooltip_units") || !MapBox.isRenderGameplay()) return false;
        if (Time.unscaledTime - watchedSince < .3f) return true;
        var row = person.Row;
        if (person.Name == null)
        {
            if (!string.IsNullOrEmpty(row.Identity))
                person.Name = JsonConvert.DeserializeObject<ActorData>(row.Identity, JsonHelper.read_settings)?.name;
            if (string.IsNullOrEmpty(person.Name))
                person.Name = person.Model.generateName(MetaType.Unit, person.Seed, person.Model.data.sex);
        }
        var label = person.Phase == Journey.Flee ? "Flee" : person.Task.ToString();
        int age = Math.Max(0, WorldCalendar.Year(World.world.getCurWorldTime()) - row.Year);
        string type = WorldboxGame.Tooltips.RawTip.id;
        Tooltip.hideTooltip(person, true, type);
        Tooltip.show(person, type, new TooltipData
        {
            tip_name = person.Name,
            tip_description = string.Format(LM.Get("Cultiway.Street.Resident"), city.name, age, LM.Get("Cultiway.Street." + label)),
            tip_description_2 = row.Wounds > 0 ? LM.Get("Cultiway.Street.Wounded") : null,
            tooltip_scale = .7f, is_sim_tooltip = true, sound_allowed = false
        });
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

    /// <summary>确认单人指令时交接，悬停和框选预览始终不创建实体。</summary>
    internal static Actor Select(Vector2 point, Actor original)
    {
        var walk = Pick(point, original);
        return walk == null ? original : Reveal(walk.Tile.zone.city, walk, walk.Row) ?? original;
    }

    /// <summary>接续最近的一段移动或剩余工作动作。真实伤势已在名册交割时恢复。</summary>
    private static void ContinueJourney(Actor actor, Walk walk)
    {
        double now = World.world.getCurWorldTime();
        if (!string.IsNullOrEmpty(walk.Name) && string.IsNullOrEmpty(walk.Row.Identity))
            actor.setName(walk.Name, pTrack: false);
        if (walk.BurnUntil > now) actor.addStatusEffect("burning", (float)(walk.BurnUntil - now), pColorEffect: false);
        if (walk.Row.PoisonTicks > 0) actor.addStatusEffect("poisoned", walk.Row.PoisonTicks);
        if (walk.Row.SlowedUntil > now) actor.addStatusEffect("slow", (float)(walk.Row.SlowedUntil - now));
        if (walk.Inside || actor.isFighting() || actor.isInMagnet()) return;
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
