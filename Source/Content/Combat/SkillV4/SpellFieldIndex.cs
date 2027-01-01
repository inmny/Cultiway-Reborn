using System.Collections.Generic;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>只登记实际落地的法域。主线程按附近地块查找，脉冲沿用原域的实时覆盖。</summary>
internal sealed partial class SpellFieldIndex
{
    /// <summary>借势所需的场地、身份和任务边界。选招时还没有正式施法，不能为探路先建法体。</summary>
    internal readonly struct Search
    {
        internal readonly SubWorldCombat Local;
        internal readonly SubWorldCombat.Fighter LocalCaster;
        internal readonly Actor Caster;
        internal readonly Kingdom Side;
        internal readonly long AuthorId;
        internal readonly WorldSpellCast Cast;
        private readonly ConstructionWorldScope scope;
        private readonly string ability, follow;

        internal Search(WorldSpellCast cast, string permission) : this()
        {
            Cast = cast;
            Caster = cast.Caster;
            Local = cast.Local;
            LocalCaster = cast.LocalCaster;
            Side = cast.Side;
            AuthorId = cast.AuthorId;
            ability = permission;
            scope = cast.Order.WorldScope;
        }

        internal Search(Actor actor, Kingdom side, ConstructionWorldScope bounds, string sourceId, string followId) : this()
        {
            Caster = actor;
            AuthorId = actor.id;
            Side = side ?? actor.kingdom;
            scope = bounds;
            ability = sourceId;
            follow = followId;
        }

        internal Search(SubWorldCombat room, SubWorldCombat.Fighter actor) : this()
        {
            Local = room;
            LocalCaster = actor;
        }

        internal bool Open => Cast?.Ended != true && scope?.IsValid() != false;
        internal bool Allows(Vector2 point) => Local?.Contains(point) ??
            Allows(World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)));
        internal bool Allows(WorldTile tile) => Cast != null ? Cast.Allows(tile, ability) :
            tile != null && (scope == null || scope.Allows(ability, tile) &&
                (follow == null || scope.Allows(follow, tile)));
    }

    /// <summary>随地面法域一起归属当前场地的时间区域。</summary>
    internal readonly TimeStopV4.Areas Stops = new();
    internal static SpellFieldIndex Main => Visuals.PixelFx.PixelWorldCast.Main.Fields;

    // 主图没有洞天固定步的身体快照。只保留本轮和上一轮进入法体粗查的对象，所有阵位共用。
    private Dictionary<long, Vector3> previousFeet = new(), currentFeet = new();
    private double sampledAt = double.NegativeInfinity;

    internal void BeginFrame(double time)
    {
        if (time == sampledAt) return;
        sampledAt = time;
        (previousFeet, currentFeet) = (currentFeet, previousFeet);
        currentFeet.Clear();
    }

    /// <summary>瞬移和换层没有中间运动，下一次粗查从新脚点开始。</summary>
    internal void ForgetFoot(long id)
    {
        previousFeet.Remove(id);
        currentFeet.Remove(id);
        if (this != Main) return;
        foreach (var item in Crafting.InscribedDevices.Active)
            if (!item.IsNull && item.TryGetComponent(out Crafting.InscribedDevice d))
                d.Field?.Motion?.Forget(id);
    }

    internal Vector3 PreviousFoot(Actor actor, Vector3 foot)
    {
        currentFeet[actor.id] = foot;
        return previousFeet.TryGetValue(actor.id, out var previous) ? previous : foot;
    }

    /// <summary>只访问当前分区，重叠阵位取最危险的一片。实际命中仍由各自的地面节拍决定。</summary>
    internal float CostAt(Actor actor, Vector2 foot)
    {
        if (blocks.Count == 0 || !blocks.TryGetValue(new Vector2Int(Mathf.FloorToInt(foot.x / BlockSize),
                Mathf.FloorToInt(foot.y / BlockSize)), out var nearby)) return 0f;
        float cost = 0f;
        foreach (var entry in nearby)
        {
            if (!entry.Active || !entry.Field.HasCellAt(foot)) continue;
            float value = entry.CostFor(actor);
            if (value > 0f) return Cover(actor,foot)==null ? value : value*.55f;
            cost = Mathf.Min(cost, value);
        }
        return cost;
    }
    /// <summary>每八格共用一个查询区。</summary>
    private const int BlockSize = 8;
    /// <summary>按地块查找可能覆盖该处的法域。</summary>
    private readonly Dictionary<Vector2Int, List<Entry>> blocks = new();
    /// <summary>按本次施放回收它的全部法域。</summary>
    private readonly Dictionary<WorldSpellCast, List<Entry>> casts = new();
    /// <summary>不同阵位各有编号，同一法域的所有分片共用一个编号。</summary>
    private long nextId;

    /// <summary>保留实际落地的那一份法域，离场后旧寄印不会转到同格的新法域。</summary>
    /// <param name="cast">法域所属施放。</param>
    /// <param name="part">本次生效的阵位。</param>
    /// <param name="field">实时覆盖。</param>
    /// <param name="materials">地面作用声明的可借性质，首项为主材质。</param>
    internal sealed class Entry(WorldSpellCast cast, SpellInstance part, GroundCoverageV4.Field field, string[] materials)
    {
        /// <summary>原施放的独立阵位。</summary>
        internal readonly SpellInstance Part = part;
        /// <summary>脉冲直接更新的地格。</summary>
        internal readonly GroundCoverageV4.Field Field = field;
        /// <summary>本次法域编号。</summary>
        internal readonly long Id = ++cast.Fields.nextId;
        /// <summary>仅用于借势，不作为导电水等世界材料登记。</summary>
        internal readonly string[] Materials = materials;
        /// <summary>原人物离场时仍可判断法域归属。</summary>
        private readonly long owner = cast.LocalCaster?.Id ?? cast.AuthorId;
        /// <summary>独立生效后保留原攻击阵营。</summary>
        private readonly Kingdom kingdom = cast.AttackKingdom ?? cast.Caster?.kingdom;
        /// <summary>只遍历查询区内的取样点。每片保留自己的传播起点，远处分片无需参与查询。</summary>
        internal readonly Dictionary<Vector2Int, List<(GroundCoverageV4.Field Piece, GroundCoverageV4.Site Site)>> Blocks = new();
        /// <summary>移除时使调用方已持有的地格同时失效。</summary>
        internal bool Removed;
        /// <summary>原施放、阵位、任务边界及对应地面仍然存在。</summary>
        internal bool Active => !Removed && !cast.Ended && !Part.Ended && cast.Ground(Part.Step.Index) == Field &&
                                cast.Order.WorldScope?.IsValid() != false;

        /// <summary>危险区域和有益区域沿用实际施法阵营。</summary>
        internal float CostFor(Actor actor)
        {
            if (Part.Step.Shape is not GroundAreaV4.AreaShape area) return 0f;
            if (cast.Local != null)
            {
                var body = cast.Local.FindPerson(actor.id);
                if (body == null) return 0f;
                bool ally = cast.LocalCaster.Allied(body);
                return area.Friendly ? ally && body.Health < body.Maximum ? -2.5f : 0f : ally ? 0f : 8f;
            }
            if (area.Friendly)
                return actor.getHealth() < actor.getMaxHealth() && cast.Caster?.data?.id == owner &&
                    SkillTargetRelationResolver.IsFriendly(cast.Caster, actor, kingdom) ? -2.5f : 0f;
            if (OwnedBy(actor)) return 0f;
            return new CombatTargeting.CastEnemies(owner, kingdom).Matches(actor) ? 8f : 0f;
        }

        internal bool OwnedBy(Actor actor) => cast.Local != null
            ? cast.LocalCaster.Active && cast.LocalCaster.Person == actor : cast.Caster == actor && owner == actor.id;

        /// <summary>本人前招可用。人物离场后按落地时的阵营判断，避免把回收后的人物当作原主。</summary>
        /// <param name="world">寻找法域的施放。</param>
        internal bool Friendly(in Search world)
        {
            if (world.Local != null) return world.Local == cast.Local && world.LocalCaster.Allied(cast.LocalCaster);
            Actor caster = world.Caster;
            if (cast == world.Cast || owner != 0 && world.AuthorId == owner) return true;
            Kingdom side = world.Side;
            if (side == null || kingdom == null || side.isEnemy(kingdom)) return false;
            Actor source = cast.Caster;
            if (caster != null && source?.data != null && source.id == owner && source.isAlive() &&
                SkillTargetRelationResolver.HasHostileRelation(caster, source, side)) return false;
            return side == kingdom || side.getAlliance() is { } alliance && alliance == kingdom.getAlliance();
        }
    }

    /// <summary>可跨拍持有的实际取样点。出手前应再读一次有效性。</summary>
    /// <param name="entry">原法域。</param>
    /// <param name="point">原法域在这一格的取样位置。</param>
    /// <param name="material">实际借用的性质，寄印使用主材质。</param>
    internal readonly struct Site(Entry entry, Vector3 point, string material)
    {
        /// <summary>实际落点，窄条不强行换成格心。</summary>
        internal readonly Vector3 Point = point;
        /// <summary>所属法域编号。</summary>
        internal long Id => entry?.Id ?? 0;
        /// <summary>原地面作用提供的材质。</summary>
        internal readonly string Material = material;
        /// <summary>原域有效且这一格仍能从原分片起点到达。</summary>
        internal bool Active => entry != null && entry.Active && entry.Field.StillCovers(Point);
    }

    /// <summary>只查本人已经铺下且仍实际覆盖目标脚点的同类地面。</summary>
    internal bool Covers(Actor caster, SpellShape shape, Vector2 point)
    {
        var key = Vector2Int.FloorToInt(point / BlockSize);
        if (!blocks.TryGetValue(key, out var nearby)) return false;
        foreach (var entry in nearby)
            if (entry.OwnedBy(caster) && entry.Part.Step.Shape == shape && entry.Active && entry.Field.HasCellAt(point)) return true;
        return false;
    }

    /// <summary>创法只需确认这种材质有地面作用提供。</summary>
    /// <param name="material">需要借用的材质。</param>
    internal static bool Supports(string material) => GroundAreaV4.Supports(material);

    /// <summary>首次落地按各分片可能经过的格子登记一次，扩张和墙体变化无需重建索引。</summary>
    /// <param name="world">本次施放。</param>
    /// <param name="part">实际落地的阵位。</param>
    /// <param name="field">原域覆盖。</param>
    /// <param name="materials">这份作用实际提供的性质。</param>
    internal void Register(WorldSpellCast world, SpellInstance part, GroundCoverageV4.Field field, string[] materials)
    {
        var entry = new Entry(world, part, field, materials);
        if (field.Pieces == null) Include(field);
        else foreach (var piece in field.Pieces) Include(piece);
        if (entry.Blocks.Count == 0) return;

        if (!casts.TryGetValue(world, out var entries)) casts.Add(world, entries = new());
        entries.Add(entry);
        foreach (var key in entry.Blocks.Keys)
        {
            if (!blocks.TryGetValue(key, out var nearby)) blocks.Add(key, nearby = new());
            nearby.Add(entry);
        }

        void Include(GroundCoverageV4.Field piece)
        {
            var sites = piece.Candidates;
            for (int i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                var key = new Vector2Int(site.Cell.x / BlockSize, site.Cell.y / BlockSize);
                if (!entry.Blocks.TryGetValue(key, out var samples)) entry.Blocks.Add(key, samples = new());
                samples.Add((piece, site));
            }
        }
    }

    /// <summary>先筛附近原域，再按圆内实际地格和当前墙面确认。同一法域的重叠分片只取一次。</summary>
    /// <param name="world">本次查询所属施放。</param>
    /// <param name="centre">查询圆心。</param>
    /// <param name="radius">以地格为单位的半径。</param>
    /// <param name="material">需要借用的材质，空引用表示寄印不限制材质。</param>
    /// <param name="allowEnemy">是否允许借用非友方的法域。</param>
    /// <param name="output">正式出招填写候选，选招时留空，找到第一处可借的地格就返回。</param>
    internal bool Collect(in Search world, Vector2 centre, float radius, string material, bool allowEnemy,
        List<Site> output)
    {
        output?.Clear();
        if (blocks.Count == 0 || !(radius >= 0f) || !world.Open) return false;
        Vector2 extent = Vector2.one * radius;
        Vector2Int low = Vector2Int.FloorToInt(Vector2.Max(Vector2.zero, centre - extent) / BlockSize);
        Vector2Int high = Vector2Int.FloorToInt(Vector2.Min(new Vector2(world.Local?.Grid.Width ?? MapBox.width, world.Local?.Grid.Height ?? MapBox.height), centre + extent) / BlockSize);
        float squared = radius * radius;
        for (int y = low.y; y <= high.y; y++)
        for (int x = low.x; x <= high.x; x++)
        {
            var key = new Vector2Int(x, y);
            if (!blocks.TryGetValue(key, out var nearby)) continue;
            foreach (var entry in nearby)
            {
                if (material != null && System.Array.IndexOf(entry.Materials, material) < 0) continue;
                if (entry.Field.Active.Count == 0 || !entry.Active || !allowEnemy && !entry.Friendly(world)) continue;

                // 八乘八的查询区用一个整数去重。先确认分片可达，再占用该格。
                ulong seen = 0;
                foreach (var (piece, site) in entry.Blocks[key])
                {
                    if ((site.Point - centre).sqrMagnitude > squared) continue;
                    ulong bit = 1UL << (site.Cell.y % BlockSize * BlockSize + site.Cell.x % BlockSize);
                    if ((seen & bit) != 0 || !piece.StillCovers(site.Point) || !world.Allows(site.Point)) continue;
                    if (output == null) return true;
                    seen |= bit;
                    output.Add(new Site(entry, site.Point, material ?? entry.Materials[0]));
                }
            }
        }
        return output?.Count > 0;
    }

    /// <summary>一处地面退场不影响同一次施放的其他阵位。</summary>
    /// <param name="world">原施放。</param>
    /// <param name="part">退场的阵位。</param>
    internal void Expire(WorldSpellCast world, SpellInstance part)
    {
        if (!casts.TryGetValue(world, out var entries)) return;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Part != part) continue;
            Unlink(entries[i]);
            entries.RemoveAt(i);
            if (entries.Count == 0) casts.Remove(world);
            return;
        }
    }

    /// <summary>撤销整次施放时一并解除登记。</summary>
    /// <param name="world">结束的施放。</param>
    internal void Remove(WorldSpellCast world)
    {
        if (!casts.TryGetValue(world, out var entries)) return;
        foreach (var entry in entries) Unlink(entry);
        casts.Remove(world);
    }

    /// <summary>使旧取样点失效，并回收空查询区。</summary>
    /// <param name="entry">退出的法域。</param>
    private void Unlink(Entry entry)
    {
        entry.Removed = true;
        foreach (var key in entry.Blocks.Keys)
        {
            var nearby = blocks[key];
            nearby.Remove(entry);
            if (nearby.Count == 0) blocks.Remove(key);
        }
    }

    /// <summary>换世界时旧取样点立即失效。</summary>
    internal void Clear()
    {
        Stops.Fields = System.Array.Empty<TimeStopV4.Field>();
        foreach (var entries in casts.Values)
            foreach (var entry in entries) entry.Removed = true;
        casts.Clear();
        blocks.Clear();
        screens.Clear();
        previousFeet.Clear();
        currentFeet.Clear();
        sampledAt = double.NegativeInfinity;
    }
}
