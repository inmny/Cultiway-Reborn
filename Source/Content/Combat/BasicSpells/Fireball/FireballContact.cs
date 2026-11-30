using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

/// <summary>接触和地面改变从本次实际运动状态确认。</summary>
internal static partial class FireballCast
{

    /// <summary>不同真实碰撞结果选用不同收尾。</summary>
    internal enum BurstKind { Fire, Water, Shield, Ash, Glance }
}
