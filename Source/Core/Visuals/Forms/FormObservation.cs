using System;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>单个查看页的相机和可见部件归属。朝向、拆解和选中均局限在这份画面。</summary>
internal sealed class FormObservation(int size)
{
    /// <summary>底部为原点，零表示背景。</summary>
    internal readonly int[] Owners = new int[size * size];
    /// <summary>绕主体的水平角度。</summary>
    internal float Yaw { get; private set; }
    /// <summary>相对原观察方向的仰角。</summary>
    internal float Pitch { get; private set; }
    /// <summary>展开部件。</summary>
    internal bool Opened;
    /// <summary>保留选择直至再次点选或换物。</summary>
    internal int Selected { get; private set; }

    /// <summary>拖动和按钮使用同一镜头。</summary>
    internal void Turn(float horizontal, float vertical)
    {
        Yaw = Mathf.Repeat(Yaw + horizontal, 360f);
        Pitch = Mathf.Clamp(Pitch + vertical, -120f, 100f);
    }

    /// <summary>从可见层命中。再次点击取消选中。</summary>
    internal void Pick(Vector2 uv)
    {
        int x = Mathf.FloorToInt(uv.x * size), y = Mathf.FloorToInt(uv.y * size);
        int next = x >= 0 && x < size && y >= 0 && y < size ? Owners[y * size + x] : 0;
        Selected = next == Selected ? 0 : next;
    }

    /// <summary>仅给选中部件的轮廓加金边，保留原本纹路和遮挡。</summary>
    internal void Outline(Color32[] pixels)
    {
        if (Selected == 0) return;
        for (int i = size; i < pixels.Length - size; i++)
        {
            if (Owners[i] != Selected) continue;
            if (Owners[i - 1] != Selected || Owners[i + 1] != Selected ||
                Owners[i - size] != Selected || Owners[i + size] != Selected)
                pixels[i] = new Color32(255, 223, 117, 255);
        }
    }
}
