using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.Combat;

/// <summary>可装在已确认的落地或爆炸上的持续地面词条。</summary>
internal sealed class GroundHazardAffix(string label, float cost, float duration, float first, float interval, float damageRatio, bool fire)
{
    /// <summary>燃烧回应爆炸，第一拍之后按余燃节奏灼伤。</summary>
    internal static readonly GroundHazardAffix Burning = new("燃烧", 2f, 3.2f, .32f, .54f, .22f, true);
    /// <summary>同阵爆区重合时共用火带与灼伤节拍。</summary>
    internal static readonly GroundHazardAffix FireTrail = new("余火带", 2f, 5.2f, .32f, .54f, .22f, true);

    /// <summary>雷区在主闪结束后开始周期放电。</summary>
    internal static readonly GroundHazardAffix Charged = new("雷区", 3f, 3.7f, .55f, .74f, .24f, false);

    /// <summary>实录中的词条名称及附加灵力。</summary>
    internal readonly string Label = label;
    internal readonly float Cost = cost;

    /// <summary>持续时间、第一拍和后续周期，均按世界秒数。</summary>
    internal readonly float Duration = duration, First = first, Interval = interval;

    /// <summary>取原接触伤害的一部分，并按二次伤害结算。</summary>
    internal readonly float DamageRatio = damageRatio;

    /// <summary>选用余火画法，只在可燃的地表留下真实焦痕。</summary>
    internal readonly bool Fire = fire;

    /// <summary>指定词条出现前需要完成的出手数。</summary>
    internal const int RequiredUses = 4;
}

/// <summary>已抵达地面的确定作用，只携带范围、实际归属与原受击数据。</summary>
internal readonly struct CombatGroundHazard(GroundHazardAffix affix, MapBox map, string definition, long castId,
    long source, Kingdom kingdom, long namedTarget, Vector2 centre, Vector2 direction, CombatFootprint shape, float radius,
    GetHitEvent damage, float strength, int seed, ConstructionWorldScope scope, string operation, long fireGroup = 0)
{
    /// <summary>附加词条和本次施放的实录归属。</summary>
    internal readonly GroundHazardAffix Affix = affix;
    internal readonly MapBox Map = map;
    internal readonly string Definition = definition;
    internal readonly long CastId = castId;
    internal readonly long FireGroup = fireGroup == 0 ? castId : fireGroup;

    /// <summary>受击关系和实际接触的地面范围。</summary>
    internal readonly long Source = source, NamedTarget = namedTarget;
    internal readonly Kingdom Kingdom = kingdom;
    internal readonly Vector2 Centre = centre, Direction = direction;
    internal readonly CombatFootprint Shape = shape;
    internal readonly float Radius = radius;

    /// <summary>原受击数据、实际到达地面的强度和本次地块权限。</summary>
    internal readonly GetHitEvent Damage = damage;
    internal readonly float Strength = strength;
    internal readonly int Seed = seed;
    internal readonly ConstructionWorldScope Scope = scope;
    internal readonly string Operation = operation;
}

/// <summary>事件处理先确认实际地块，再把持续作用交给世界里的独立实例。</summary>
internal sealed class CombatGroundHazardSystem : GenericEventSystem<CombatGroundHazard>
{
    /// <summary>只处理当前世界仍获许可的请求。</summary>
    protected override void HandleEvent(CombatGroundHazard request) => CombatGroundHazards.Start(request);
}

/// <summary>用同一批地块处理地面积累和显示，寿命独立于出招和人物控制。</summary>
internal sealed partial class CombatGroundHazards : MonoBehaviour
{
    /// <summary>当前世界的暂时地面区及其更新入口。</summary>
    private static CombatGroundHazards active;
    private readonly List<Area> areas = new();

    /// <summary>清理上一个世界的所有地面区与绘制资源。</summary>
    internal static void Clear()
    {
        if (active == null) return;
        foreach (Area area in active.areas) area.Drawing.Dispose();
        active.areas.Clear();
        foreach (BurningTrail trail in active.trails.Values) trail.Dispose();
        active.trails.Clear();
        Destroy(active.gameObject);
        active = null;
    }

    /// <summary>在原接触事件出队时确定受影响的地块。</summary>
    internal static void Start(CombatGroundHazard request)
    {
        if (request.Map != World.world || request.Scope?.IsValid() == false || request.Strength <= 0f) return;
        if (request.Affix == GroundHazardAffix.FireTrail)
        {
            Host(request.Map).StartTrail(request);
            return;
        }

        int x = Mathf.FloorToInt(request.Centre.x - request.Radius), y = Mathf.FloorToInt(request.Centre.y - request.Radius);
        int width = Mathf.FloorToInt(request.Centre.x + request.Radius) - x + 1;
        int height = Mathf.FloorToInt(request.Centre.y + request.Radius) - y + 1;
        var cells = new bool[width * height];
        int count = 0;
        for (int j = 0; j < height; j++)
        for (int i = 0; i < width; i++)
        {
            Vector2 centre = new(x + i + .5f, y + j + .5f);
            if (request.Shape.DistanceSquared(centre - request.Centre) > request.Radius * request.Radius ||
                !Permitted(request, x + i, y + j)) continue;
            cells[j * width + i] = true;
            count++;
            if (request.Affix.Fire) CombatScorches.Mark(request.Map.GetTileSimple(x + i, y + j), 2);
        }
        if (count == 0) return;

        CombatGroundHazards host = Host(request.Map);
        var area = new Area(request, new GroundHazardDrawing(host.transform, request, x, y, width, height), cells,
            request.Map.getCurWorldTime(), x, y, width, height, count);
        host.areas.Add(area);
        area.Report("开始", EffectEventKind.Active, request.Centre, count);
    }

    /// <summary>同一个世界物体维护余火、放电及其画层。</summary>
    private static CombatGroundHazards Host(MapBox map)
    {
        if (active == null)
        {
            var node = new GameObject("Cultiway.GroundHazards");
            node.transform.SetParent(map.transform, false);
            active = node.AddComponent<CombatGroundHazards>();
        }
        active.enabled = true;
        return active;
    }

    /// <summary>水、墙体、建筑占地和受保护地块留空。魔法余火也可以驻留在石路。</summary>
    private static bool Permitted(in CombatGroundHazard request, int x, int y)
    {
        WorldTile tile = request.Map.GetTileSimple(x, y);
        return tile != null && !tile.Type.liquid && !tile.Type.lava && !tile.Type.block &&
               tile.top_type?.wall != true && !tile.isTemporaryFrozen() && tile.building?.isAlive() != true &&
               (!request.Affix.Fire || (request.Affix == GroundHazardAffix.FireTrail || tile.Type.burnable) &&
                   !Skills.WorldMaterialService.HasGroundSpellWater(new Vector2Int(x, y))) &&
               request.Scope?.Allows(request.Operation, tile) != false;
    }

    /// <summary>先更新真实地块，再提交当拍受击，最后绘制可见结果。</summary>
    private void LateUpdate()
    {
        for (int i = areas.Count - 1; i >= 0; i--)
        {
            Area area = areas[i];
            if (area.Advance()) continue;
            area.Drawing.Dispose();
            areas.RemoveAt(i);
        }
        AdvanceTrails();
        enabled = areas.Count != 0 || trails.Count != 0;
    }

    /// <summary>单块区域的时钟、格网与归属都在结算前确定。</summary>
    private sealed class Area(CombatGroundHazard request, GroundHazardDrawing drawing, bool[] cells,
        double start, int x, int y, int width, int height, int count)
    {
        /// <summary>场景里的实时画层，可以随本区回收。</summary>
        internal readonly GroundHazardDrawing Drawing = drawing;

        /// <summary>下次放电或灼伤时刻及最近一次绘制时间。</summary>
        private float next = request.Affix.First, lastDraw = -1f, lastPulse = -1f;
        private int remaining = count;

        /// <summary>同一格余火经真实水接触后立即移除。</summary>
        internal bool Quench(Vector2Int cell)
        {
            int column = cell.x - x, row = cell.y - y;
            if (!request.Affix.Fire || column < 0 || column >= width || row < 0 || row >= height ||
                request.Map.getCurWorldTime() - start >= request.Affix.Duration) return false;
            int index = row * width + column;
            if (!cells[index]) return false;
            cells[index] = false;
            remaining--;
            return true;
        }

        /// <summary>推进到当前世界时间。跳帧只执行当前一拍，避免堆积受击。</summary>
        internal bool Advance()
        {
            if (request.Map != World.world || request.Scope?.IsValid() == false) return false;
            float age = (float)(request.Map.getCurWorldTime() - start);
            if (age >= request.Affix.Duration)
            {
                Report("消退", EffectEventKind.Marker, request.Centre, 0);
                return false;
            }
            if (lastDraw >= 0f && age - lastDraw < 1f / 24f && age < next) return true;

            for (int j = 0; j < height; j++)
            for (int i = 0; i < width; i++)
            {
                int index = j * width + i;
                if (!cells[index] || Permitted(request, x + i, y + j)) continue;
                cells[index] = false;
                remaining--;
            }

            if (remaining == 0)
            {
                Report("消退", EffectEventKind.Marker, request.Centre, 0);
                return false;
            }
            if (age >= next)
            {
                next += (Mathf.Floor((age - next) / request.Affix.Interval) + 1f) * request.Affix.Interval;
                lastPulse = age;
                Pulse();
            }
            Drawing.Draw(cells, age, lastPulse);
            lastDraw = age;
            return true;
        }

        /// <summary>只作用于当拍站在有效格子上的敌人，使用标准减伤、护体与伤害归属。</summary>
        private void Pulse()
        {
            Report(request.Affix.Fire ? "灼伤结算" : "地面放电", EffectEventKind.Active, request.Centre, remaining);
            var enemies = new CombatTargeting.CastEnemies(request.Source, request.Kingdom, request.NamedTarget);
            var damage = request.Damage;
            damage.DamageOrigin = DamageOrigin.Reaction;
            float scale = request.Strength * request.Affix.DamageRatio;
            foreach (Actor actor in CombatTargeting.EnemiesAround(request.Centre, request.Radius + .71f, enemies))
            {
                Vector2 contact = actor.current_position;
                int i = Mathf.FloorToInt(contact.x) - x, j = Mathf.FloorToInt(contact.y) - y;
                if (actor.position_height > .28f || actor.isFlying() || i < 0 || i >= width || j < 0 || j >= height ||
                    !cells[j * width + i]) continue;
                long target = actor.id;
                CombatDamageEffects.QueueContact(damage, target, contact, scale, result =>
                {
                    if (result.HealthLost > 0)
                        Report("受击", EffectEventKind.Damage, contact, result.HealthLost, target);
                    else if (result.ShieldAbsorbed > 0f)
                        Report("护体", EffectEventKind.Clash, contact, result.ShieldAbsorbed, target);
                });
            }
        }

        /// <summary>把独立地面区的实际时间和结果记在原施放的实机记录下。</summary>
        internal void Report(string phase, EffectEventKind kind, Vector2 point, float strength, long target = 0)
        {
            if (request.Map != World.world) return;
            var value = new EffectEvent(kind, request.Map.getCurWorldTime(), new Point(point.x, point.y, 0f),
                new Point(request.Direction.x, request.Direction.y, 0f), strength, -1, 0, request.Source, target,
                request.Affix.Label + phase);
            PixelFxExport.Note(request.Definition, request.CastId, in value);
        }
    }
}
