using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>向点选处斜送一枚短冰锥，第一次擦到身体、固体墙或地表便碎开。</summary>
/// <param name="order">本次施法的倍率、攻击归属和允许作用的区域。</param>
/// <param name="shape">冰锥的实体大小。</param>
/// <param name="appearance">冰晶从锥尖凝成多重晶棱的外观设置。</param>
/// <param name="targets">整阵共用的已受击人物记录。</param>
internal static partial class FrostAwlCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FrostAwl", "skill_modifiers/freeze",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>基础法术登记编号、实际耗费与点选距离。</summary>
    internal const string AbilityId = "basic.frost_awl";
    internal const float Cost = 5f, Range = 4.5f;

    /// <summary>成锥、飞行和碎散的速度，以游戏世界时间为准。</summary>
    internal const float ReleaseAt = .19f, Speed = 9.6f, ShatterTime = .46f, BaseDamage = 15f;

    /// <summary>锥侧轮廓沿前向与高度排列，尖端是最先贴地的棱。</summary>
    internal static readonly Vector2[] Outline =
    [
        new(-1.24f, .04f), new(-.95f, -.22f), new(-.56f, -.13f),
        new(0f, 0f), new(-.87f, .32f), new(-1.15f, .23f)
    ];

    /// <summary>点选位置必须在原版地图及本次允许施法的区域内。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="order">本次点选位置及允许区域。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget order)
    {
        Vector2 aim = order.Position;
        WorldTile tile = WallSparkContact.TileAt(World.world, aim);
        return tile != null && (aim - source.current_position).sqrMagnitude <= Range * Range &&
            order.WorldScope?.Allows(AbilityId, tile) != false;
    }

    internal static Vector3 LaunchAt(Vector3 source, Vector2 aim, Vector2 forward)
    {
        float distance = Vector2.Distance(source, aim);
        float lead = Mathf.Min(.88f, distance * .52f);
        return (Vector3)((Vector2)source + forward * lead) +
            Vector3.forward * ((distance - lead) * .45f + .16f + Mathf.Max(0f, source.z));
    }

    internal static float Pitch(Vector3 origin, Vector3 end) =>
        Mathf.Clamp((origin.z - end.z) / Mathf.Max(.1f, Vector2.Distance(origin, end)), .45f, 1.15f);

    /// <summary>同一个有厚度的轮廓用于作画及飞行接触。</summary>
    /// <param name="tip">锥尖的地面坐标和离地高度。</param>
    /// <param name="size">起手时的成形比例；完整冰锥取一。</param>
    internal static AbilityPrism Crystal(Vector3 tip,Vector2 forward,float pitch,float shape,float size=1f) =>
        new(Outline,Axes(tip,forward,pitch,shape,size));

    /// <summary>保留实际晶棱姿态，画面无需每帧另造一个碰撞体。</summary>
    internal static AbilityPrism.Frame Envelope(Vector3 tip,Vector2 forward,float pitch,float shape,float size) =>
        new(Outline,Axes(tip,forward,pitch,shape,size));

    private static Matrix4x4 Axes(Vector3 tip, Vector2 forward, float pitch, float shape, float size)
    {
        float growth = Mathf.Max(0f, shape - 1f);
        Vector2 side = new(-forward.y, forward.x);
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, ((Vector3)forward - Vector3.forward * pitch) * (size * (shape + growth * .60f)));
        frame.SetColumn(1, (Vector3)side * (.15f * size * (shape + growth * 1.80f)));
        frame.SetColumn(2, Vector3.forward * (size * (shape + growth * .55f)));
        frame.SetColumn(3, new Vector4(tip.x, tip.y, tip.z, 1f));
        return frame;
    }
}
