using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>手绘小景。以人物脚点为原点，横向和纵向都按原画的一格排版。画稿只在登记时组装。</summary>
/// <param name="span">主体的像素宽度，决定放大到手上时的比例。</param>
/// <param name="step">常驻时一个像素占多少地格。</param>
/// <param name="home">随身时的整幅画。</param>
/// <param name="tool">行艺和显相时取出的部分。</param>
/// <param name="daylight">非夜幕时保留的亮度。</param>
internal sealed class InkReel(int span, float step, InkReel.Strip home, InkReel.Strip tool, float daylight = 1)
{
    /// <summary>一个关键姿势。帧序与翻面在落点切换，移动、角度、大小和显隐在途中插值。</summary>
    internal readonly struct Key(float time, float x, float y, int frame = 0, float a = 1,
        float angle = 0, float size = 1, bool back = false, bool flip = false)
    {
        internal readonly float Time = time, X = x, Y = y, Alpha = a, Angle = angle, Size = size;
        internal readonly int Frame = frame;
        internal readonly bool Back = back, Flip = flip;
    }

    /// <summary>一段分件动画。子件沿用父件的支点、倾角和相位，各自有独立的周期。</summary>
    internal sealed class Strip
    {
        /// <summary>逐帧原画或可挂接的下级部件。</summary>
        private readonly PixelImage[] cells;
        /// <summary>同组一起播放的部件，或按姿势索引选取的整组动作。</summary>
        private readonly Strip[] parts;
        /// <summary>为真时每次只取当前动作，移动轨迹不因切换动作而中断。</summary>
        private readonly bool select;
        /// <summary>循环长度、起始时差与最低显示精度。</summary>
        private readonly float duration, shift, detail;
        /// <summary>按秒排序的落点。</summary>
        private readonly Key[] keys;

        internal Strip(float duration, Key[] keys, PixelImage[] cells = null, Strip[] parts = null,
            float shift = 0, float detail = 0, bool select = false)
        {
            this.select = select;
            this.cells = cells;
            this.parts = parts;
            this.keys = keys;
            this.duration = duration;
            this.shift = shift;
            this.detail = detail;
        }

        /// <summary>先采样局部姿势，再换算到上一件的坐标，最后按笔序交给同一画层。</summary>
        internal void Sample(InkLines lines, float time, Vector2 at, float unit, float turn, float opacity, bool rear, bool mirror)
        {
            if (lines.Detail < detail) return;
            time += shift;
            float phase = duration > 0 ? Repeat(time, duration) : 0;
            int i = 0;
            while (i + 1 < keys.Length && keys[i + 1].Time <= phase) i++;
            ref readonly Key a = ref keys[i];
            ref readonly Key b = ref keys[i + 1 == keys.Length ? 0 : i + 1];
            float u = keys.Length == 1 ? 0 : (phase - a.Time) / ((i + 1 == keys.Length ? duration : b.Time) - a.Time);
            opacity *= Lerp(a.Alpha, b.Alpha, u);
            if (opacity <= .01f) return;
            float x = Lerp(a.X, b.X, u) * (mirror ? -unit : unit), y = Lerp(a.Y, b.Y, u) * unit;
            float c = Cos(turn), s = Sin(turn);
            at += new Vector2(x * c - y * s, x * s + c * y);
            turn += Lerp(a.Angle, b.Angle, u) * (mirror ? -1 : 1);
            unit *= Lerp(a.Size, b.Size, u);
            mirror ^= a.Flip;
            rear |= a.Back;
            if (cells != null)
            {
                var image = cells[a.Frame];
                lines.Picture(image, at, image.Width * (mirror ? -unit : unit), turn, opacity, rear);
            }
            if (parts == null) return;
            if (select)
            {
                parts[a.Frame].Sample(lines, time, at, unit, turn, opacity, rear, mirror);
                return;
            }
            foreach (var child in parts) child.Sample(lines, time, at, unit, turn, opacity, rear, mirror);
        }
    }

    /// <summary>固定在父件上的图。</summary>
    internal static Strip Pin(PixelImage image, float x = 0, float y = 0, bool back = false) =>
        new(0, [new(0, x, y, back: back)], [image]);

    /// <summary>等时换帧，重复的帧决定停留时长。</summary>
    internal static Strip Cycle(float seconds, float x, float y, params PixelImage[] cells)
    {
        Key[] poses = new Key[cells.Length];
        for (int i = 0; i < poses.Length; i++) poses[i] = new Key(i * seconds / poses.Length, x, y, i);
        return new Strip(seconds, poses, cells);
    }

    /// <summary>按笔序将部件装在同一个支点。</summary>
    internal static Strip Bind(params Strip[] parts) => new(0, [new(0, 0, 0)], parts: parts);

    /// <summary>随行只读人物本场时间、行走拖尾与起手权重。</summary>
    internal void Carry(InkLines lines, in InkPose p, in Pigment ink)
    {
        // 工序入场后只允许一件主体。退场时沿同一路径归位。
        float fade = Clamp01(1 - 4 * p.Working);
        if (fade <= .01f) return;
        Vector2 at = p.At + p.X * .16f + new Vector2(-.39f, .5f) * ((1 - fade) * p.Scale);
        home.Sample(lines, p.Time, at, step * p.Scale, 0, fade * (p.Night ? 1 : daylight), false, false);
    }

    /// <summary>交给工序或法相的画稿沿用同一份分件。</summary>
    internal void Draw(InkLines lines, float time, Vector2 at, float width, float roll, float alpha, bool rear) =>
        tool.Sample(lines, time, at, Abs(width) / span, roll, alpha, rear, width < 0);
}
