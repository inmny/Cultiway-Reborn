using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>掌前短凝一枚冰棱，离手后沿固定方向飞行，在首次接触敌人时碎裂。</summary>
/// <param name="order">正式入口交给本次施放的瞄准、倍率和任务边界。</param>
/// <param name="appearance">本阵位的巨相尺寸及成形时间。</param>
internal static partial class IceLanceCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.ice_lance", "Cultiway.BasicSpell.IceLance", "skill_modifiers/freeze",
        6f, Range, 0f)
;

    /// <summary>正式入口的瞄准距离，也是棱尖到出手处的最大前向距离，单位为地块。</summary>
    internal const float Range = 10f;

    /// <summary>凝晶结束、身姿回正的时间，单位为世界秒。</summary>
    internal const float ReleaseAt = .34f, RecoverAt = .66f;

    /// <summary>冰棱离手后的速度、晶体尺寸和出手时棱尖的前伸距离。</summary>
    internal const float Speed = 12f, Length = 1.4f, HalfWidth = .24f, LaunchLead = 1.16f;

    /// <summary>棱尖走完整段路径的时间，以及命中和掠空各自的收尾时间。</summary>
    internal const float ReachAt = ReleaseAt + (Range - LaunchLead) / Speed, ShatterTime = .89f, MissTime = .31f;

    /// <summary>一次命中的基础冰伤害，仍经过正常减伤和护盾。</summary>
    internal const float BaseDamage = 28f;

    internal static AbilityCapsule Boundary(Vector3 tip, Vector2 forward, bool pointed, Vector2 scale)
    {
        Vector3 axis = forward;
        float length = Length * scale.y;
        float width = HalfWidth * scale.x;
        return pointed
            ? new AbilityCapsule(0, tip - axis * (length * .54f), tip - axis * (.08f * scale.y), .08f * scale.x, null)
            : new AbilityCapsule(0, tip - axis * (length - HalfWidth * scale.y), tip - axis * (length * .52f), width, null);
    }
}
