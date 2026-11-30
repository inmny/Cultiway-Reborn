using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>从身前的干地抬起薄冰，按共同屏障的真实触点起裂。</summary>
    /// <param name="barrierId">本次内部构造施放编号。</param>
    /// <param name="centre">点选的幕心。</param>
    /// <param name="normal">由施术者指向幕心的水平朝向。</param>
    /// <param name="appearance">随世界时间长出的外层冰棱，仅用于画面。</param>
    /// <param name="wing">巨相冰脊沿幕心伸展的方向。</param>
    internal static class IceScreenCast    {
        /// <summary>本术的技能栏资料与施放规则。</summary>
        internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.IceScreen", "element_root/water",
            Cost, Range, 0f,
ActiveAbilityTargetMode.Point)
        {
            AimRule = (caster, target) => CanPlace(caster, target),
        };

        /// <summary>正式施放和内部构造各自的编号。</summary>
        internal const string AbilityId = "basic.ice_screen", BarrierId = "basic.ice_screen.barrier";

        /// <summary>本次消耗和点选距离，幕心至少离脚下四分之三格。</summary>
        internal const float Cost = 6f, Range = 4f;
        private const float MinimumRange = .75f;

        /// <summary>一段冰屏可以吸收的来袭力度。</summary>
        internal const float Capacity = 12f;

        /// <summary>共同冰墙缩小后的半宽、半厚和画面最高处。</summary>
        internal const float Scale = .8f, HalfLength = 2.475f * Scale, HalfDepth = .265f * Scale, Height = 1.3f;

        /// <summary>从起冰到生效、屏障退出和画面散尽所用的世界秒数。</summary>
        internal const float Rise = .12f, Lifetime = 1.08f, Tail = .27f;

        /// <summary>核对点选距离、整段冰屏的干地与任务许可。</summary>
        /// <param name="source">实际施术者。</param>
        /// <param name="target">地面点选及其任务许可。</param>
        internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) => TryPlace(source, target, null, out _);

        /// <summary>按本段实际朝向，检查整条冰带覆盖的地格。</summary>
        /// <param name="source">实际施术者。</param>
        /// <param name="target">地面点选及其任务许可。</param>
        /// <param name="formationNormal">阵位布置的正面方向，单独施放时为空。</param>
        /// <param name="facing">沿用本次锁定的出手方向。</param>
        private static bool TryPlace(Actor source, in ActiveAbilityTarget target, Vector2? formationNormal,
            out Vector2 facing)
        {
            facing = default;
            if (source == null || target.WorldScope?.IsValid() == false) return false;
            Vector2 point = target.Position;
            Vector2 offset = point - source.current_position;
            if (!InRange(offset)) return false;
            facing = formationNormal?.normalized ?? offset.normalized;
            if (facing == Vector2.zero) return false;

            return CanPlaceSurface(point, facing, HalfLength, HalfDepth, target.WorldScope, AbilityId);
        }

        /// <summary>幕心必须与施术者隔开，并留在原有点选距离内。</summary>
        /// <param name="offset">从施术者指向幕心的地面距离。</param>
        internal static bool InRange(Vector2 offset)
        {
            float distance = offset.sqrMagnitude;
            return distance >= MinimumRange * MinimumRange && distance <= Range * Range;
        }

        /// <summary>检查整条冰带覆盖的干地和任务许可。</summary>
        /// <param name="point">这段冰屏的幕心。</param>
        /// <param name="facing">屏面归一化后的正面朝向。</param>
        /// <param name="halfLength">实际挡面的半宽。</param>
        /// <param name="halfDepth">实际挡面的半厚。</param>
        /// <param name="scope">任务允许的地块范围。</param>
        /// <param name="ability">本次实际施放的法术编号。</param>
        internal static bool CanPlaceSurface(Vector2 point, Vector2 facing, float halfLength, float halfDepth,
            ConstructionWorldScope scope, string ability)
        {
            MapBox map = World.world;
            if (map == null) return false;
            var along = new Vector2(-facing.y, facing.x);
            var extent = new Vector2(Mathf.Abs(along.x) * halfLength + Mathf.Abs(facing.x) * halfDepth,
                Mathf.Abs(along.y) * halfLength + Mathf.Abs(facing.y) * halfDepth);
            int left = Mathf.FloorToInt(point.x - extent.x), right = Mathf.FloorToInt(point.x + extent.x);
            int bottom = Mathf.FloorToInt(point.y - extent.y), top = Mathf.FloorToInt(point.y + extent.y);
            if (left < 0 || bottom < 0 || right >= MapBox.width || top >= MapBox.height) return false;
            float tileReach = .5f * (Mathf.Abs(facing.x) + Mathf.Abs(facing.y));
            for (int tileY = bottom; tileY <= top; tileY++)
            for (int tileX = left; tileX <= right; tileX++)
            {
                var tileOffset = new Vector2(tileX + .5f, tileY + .5f) - point;
                if (Mathf.Abs(Vector2.Dot(tileOffset, facing)) > halfDepth + tileReach ||
                    Mathf.Abs(Vector2.Dot(tileOffset, along)) > halfLength + tileReach) continue;
                WorldTile tile = map.GetTileSimple(tileX, tileY);
                if (tile?.Type is not { ground: true, block: false, liquid: false } ||
                    scope?.Allows(ability, tile) == false) return false;
            }
            return true;
        }
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>冰屏在自己文件中使用共同构造及已确认的接触结果。</summary>
    public sealed partial class ConstructedAbilityService
    {
    }
}
