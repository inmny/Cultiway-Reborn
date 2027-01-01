using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>在原地唤回近期战死的同国或同盟人物。</summary>
internal static class ReviveAllyV4
{
    /// <summary>正式编号。</summary>
    private const string Id = "v4.revive_ally";
    /// <summary>单次复活的灵力消耗。</summary>
    private const float Cost = 28f;
    /// <summary>施术者到战死位置的最大距离。</summary>
    private const float Range = 14f;
    /// <summary>点选尸体附近地面时允许的偏差。</summary>
    private const float PickRadius = 1.6f;
    /// <summary>战死记录保留的游戏秒数。</summary>
    private const float DeathWindow = 24f;
    /// <summary>成功后火种升起并化成余烬的时间。</summary>
    private const float Afterglow = .88f;

    /// <summary>当前世界中等待唤回的人物，以原版人物编号索引。</summary>
    private static readonly Dictionary<long, Fallen> deaths = new();
    /// <summary>只唤醒到期遗留。相同期限由永久编号决定先后。</summary>
    private static readonly Core.ActorAI.DecisionSpace deadlines = new();
    /// <summary>有未交割的个人收益时，接收人暂缓交给普通城册。</summary>
    private static readonly Dictionary<long, int> recipients = new();

    /// <summary>在人物操控技能栏选择回生，再点选战死位置附近的地面。</summary>
    internal static BasicSpellDefinition Definition { get; } = new(Id, "Cultiway.SkillV4.ReviveAlly",
        "element_root/wood", Cost, Range, PickRadius, Start, ActiveAbilityTargetMode.Point)
    {
        AimRule = static (caster, aim) => Find(caster, aim) != null,
        AlsoCheckDefaultAim = true,
        PayOnEffect = true,
        Role = BasicSpellRole.Support,
        AiWeight = static (_, _) => 0,
    };

    /// <summary>在尸体所在格聚拢火种，唤回后才报告人物已返回。</summary>
    internal static SpellRecipe Recipe { get; } = new(new ReturnShape())
    {
        Gesture = SpellGesture.Revive,
        Origin = SpellOrigins.AtSlot,
        Trajectory = SpellTrajectories.Still,
        Windup = .66f,
        Duration = .025f,
        Effects = [new(SpellEventKind.Expired, Raise, SpellRepeat.OncePerPart, emits: SpellEventKind.Arrived)],
    };

    /// <summary>与回生共用唯一的战死记录。轮转时以施术者自己的岁数换取亡者的余年。</summary>
    internal static (BasicSpellDefinition, string, SpellRecipe) Rebirth(string key, string material)
    {
        var declaration = new BasicSpellDefinition("v4."+key, "Cultiway.SkillV4."+key, "element_root/neg",
            Cost,Range,PickRadius,ActiveAbilityTargetMode.Point)
        {
            AimRule = Definition.AimRule, AlsoCheckDefaultAim = true, PayOnEffect = true,
            Role = BasicSpellRole.Support, AiWeight = static (_, _) => 0
        };
        var recipe = Recipe.Copy();
        recipe.Effects = [new(SpellEventKind.Expired, e=>Raise(e,12), SpellRepeat.OncePerPart, emits: SpellEventKind.Arrived)];
        return (declaration,material,recipe);
    }

    /// <summary>一次已发生的死亡与从原版对象脱离的人物资料。</summary>
    internal sealed class Fallen
    {
        /// <summary>原人物与国家的稳定编号。</summary>
        public long Id, KingdomId;
        /// <summary>原格号，仍然在主图。</summary>
        public int Tile;
        /// <summary>按已还原的主图坐标定位。</summary>
        internal Vector3 Point => World.world.tiles_list[Tile].posV3;
        /// <summary>所属世界绝对期限，读档不重开窗口。</summary>
        public double Until;
        /// <summary>只保留回生需要的原人物资料，不复制库存。</summary>
        public JObject Snapshot;
        /// <summary>同一死亡待交付的身体份额。</summary>
        public Remains Body;
        /// <summary>旧演员释放后才能回生。</summary>
        internal bool Released;
    }

    /// <summary>一份待决资料同时保留回生资格和对应遗留，旧档没有待决记录。</summary>
    internal sealed class Pending
    {
        /// <summary>没有待决条目时整个保存段省略。</summary>
        public List<Fallen> Entries = new();
    }

    /// <summary>只序列化仍有效的回生与交割权。</summary>
    internal static Pending SavePending() => deaths.Count == 0 ? null : new Pending { Entries = new(deaths.Values) };

    /// <summary>同号活人、损坏的地点或身份不能重复交割。</summary>
    internal static void LoadPending(Pending pending)
    {
        Clear();
        foreach (var entry in pending.Entries)
        {
            if (entry?.Body == null || entry.Body.Source != entry.Id || entry.Body.Space != 0 ||
                entry.Id <= 0 || entry.Snapshot == null || (long?)entry.Snapshot["id"] != entry.Id ||
                !double.IsFinite(entry.Until) || entry.Tile < 0 || entry.Tile >= World.world.tiles_list.Length ||
                deaths.ContainsKey(entry.Id) || World.world.units.get(entry.Id)?.isAlive() == true)
            {
                ModClass.I.WorldSaves.LastReport.Skip("fallen", "待决遗留", "身份、位置或回生资料不符");
                continue;
            }
            entry.Released = true;
            Remember(entry);
        }
    }

    /// <summary>仍能读取人物归属时留存资料，死亡是否成功由原版调用结束后确认。</summary>
    /// <param name="actor">受到致命伤的人物。</param>
    /// <param name="attack">原版登记的致命伤类型。</param>
    internal static Fallen Capture(Actor actor, AttackType attack)
    {
        if (!GeneralSettings.EnableSkillSystems || !MapBox.isRenderGameplay() ||
            actor.data == null || !actor.isAlive() || actor.hasHealth() ||
            !actor.isSapient() || actor.kingdom?.isCiv() != true || actor.current_tile == null ||
            actor.attackedBy == null || actor.attackedBy == actor ||
            attack is not (AttackType.Weapon or AttackType.Other or AttackType.Fire or
                AttackType.Acid or AttackType.Explosion or AttackType.Water)) return null;

        actor.prepareForSave();
        JObject snapshot = JObject.FromObject(actor.data, JsonHelper.writer);
        snapshot.Remove(nameof(ActorData.saved_items));
        snapshot.Remove(nameof(ActorData.inventory));
        return new Fallen
        {
            Id = actor.id, KingdomId = actor.kingdom.id, Tile = actor.current_tile.tile_id,
            Until = World.world.getCurWorldTime() + DeathWindow, Snapshot = snapshot
        };
    }

    /// <summary>实际死亡才进入回生窗口。</summary>
    /// <param name="fallen">原版死亡前采集的人物资料。</param>
    internal static void Remember(Fallen fallen)
    {
        deaths.Add(fallen.Id, fallen);
        deadlines.Schedule(fallen.Id, fallen.Until);
        long recipient = fallen.Body.Receiver;
        if (recipient <= 0) return;
        recipients.TryGetValue(recipient, out int count);
        recipients[recipient] = count + 1;
    }

    /// <summary>交付与回生后撤销临时占用。</summary>
    internal static bool Waiting(long person) => recipients.ContainsKey(person);

    /// <summary>回生和到期竞争同一个记录。先失效再交付，拒绝重入或旧施法。</summary>
    private static bool Take(Fallen fallen)
    {
        if (!deaths.TryGetValue(fallen.Id, out var current) || current != fallen) return false;
        deaths.Remove(fallen.Id);
        deadlines.Remove(fallen.Id);
        long recipient = fallen.Body.Receiver;
        if (recipient > 0 && --recipients[recipient] == 0) recipients.Remove(recipient);
        return true;
    }

    /// <summary>原版已移除并清理人物后才允许唤回。</summary>
    /// <param name="id">刚完成清理的人物编号。</param>
    internal static void Release(long id)
    {
        if (deaths.TryGetValue(id, out Fallen fallen)) fallen.Released = true;
    }

    /// <summary>按游戏时间清除过期的资料，暂停游戏时保留剩余时间。</summary>
    internal static void Prune()
    {
        if (deaths.Count == 0) return;
        double now = World.world.getCurWorldTime();
        while (deadlines.Take(now, out long id))
        {
            if (deaths.TryGetValue(id, out var entry) && Take(entry)) entry.Body.Release();
        }
    }

    /// <summary>换世界或读档时清除死亡资料及尚未生效的请求。</summary>
    internal static void Clear()
    {
        deaths.Clear();
        deadlines.Clear();
        recipients.Clear();
    }

    /// <summary>在点选半径内选最近的友方记录，重合时优先最近一次死亡。</summary>
    private static Fallen Find(Actor caster, in ActiveAbilityTarget aim)
    {
        Fallen selected = null;
        float nearest = PickRadius * PickRadius;
        foreach (Fallen fallen in deaths.Values)
        {
            float distance = ((Vector2)(fallen.Point - aim.Position)).sqrMagnitude;
            if (distance > nearest || !CanRaise(caster, aim, fallen)) continue;
            if (distance == nearest && selected != null &&
                (fallen.Until < selected.Until || fallen.Until == selected.Until && fallen.Id > selected.Id)) continue;
            nearest = distance;
            selected = fallen;
        }
        return selected;
    }

    /// <summary>在受理和生效时都核对原人物已回收、关系仍有效、原地仍可站立。</summary>
    private static bool CanRaise(Actor caster, in ActiveAbilityTarget aim, Fallen fallen)
    {
        MapBox map = World.world;
        if (map == null || ModClass.I.SubWorldManager.IsAway(caster) || !fallen.Released || fallen.Until <= map.getCurWorldTime() ||
            !deaths.TryGetValue(fallen.Id, out Fallen current) || current != fallen ||
            map.units.get(fallen.Id) != null || caster.id == fallen.Id ||
            ((Vector2)fallen.Point - caster.current_position).sqrMagnitude > Range * Range) return false;

        // 玩家操控时的临时攻击阵营不能替代人物的真实国家。
        Kingdom source = caster.kingdom;
        Kingdom ally = map.kingdoms.get(fallen.KingdomId);
        if (source?.isCiv() != true || ally == null || !ally.isAlive() || source.isEnemy(ally)) return false;
        if (source != ally && (source.getAlliance() is not { } alliance || alliance != ally.getAlliance()))
            return false;

        WorldTile tile = map.GetTile((int)fallen.Point.x, (int)fallen.Point.y);
        return tile != null && tile.Type.ground && !tile.Type.block && tile.top_type?.wall != true &&
               aim.WorldScope?.IsValid() != false && aim.WorldScope?.Allows(Id, tile) != false;
    }

    /// <summary>将这次施放固定到受理时所选的战死位置和人物。</summary>
    private static PixelWorldCast Start(PixelWorldCastInput input, ActiveAbilityTarget aim)
    {
        return WorldSpellCast.Create(Id, Recipe, input.Source, aim);
    }

    /// <summary>预留灵力，恢复同一人物，并在确认存活后扣费和报告。</summary>
    private static void Raise(SpellEffectContext effect) => Raise(effect,0);

    /// <summary>先确认回生，再作等量年龄转移。真实年月、关系、角色编号和装备均不重造。</summary>
    private static void Raise(SpellEffectContext effect,int maximum)
    {
        if (effect.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.Revive(effect);
            return;
        }
        var cast = (WorldSpellCast)effect.World;
        if (effect.Part.Step.Shape is not ReturnShape { Target: { } fallen } ||
            !CanRaise(cast.Caster, cast.Order, fallen)) return;
        Actor actor = null;
        if (!cast.ConfirmEffect(effect.Part, () => (actor = Restore(fallen)) != null)) return;
        if (maximum > 0 && cast.PresentAuthor is { data: not null } donor)
        {
            int count = Math.Min(maximum,Math.Max(0,actor.getAge()-18));
            actor.data.age_overgrowth -= count;
            donor.data.age_overgrowth += count;
            actor.data.set("cw.return.debt", count);
        }
        effect.Emit(new SpellEvent(SpellEventKind.Arrived, SpatialActorPose.Foot(actor), actor.id, actor.getHealth()));
    }

    private static Actor Restore(Fallen fallen)
    {
        ActorData data = fallen.Snapshot.ToObject<ActorData>(JsonHelper.reader);
        data.health = 1;
        data.died_time = 0d;
        data.transportID = -1;
        data.homeBuildingID = -1;
        data.plot = -1;
        data.removeFlag(ContentActorDataKeys.IsFlying_flag);
        data.get(WorldSaveCoordinator.ActorDataKey, out string saved, "");
        if (!string.IsNullOrEmpty(saved))
        {
            // 战死者重新站在原版地面，不沿用旧模型承托和待恢复的精确位置。
            JObject modData = JObject.Parse(saved);
            (modData["sections"] as JObject)?.Remove("position");
            data.set(WorldSaveCoordinator.ActorDataKey, modData.ToString(Formatting.None));
        }

        // 原版载入过程中若触发其他回调，同一次死亡已不能再次被认领。
        if (!Take(fallen)) { data.Dispose(); return null; }
        Actor actor = World.world.units.loadObject(data);
        if (actor == null)
        {
            data.Dispose();
            Remember(fallen);
            return null;
        }
        if (!actor.isAlive() || actor.id != fallen.Id) return null;

        actor.setHealth(Mathf.Max(1, actor.getMaxHealthPercent(.35f)));
        return actor;
    }

    /// <summary>以尸体所在格为中心聚拢余火，生效时才点亮回生火种。</summary>
    private sealed class ReturnShape(Fallen target = null) : SpellShape, IWorldSpellResolvedAim
    {
        internal Fallen Target { get; } = target;

        public SpellShape ResolveAim(Actor caster, in ActiveAbilityTarget order, out Vector3 point)
        {
            Fallen found = Find(caster, order);
            point = found?.Point ?? default;
            return found == null ? null : new ReturnShape(found);
        }

        /// <summary>仅检查复活格，不沿画面的光晕扩大地图范围。</summary>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.04f, .04f, .02f), frame.Forward, false);

        /// <summary>蓄势只显示低亮的收拢画面。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                world.UseArt(frame.Seed, static root => new ReturnArt(root)).Gather(frame.Position, frame.Progress);
        }

        /// <summary>等待原版恢复结果，空放时画稿会自然清走。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush) { }

        /// <summary>实际站起的人物脚下点亮主火种。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Arrived || brush is not WorldSpellBrush world) return;
            Vector3 point = result.Point;
            var art = world.UseArt(frame.Seed, static root => new ReturnArt(root));
            world.KeepArt(frame.Seed, Afterglow, age => art.Light(point, age));
        }
    }

    /// <summary>低处的余火向内收拢，站起时绽成向上翻开的金色火种。</summary>
    private sealed class ReturnArt(Transform root) : IDisposable
    {
        /// <summary>脚下的炉影和散开的暗色火块。</summary>
        private readonly PixelWorldCanvas ground = new(root, "回生 · 炉影", RenderSortingLayerNames.Objects_4, -91,
            64, 64, 10f);
        /// <summary>浮出地面的火种以及最后散开的亮屑。</summary>
        private readonly PixelWorldCanvas flame = new(root, "回生 · 火种", RenderSortingLayerNames.EffectsTop_5, 1,
            64, 64, 10f);

        /// <summary>将几块低亮余火依次收向尸体所在格。</summary>
        internal void Gather(Vector3 point, float progress)
        {
            ground.Place(point, false);
            ground.Clear();
            ground.Disc(new Vector2(32, 32), 8f, 4f, "#16182B", .6f * progress);
            for (int i = 0; i < 8; i++)
            {
                float phase = Mathf.Clamp01((progress - i * .035f) * 1.5f);
                float angle = Mathf.PI * .25f * i;
                Vector2 centre = new(32f + Mathf.Cos(angle) * Mathf.Lerp(15f, 3f, phase),
                    32f + Mathf.Sin(angle) * Mathf.Lerp(8f, 2f, phase));
                ground.Box(centre.x - 1f, centre.y, 3f, 2f, "#493A61", phase);
                ground.Box(centre.x, centre.y, 1f, 1f, "#92BBAC", phase);
            }
            ground.Publish();
        }

        /// <summary>从确认过的脚点抬高亮芯，两侧稍迟翻开并散成亮屑。</summary>
        internal void Light(Vector3 point, float age)
        {
            float t = Mathf.Clamp01(age / Afterglow);
            float fade = 1f - t;
            float spread = 1f - fade * fade * fade;
            ground.Place(point, false);
            ground.Clear();
            ground.Disc(new Vector2(32, 32), 8f + 9f * spread, 4f + 4f * spread, "#241F40", .88f * fade);
            ground.Disc(new Vector2(32, 32), 5f + 4f * spread, 2f + 2f * spread, "#C99862", fade * fade);
            ground.Publish();

            flame.Place(point, false);
            flame.Clear();
            float tip = 28f - 20f * spread;
            float shoulder = 3f + 7f * spread;
            flame.Poly("#4F3D63", fade, new(32f, 35f), new(30f - shoulder, 27f),
                new(31f - shoulder, 21f - 7f * spread), new(32f, tip), new(34f + shoulder, 24f), new(34f, 31f));
            flame.Poly("#E5AC65", fade, new(32f, 33f), new(33f - shoulder * .7f, 25f),
                new(32f, tip + 2f), new(30f + shoulder * .7f, 24f), new(34f, 29f));
            flame.Poly("#FFF1BB", fade * fade, new(32f, 31f), new(30f, 25f),
                new(32f, tip + 4f), new(34f, 24f));
            for (int i = 0; i < 6; i++)
            {
                float motion = Mathf.Clamp01((t - .09f * (i % 3)) * 1.28f);
                float x = 32f + (i % 2 == 0 ? -1f : 1f) * (4f + (7f + i) * motion);
                float y = 29f - (17f + i) * motion + 10f * motion * motion;
                flame.Box(x, y, 2f, 2f, i % 2 == 0 ? "#FFE799" : "#A5E0B3", (1f - motion) * spread);
            }
            flame.Publish();
        }

        /// <summary>结束或换世界时释放两层画稿。</summary>
        public void Dispose()
        {
            ground.Dispose();
            flame.Dispose();
        }
    }
}
