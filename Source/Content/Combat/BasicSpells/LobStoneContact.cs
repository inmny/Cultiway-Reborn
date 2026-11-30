using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>用共用的身体、墙面和地表查询决定实际碎裂点。</summary>
    internal static partial class LobStoneCast
    {
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>飞岩使用正式屏障的现有空间接触入口。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>按岩石的共同世界高度查询首次敌方挡面，只取其接触资料。</summary>
        /// <param name="from">岩石在共同世界中的前态。</param>
        /// <param name="to">岩石在共同世界中的后态。</param>
        /// <param name="kingdom">出手时的攻击阵营。</param>
        /// <param name="source">出手者编号。</param>
        /// <param name="fraction">碰到屏障时走过的比例。</param>
        /// <param name="point">共用世界里的真实挡面触点。</param>
        /// <param name="normal">从挡面指向岩石的方向。</param>
        internal static bool TryClipLobStone(in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom, long source,
            out float fraction, out Vector3 point, out Vector3 normal) =>
            FindBarrier(from, to, kingdom, source, null, false, out _, out fraction, out point, out normal);
    }
}
