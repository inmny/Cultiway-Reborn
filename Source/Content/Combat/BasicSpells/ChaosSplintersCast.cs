using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先送出一枚锐晶，在短直线上断成三块。晶体碰墙即停，同一次施放只伤每名敌人一回。</summary>
/// <param name="order">正式入口提供的瞄准、倍率、攻击归属和任务边界。</param>
internal static partial class ChaosSplintersCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ChaosSplinters", "element_root/entropy",
        Cost, Range, 0f)
;

    /// <summary>技能栏登记用的编号、灵力和瞄准距离。</summary>
    internal const string AbilityId = "basic.chaos_splinters";
    internal const float Cost = 6f, Range = 6f;

    /// <summary>母晶在起点前方离手，按实际距离分裂。子晶沿固定射线各自飞完。</summary>
    internal const float ReleaseAt = .10f, LaunchLead = .57f, MainSpeed = 10f, ShardSpeed = 13.5f;
    internal const float SplitDistance = 2.05f, DefaultSpread = 19f;

    /// <summary>母晶尺寸及单次接触送入普通减伤、护盾和受击结算的混沌伤害。</summary>
    internal const float MainLength = 1.10f, MainRadius = .29f, BaseDamage = 16f;

    internal static float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, MapBox map,
        Func<WorldTile, bool> allowed, out Vector3 point, out bool wall)
    {
        point = default;
        wall = false;
        float nearest = float.PositiveInfinity;
        float radius = first.Radius;
        Vector3 min = Vector3.Min(Vector3.Min(first.A, first.B), Vector3.Min(last.A, last.B));
        Vector3 max = Vector3.Max(Vector3.Max(first.A, first.B), Vector3.Max(last.A, last.B));
        int left = Mathf.CeilToInt(min.x - radius) - 1, right = Mathf.FloorToInt(max.x + radius);
        int bottom = Mathf.CeilToInt(min.y - radius) - 1, top = Mathf.FloorToInt(max.y + radius);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool solid = tile?.Type.block == true || tile?.Type.wall == true || tile?.top_type?.wall == true;
            if (!solid && tile != null && allowed(tile)) continue;
            Vector3 centre = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, .5f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float at, out _, out _) ||
                at > nearest || at == nearest && (wall || !solid)) continue;
            AbilityBoxContact.Distance(first, last, cell, cell, at, out _, out point);
            if (solid && at == 0f && point.x > column && point.x < column + 1f &&
                point.y > row && point.y < row + 1f)
            {
                Vector3 direction = first.B - first.A;
                float across = direction.x == 0f ? float.PositiveInfinity :
                    (point.x - column - (direction.x < 0f ? 1f : 0f)) / direction.x;
                float along = direction.y == 0f ? float.PositiveInfinity :
                    (point.y - row - (direction.y < 0f ? 1f : 0f)) / direction.y;
                float back = Mathf.Min(across, along);
                if (!float.IsPositiveInfinity(back)) point -= direction * back;
            }
            nearest = at;
            wall = solid;
        }
        return nearest;
    }
}
