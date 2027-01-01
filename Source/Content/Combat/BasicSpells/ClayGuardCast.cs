using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>为本人短时挡住定量的直接伤害，陶片随真实吸收和退场变化。</summary>
/// <param name="order">正式受理后的自身施放请求。</param>
/// <param name="appearance">巨相外观的目标大小和生长时间。</param>
internal static class ClayGuardCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ClayGuard", "element_root/earth",
        Cost, 0f, 0f, ActiveAbilityTargetMode.Self)
    {
        AiWeight = static (_, _) => 8,
        Role = BasicSpellRole.Guard,
    };

    /// <summary>基础法术登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.clay_guard";

    /// <summary>施放消耗的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>吸收上限与生效的世界秒数。</summary>
    internal const float Capacity = 10f, Duration = .8f;

    /// <summary>合拢时长、碎片落地后的余量和触点陶屑的可见秒数。</summary>
    internal const float GatherTime = .13f, LandTime = .14f;
    internal const float ChipTime = .23f;

    /// <summary>陶片错时脱开，重力以每平方秒的地块数表示。</summary>
    internal const float PlateDelay = .028f, LastPlateDelay = 2f * PlateDelay, Gravity = 28f;

    /// <summary>三片陶的共用弧边，相邻弧边在合拢时相接。</summary>
    internal static readonly float[] Edges = [-1.24f, -.46f, .43f, 1.23f];

    /// <summary>受护人的弯甲。弧边、脱落顺序和触地时刻由同一份身位推算，离开画面也照常落地。</summary>
    internal readonly struct ShellPose(Vector3 anchor,float height,float facing)
    {
        internal readonly Vector3 Foot=anchor;
        internal readonly float Height=height;
        internal readonly float Facing=facing;
        internal float Lower=>Mathf.Max(0,Foot.z+.08f*Height);
        internal float FallTime=>Mathf.Sqrt(2*Lower/Gravity);
        internal float MiddleTime=>PlateDelay+FallTime;
        internal float DetachTime=>Mathf.Max(ChipTime,FallTime+LastPlateDelay+LandTime);

        internal static ShellPose Follow(Actor wearer)=>
            new(SpatialActorPose.Foot(wearer),SpatialActorPose.Height(wearer),wearer.flip?-1f:1f);

        internal Vector2 Slide(float middle,float close,float age)=>
            new Vector2(Mathf.Sin(middle),-.58f*Mathf.Cos(middle))*(Height*(.26f*(1-close)+.82f*age));

        internal Vector2 Base(float angle,float lip,Vector2 shift)
        {
            float turn=angle+Facing*.20f;
            return (Vector2)Foot+shift+Height*new Vector2(.12f*Facing+(.64f+lip)*Mathf.Sin(turn),
                -.18f-(.28f+lip)*Mathf.Cos(turn));
        }

        internal Vector2 Landing()
        {
            float middle=(Edges[1]+Edges[2])*.5f;
            return Base(middle,0,Slide(middle,1,FallTime));
        }
    }

    /// <summary>一次实际吸收留下的触点、方向、时刻、吸收量和碎屑种子。</summary>
    /// <param name="point">实际触点和离地高度。</param>
    /// <param name="outward">从人物朝触点的方向。</param>
    /// <param name="time">受击时的施放秒数。</param>
    /// <param name="amount">此次实际吸收量。</param>
    /// <param name="seed">从施放和触点次序取得的种子。</param>
    internal readonly struct ClayHit(Vector3 point, Vector2 outward, float time, float amount, int seed)
    {
        /// <summary>实际触点和离地高度。</summary>
        internal readonly Vector3 Point = point;

        /// <summary>从人物朝触点的方向。</summary>
        internal readonly Vector2 Outward = outward;

        /// <summary>受击时的施放秒数和实际吸收量。</summary>
        internal readonly float Time = time, Amount = amount;

        /// <summary>让同一枚碎屑每帧沿稳定的轨迹运动。</summary>
        internal readonly int Seed = seed;
    }
}
