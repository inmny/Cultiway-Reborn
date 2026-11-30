using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>固定一个地面点，霜纹铺开后只结算一次贴地减速。</summary>
/// <param name="order">正式施放提供的落点和任务边界。</param>
/// <param name="appearance">霜枝和冰脊的外观倍率与生长时间。</param>
/// <param name="radiusScale">本阵位的真实作用半径倍率。</param>
/// <param name="targets">选择整阵只减速一次时，共用的受术人物记录。</param>
internal static class FrostGroundCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.frost_ground", "Cultiway.BasicSpell.FrostGround", "skill_modifiers/freeze",
        5f, Range, Radius)
    {
        Role = BasicSpellRole.Control,
    };

    /// <summary>点选距离与作用半径，单位为地块。</summary>
    internal const float Range = 9f, Radius = 2.5f;

    /// <summary>预告和未受战力压制时的减速时长，单位为世界秒。</summary>
    internal const float WarningTime = .34f, SlowTime = 1.2f;

    /// <summary>这次施加的移动速度倍率修正。</summary>
    internal const float SpeedChange = -.35f;

    /// <summary>只有真正贴地的生物可作为寻脚阵位，命中时沿用同一条件。</summary>
    internal static bool IsGrounded(Actor actor, WorldTile tile) =>
        tile?.Type.ground == true && !actor.isInAir() && !actor.under_forces &&
        actor.position_height <= .0001f && !actor.isAffectedByLiquid();

    /// <summary>让脚霜只跟随这一次真实的减速，驱散或被其他施加接管时立即退出。</summary>
    /// <param name="actorId">获得状态的人物编号。</param>
    /// <param name="sourceId">这次施加的来源编号。</param>
    /// <param name="status">正式入口返回的共享状态。</param>
    /// <param name="canvas">跟着目标走的脚霜画层。</param>
    internal sealed class FrostedTarget(long actorId, long sourceId, Entity status, PixelWorldCanvas canvas)
    {
        /// <summary>本次实际使用的画层。</summary>
        internal PixelWorldCanvas Canvas => canvas;

        /// <summary>上一帧从状态读到的时间，用于识别同一来源再次刷新。</summary>
        private float previousAge;

        /// <summary>在状态仍有效时，将脚霜绘到人物当前脚下。</summary>
        /// <param name="map">本次施放所属的世界。</param>
        internal bool Draw(MapBox map)
        {
            Actor actor = map.units.get(actorId);
            if (actor?.data == null || !actor.isAlive() ||
                !CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Slow, out Entity active) ||
                active != status || active.GetComponent<StatusComponent>().SourceActorId != sourceId)
                return false;

            float age = active.GetComponent<AliveTimer>().value;
            if (age < previousAge) return false;
            previousAge = age;
            FrostGroundDrawing.DrawFoot(canvas, SpatialActorPose.Foot(actor), age,
                active.GetComponent<AliveTimeLimit>().value);
            return true;
        }
    }
}
