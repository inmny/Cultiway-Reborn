using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>聚起一簇暗粒，只在碰到点选修士时消蚀其灵力。</summary>
    /// <param name="order">正式入口确认的唯一目标、敌我和任务许可。</param>
    /// <param name="bend">主阵位的暗粒沿折线飞行，每段仍接受真实拦截。</param>
    /// <param name="appearance">只改变画面体积及其增长。</param>
    internal static class SpiritErodeCast    {
        /// <summary>本术的技能栏资料与施放规则。</summary>
        internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SpiritErode", "element_root/neg",
            Cost, Range, 0f, ActiveAbilityTargetMode.Object)
        {
            AimRule = (caster, target) => CanTarget(caster, target),
            Role = BasicSpellRole.Control,
        };

        /// <summary>能力栏、施放及实录共用的编号。</summary>
        internal const string AbilityId = "basic.spirit_erode";

        /// <summary>单次受理费用与双方脚点间的最大距离。</summary>
        internal const float Cost = 4f, Range = 3.4f;

        /// <summary>一次最多实际扣除的灵力。</summary>
        internal const float DrainLimit = 4f;

        /// <summary>聚粒的实际半径和飞行速度。</summary>
        internal const float Radius = .21f, Speed = 16f;

        /// <summary>聚粒、施术者回正和亮暗两种退场的世界秒数。</summary>
        internal const float Windup = .16f, Recovery = .14f, Fracture = .23f, Dissolve = .14f;

        /// <summary>在支付前检查点选人物、距离、当前敌我和正数灵力。</summary>
        /// <param name="source">准备施放的人物。</param>
        /// <param name="request">点选对象及任务许可。</param>
        internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
            source?.data != null && request.Object is Actor { data: not null } receiver &&
            IsEligible(source, receiver, source.current_position, World.world, request);

        /// <summary>沿用当前敌我关系并只读目标实际余额。</summary>
        /// <param name="source">施术者。</param>
        /// <param name="receiver">当初点选的目标。</param>
        /// <param name="origin">当前蓄势脚点或离手时固定下来的脚点。</param>
        /// <param name="map">施放所属地图。</param>
        /// <param name="request">本次归属与任务许可。</param>
        private static bool IsEligible(Actor source, Actor receiver, Vector2 origin, MapBox map,
            in ActiveAbilityTarget request) =>
            CanReach(source, receiver, origin, map, request) && ReadWakan(receiver) > 0f;

        internal static bool CanReach(Actor source, Actor receiver, Vector2 origin, MapBox map,
            in ActiveAbilityTarget request) =>
            map != null && map.units.get(receiver.data.id) == receiver &&
            SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) &&
            (receiver.current_position - origin).sqrMagnitude <= Range * Range &&
            request.WorldScope?.IsValid() != false &&
            Allows(TileAt(map, receiver.current_position), request);

        /// <summary>只有已有修仙资料的人物才有可消蚀的灵力，预检不创建人物资料。</summary>
        /// <param name="actor">待检查的人物。</param>
        private static float ReadWakan(Actor actor) =>
            actor.TryGetExtend(out var extend) && extend.HasCultisys<Xian>() ? extend.GetCultisys<Xian>().wakan : 0f;

        internal static float FirstWall(MapBox map, in ActiveAbilityTarget order,
            in AbilityCapsule first, in AbilityCapsule last, out Vector3 point)
        {
            float radius = Mathf.Max(first.Radius, last.Radius);
            float nearest = float.PositiveInfinity;
            point = default;
            Vector3 min = Vector3.Min(first.A, last.A), max = Vector3.Max(first.A, last.A);
            int left = Mathf.CeilToInt(min.x - radius) - 1, right = Mathf.FloorToInt(max.x + radius);
            int bottom = Mathf.CeilToInt(min.y - radius) - 1, top = Mathf.FloorToInt(max.y + radius);
            for (int row = bottom; row <= top; row++)
            for (int column = left; column <= right; column++)
            {
                WorldTile tile = map.GetTile(column, row);
                if (Allows(tile, order) && !tile.Type.block && !tile.Type.wall && tile.top_type?.wall != true) continue;
                var centre = new Vector3(column + .5f, row + .5f, (min.z + max.z) * .5f);
                var extent = new Vector3(.5f, .5f, (max.z - min.z) * .5f + radius);
                var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: extent);
                if (!AbilityPairSweep.Find(first, last, cell, cell, out float at, out _, out _) || at >= nearest)
                    continue;

                Vector3 position = Vector3.Lerp(first.A, last.A, at);
                var surface = new Vector3(Mathf.Clamp(position.x, column, column + 1f),
                    Mathf.Clamp(position.y, row, row + 1f), position.z);
                Vector3 toward = surface - position;
                if (at == 0f && toward.sqrMagnitude >= (radius - .00001f) * (radius - .00001f) &&
                    Vector3.Dot(toward, last.A - first.A) <= 0f) continue;
                nearest = at;
                point = surface;
            }
            return nearest;
        }

        internal static float DrainSpirit(Actor target)
        {
            float before = ReadWakan(target);
            float requested = Mathf.Min(DrainLimit, before);
            float remaining = before - requested;
            if (remaining < before && before - remaining <= DrainLimit)
                CombatResourceEffects.DrainWakan(target, requested);
            return Mathf.Max(0f, before - ReadWakan(target));
        }

        internal static void PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 heading, float drawBack, float send)
        {
            Vector3 shift = (Vector3)heading * (.16f * send - .10f * drawBack);
            float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
            float shoulder = renderer.sprite.bounds.size.y * scale * .58f;
            bool right = Mathf.Abs(heading.x) > .01f ? heading.x > 0f : actor.flip;
            FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position, scale,
                null, Vector2.zero, flipX: right);
        }

        /// <summary>按原版地图坐标取格。</summary>
        /// <param name="map">正在施放的地图。</param>
        /// <param name="position">实际脚点或触点。</param>
        private static WorldTile TileAt(MapBox map, Vector2 position) =>
            map.GetTile(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));

        /// <summary>目标与路径都遵守本次任务范围。</summary>
        /// <param name="tile">待检查的真实地格。</param>
        /// <param name="request">施放请求允许的地格。</param>
        private static bool Allows(WorldTile tile, in ActiveAbilityTarget request) =>
            tile != null && request.WorldScope?.Allows(AbilityId, tile) != false;
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>蚀灵借用已经确认的敌方屏障形状。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>只查询挡住聚粒的首个实体屏障，返回原版相对地表的触点。</summary>
        /// <param name="first">聚粒初始范围。</param>
        /// <param name="last">聚粒末端范围。</param>
        /// <param name="kingdom">这次施放的攻击阵营。</param>
        /// <param name="source">真实施术者编号。</param>
        /// <param name="fraction">碰到屏障前走过的比例。</param>
        /// <param name="point">屏障拦住聚粒的实际位置。</param>
        internal static bool TryClipSpiritErode(in AbilityCapsule first, in AbilityCapsule last, Kingdom kingdom,
            long source, out float fraction, out Vector3 point)
        {
            fraction = float.PositiveInfinity;
            point = default;
            if (barriers.Count == 0) return false;
            var start = first.At(first, 0f, first.A - BarrierWorldPoint(first.A));
            var end = last.At(last, 0f, last.A - BarrierWorldPoint(last.A));
            if (!FindBarrier(start, end, kingdom, source, null, false, out _, out fraction, out point, out _))
                return false;
            point.z -= BodyTerrain?.Sample(point.x, point.y) ?? 0f;
            return true;
        }
    }
}
