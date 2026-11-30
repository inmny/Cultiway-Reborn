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

/// <summary>向前送出一片厚冰，主叶飞到半程才沿裂缝分为两片。</summary>
/// <param name="order">正式入口传入的目标、倍率和任务边界。</param>
/// <param name="scale">阵位形体倍率，厚冰提早向更外侧裂开。</param>
/// <param name="appearance">巨相的冰脊高度和增长时间。</param>
/// <param name="guidedSide">有选敌的阵位用这一侧裂片对准目标，零表示沿点选方向发出主叶。</param>
internal static partial class SplitFrostCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SplitFrost", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
;

    /// <summary>技能登记编号、灵力消耗和最大瞄准距离。</summary>
    internal const string AbilityId = "basic.split_frost";
    internal const float Cost = 5f, Range = 8f;

    /// <summary>离手时间、离手处和裂开处的冰叶中心距离。</summary>
    internal const float ReleaseAt = .18f, LaunchLead = .84f, SplitDistance = 3.94f;

    /// <summary>主叶及双片的飞行速度，以及原术的离轴角度。</summary>
    internal const float LeafSpeed = 9f, ShardSpeed = 10.5f, Spread = 13f;

    /// <summary>主叶的半长、半宽和首次触敌送入正常结算的基础冰伤。</summary>
    internal const float LeafHalf = .84f, LeafRadius = .45f, LeafDamage = 22f, ShardDamage = 15f;

    /// <summary>一片实体共用的轨迹、停止时间和厚度。</summary>
    /// <param name="side">主叶为零，左右片用对应横向符号。</param>
    /// <param name="start">实际出现时的中心。</param>
    /// <param name="direction">本片的实际来向。</param>
    /// <param name="startAt">本片开始飞行的时点。</param>
    /// <param name="reachAt">本片飞到射程边缘或主叶裂点的时点。</param>
    /// <param name="speed">每世界秒推进的地块数。</param>
    /// <param name="half">沿路径方向的半长。</param>
    /// <param name="radius">该片的半宽。</param>
    internal sealed class Flight(int side, Vector3 start, Vector2 direction, float startAt, float reachAt, float speed,
        float half, float radius)
    {
        /// <summary>所属侧、出发位置和实际来向。</summary>
        internal readonly int Side = side;
        internal readonly Vector3 Start = start;
        internal Vector2 Direction = direction;
        internal Func<float, Vector3> Route;

        /// <summary>轨迹起止时点和用于绘制及扫掠的半长、半宽。</summary>
        internal readonly float StartAt = startAt, ReachAt = reachAt, Half = half, Radius = radius;

        /// <summary>实际停止飞行的时间和原因。主叶自然裂开时没有撞点。</summary>
        internal float EndAt = float.PositiveInfinity;
        internal Meeting Stop;

        /// <summary>实体仍在运行。</summary>
        internal bool Flying => float.IsPositiveInfinity(EndAt);

        /// <summary>取实际飞行中心。</summary>
        /// <param name="at">要取样的施放时点。</param>
        internal Vector3 At(float at) => Route?.Invoke(at) ?? Start + (Vector3)(Direction * ((at - StartAt) * speed));
    }

    /// <summary>一次飞止的轨迹、时点、表面触点和结算归属。</summary>
    /// <param name="path">停止飞行的这一片。</param>
    /// <param name="at">实际停止时点。</param>
    /// <param name="point">实际接触或结束位置。</param>
    /// <param name="target">碰到的人物编号，墙或空处为零。</param>
    /// <param name="kind">是触敌、碰墙还是飞尽。</param>
    internal readonly struct Meeting(Flight path, float at, Vector3 point, long target, EffectEventKind kind)
    {
        /// <summary>发生接触的那一片及其实际时点。</summary>
        internal readonly Flight Path = path;
        internal readonly float At = at;

        /// <summary>实际接触点、目标人物和结果类别。</summary>
        internal readonly Vector3 Point = point;
        internal readonly long Target = target;
        internal readonly EffectEventKind Kind = kind;
    }
}
