using System;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>随一次施放复用的阵位表。游戏线程只把当前法体姿态写进原位，工作线程到本拍结束只读。</summary>
internal sealed class InkFormation(int count)
{
    /// <summary>已离手和已经撤去分开。空位不准借用其他成员的运动。</summary>
    internal readonly struct Member(Vector3 point, bool departed, float progress)
    {
        internal readonly bool Present = true;
        internal readonly bool Released = departed;
        internal readonly Vector3 Point = point;
        internal readonly float Progress = progress;
    }

    private readonly Member[] members = new Member[count];
    internal int Length => members.Length;
    internal Member this[int i] => members[i];

    /// <summary>候发、穿界、消散的空隙直到下次有真实法体回来才补上。</summary>
    internal void Clear() => Array.Clear(members, 0, members.Length);
    internal void Place(int slot, Vector3 point, bool launched, float progress)
    {
        if ((uint)slot < members.Length) members[slot] = new Member(point, launched, progress);
    }
}
