using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.EmberSickleShape;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送出一片短程弯火，同一次施放对每名碰到的敌人提交一次火伤。</summary>
/// <param name="order">正式受理提供的目标、归属、倍率和任务边界。</param>
/// <param name="scale">阵位实际展开的平面倍率。</param>
/// <param name="appearance">阵位的上卷火冠及成形时间。</param>
internal static partial class EmberSickleCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.EmberSickle", "element_root/fire",
        Cost, Range, 0f)
;

    /// <summary>登记编号、灵力消耗、脚下量起的瞄准距离和基础火伤。</summary>
    internal const string AbilityId = "basic.ember_sickle";
    internal const float Cost = 4f, Range = 2.1f, BaseDamage = 17f;

    /// <summary>人物回正和火片散尽的世界秒数。</summary>
    internal const float RecoverAt = .33f, Fade = .215f;

    /// <summary>一次接触的实际时点、来向、表面位置及对象。</summary>
    /// <param name="time">发生接触的施放秒数。</param>
    /// <param name="point">引擎求出的真实触面位置。</param>
    /// <param name="normal">火弧向触面的方向。</param>
    /// <param name="target">人物编号，挡面为零。</param>
    internal readonly struct Touch(float time, Vector3 point, Vector3 normal, long target)
    {
        internal readonly float Time = time;
        internal readonly Vector3 Point = point, Normal = normal;
        internal readonly long Target = target;
    }

    /// <summary>为姿态过渡放柔两端。</summary>
    /// <param name="part">当前动作进度。</param>
    private static float Smooth(float part) => Mathf.SmoothStep(0f, 1f, part);
}
