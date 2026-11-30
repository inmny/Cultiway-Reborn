using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

/// <summary>沿四邻的真实浅水逐圈传播，接地时重新读取水道。</summary>
internal sealed class LightningWater
{
    internal const float Delay = .16f, Interval = .045f;

    /// <summary>预先显示的格子及每次推进后已实际带电的格子。</summary>
    internal readonly List<(Vector2Int Cell, int Step)> Preview = new(), Visible = new();
    internal bool Advancing { get; private set; }

    internal static Vector2Int CellOf(Vector2 point) => new(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
