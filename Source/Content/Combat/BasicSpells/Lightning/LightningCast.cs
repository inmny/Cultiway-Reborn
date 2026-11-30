using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

/// <summary>把定点接通、逐格传导和各落点的确认结果交给同一游戏时间轴。</summary>
internal static class LightningCast
{
    /// <summary>落雷地表操作使用的许可编号。</summary>
    internal const string Operation = "lightning.strike";
    /// <summary>脚点的最高受击高度和普通一闪的收势时长。</summary>
    internal const float GroundHeight = .28f, FinishAfter = .44f;
}
