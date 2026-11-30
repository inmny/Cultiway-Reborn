using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>掌前聚齐三支金针，同时向短扇面飞出，每支碰到第一个敌人便停下。</summary>
/// <param name="order">正式入口交来的瞄准、倍率和任务边界。</param>
/// <param name="appearance">巨相的外观倍率和长成时间。</param>
internal static partial class MetalNeedlesCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.metal_needles", "Cultiway.BasicSpell.MetalNeedles", "element_root/iron",
        5f, Range, 0f)
;

    /// <summary>以施术者出手时的脚下为准，金针最远飞到七格半。</summary>
    internal const float Range = 7.5f;

    /// <summary>两侧金针相对瞄准方向的夹角，以及每世界秒飞过的地块数。</summary>
    internal const float Spread = 20f, Speed = 22f;

    /// <summary>金针长、半宽和离手时针尖到施术者的距离，单位为地块。</summary>
    internal const float Length = 1.08f, HalfWidth = .115f, LaunchLead = 1.12f;

    /// <summary>齐发、飞尽、人物回正和余光退净的时点或时长，单位为世界秒。</summary>
    internal const float ReleaseAt = .25f, ReachAt = ReleaseAt + (Range - LaunchLead) / Speed,
        RecoverAt = .59f, FadeTime = .16f;

    /// <summary>一个敌人首次受击的基础金伤害，交给标准减伤和护盾结算。</summary>
    internal const float BaseDamage = 22f;
    internal static readonly HashSet<long> NoExcludedBodies = new();

    /// <summary>以针身长度和宽度构造窄边界，前端与可见针尖齐平。</summary>
    /// <param name="needle">决定这一支针的真实轴向。</param>
    /// <param name="tip">本时点的针尖。</param>
    internal static AbilityCapsule Boundary(Vector2 direction, Vector3 tip)
    {
        Vector3 axis = direction;
        return new AbilityCapsule(0, tip - axis * (Length - HalfWidth), tip - axis * HalfWidth, HalfWidth, null);
    }

    /// <summary>一支针的方向、停止时点和真实接触或掠空位置。</summary>
    /// <param name="lane">从一侧到另一侧的相对位置，中针为零。</param>
    internal sealed class Needle(int lane)
    {
        /// <summary>这一支针在扇面中的位置和实际飞行方向。</summary>
        public int Lane = lane;
        public Vector2 Direction;
        internal Func<float, Vector3> Route;

        /// <summary>飞行停止的时点、表面位置及首次碰到的敌人编号。</summary>
        public float EndAt = -1f;
        public Vector3 EndPoint;
        public long Target;
    }
}
