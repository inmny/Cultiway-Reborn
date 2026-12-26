using System;
using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>黑洞在地面露出暗核和三道内弯裂带，亮处随实际作用向中心收拢。</summary>
/// <param name="seed">决定旋涡初始朝向的实例编号。</param>
internal sealed class BlackHoleDrawing(int seed) : IDisposable
{
    /// <summary>外圈消失后，暗核收成一点所需的世界秒数。</summary>
    internal const float TailTime = .24f;

    /// <summary>脉冲从圈沿压到暗核，以及人物接触反馈保留的时间。</summary>
    private const float WaveTime = .30f, MarkTime = .23f;

    /// <summary>三个亮度层次共用相近的紫色，最亮只留给挤压和真实接触。</summary>
    private const string Rim = "#4e3867", Shade = "#201431", Material = "#8358ab",
        Spark = "#d8b4ff", Void = "#130e20", Blocked = "#d498ae";

    /// <summary>需要画到脚边的实际接触和发生时点。</summary>
    private readonly List<(SpellEvent Result, float At)> marks = new();

    /// <summary>上一拍已确认的地面脉冲时点。</summary>
    private float pulseAt = float.NegativeInfinity;

    /// <summary>仅由已确认的地面脉冲和接触推进亮面。</summary>
    /// <param name="result">已发生的作用。</param>
    /// <param name="clock">当前施放时钟。</param>
    internal void Record(in SpellEvent result, float clock)
    {
        if (result.Kind == SpellEventKind.Ground) pulseAt = clock;
        else marks.Add((result, clock));
    }

    /// <summary>先画地面边界，再压出暗核和内卷裂带，最后画实际触点。</summary>
    /// <param name="brush">本次施放的像素画笔。</param>
    /// <param name="frame">当前位置和世界时间。</param>
    /// <param name="radius">实际牵引半径。</param>
    /// <param name="core">实际伤害半径。</param>
    /// <param name="preparing">当前是否仍处于预警。</param>
    internal void Draw(WorldSpellBrush brush, in SpellFrame frame, float radius, float core, bool preparing)
    {
        Vector3 centre = frame.Position;
        float fade = preparing ? .33f + .47f * frame.Progress : Mathf.Clamp01((1f - frame.Progress) * 18f);
        float spin = ((seed & 127) / 128f) * 2f * Mathf.PI - 1.8f * frame.Age;
        DrawEdge(brush, centre, radius, fade, preparing);
        if (preparing)
        {
            DrawCore(brush.BehindActors, centre, core * (.20f + .36f * frame.Progress), spin, fade * .61f, 0f);
            return;
        }

        float wave = Mathf.Clamp01((brush.Clock - pulseAt) / WaveTime);
        DrawArms(brush, centre, radius, core, spin, wave, fade);
        DrawCore(brush.BehindActors, centre, core, spin, fade, Mathf.Sin(wave * Mathf.PI) * wave);
        DrawMarks(brush);
    }

    /// <summary>活动范围和预警都贴着真实地面。障碍后方的圈沿向对面断开。</summary>
    /// <param name="brush">本次施放的像素画笔。</param>
    /// <param name="centre">真实阵心。</param>
    /// <param name="radius">圈沿的世界半径。</param>
    /// <param name="fade">当前整体亮度。</param>
    /// <param name="preparing">预警时让断续的浅色刻痕更醒目。</param>
    private static void DrawEdge(WorldSpellBrush brush, Vector3 centre, float radius, float fade, bool preparing)
    {
        const int sides = 40;
        float step = 2f * Mathf.PI / sides;
        for (int part = 0; part < sides; part++)
        {
            float angle = part * step;
            Vector3 tip = At(centre, radius, angle + step * .5f);
            if (!GroundCoverageV4.Clear(brush.Cast, centre, tip)) continue;
            Vector3 start = At(centre, radius, angle);
            Vector3 end = At(centre, radius, angle + step);
            brush.BehindActors.Line(start, end, .16f, Shade, fade * .82f);
            if (part % 5 < 3)
                brush.BehindActors.Line(start, end, .08f, preparing ? Spark : Material, fade * (preparing ? .84f : .59f));
        }
    }

    /// <summary>三股不等宽的裂带往内扭转，每一拍的亮段沿真实范围从外向里滑过。</summary>
    /// <param name="brush">本次施放的像素画笔。</param>
    /// <param name="centre">真实阵心。</param>
    /// <param name="radius">牵引范围。</param>
    /// <param name="core">中心伤害范围。</param>
    /// <param name="spin">这一帧的旋转角度。</param>
    /// <param name="wave">当前脉冲沿裂带向内的进度。</param>
    /// <param name="fade">当前整体亮度。</param>
    private static void DrawArms(WorldSpellBrush brush, Vector3 centre, float radius, float core, float spin,
        float wave, float fade)
    {
        const int pieces = 12;
        for (int arm = 0; arm < 3; arm++)
        {
            float angle = spin + arm * 2.0944f;
            float outer = radius * (.94f - arm * .06f);
            Vector3 previous = At(centre, outer, angle);
            for (int piece = 1; piece <= pieces; piece++)
            {
                float progress = piece / (float)pieces;
                float distance = Mathf.Lerp(outer, core * .48f, progress);
                Vector3 next = At(centre, distance, angle - 2.10f * progress * progress);
                if (GroundCoverageV4.Clear(brush.Cast, centre, (previous + next) * .5f))
                {
                    float width = Mathf.Lerp(.14f, .59f, progress) * (1f - arm * .12f);
                    brush.BehindActors.Line(previous, next, width, Shade, fade * .91f);
                    brush.BehindActors.Line(previous, next, width * .57f, Rim, fade * (.60f + progress * .36f));
                    float front = wave < 1f ? Mathf.Clamp01(1f - Mathf.Abs(progress - wave) * 6f) : 0f;
                    if (front > 0f)
                        brush.BehindActors.Line(previous, next, width * .40f, Material, fade * front);
                }
                previous = next;
            }
        }
    }

    /// <summary>暗核保持实色，三段亮边绕着内圈缩紧，留下能看见的中心剪影。</summary>
    /// <param name="brush">本次施放的像素画笔。</param>
    /// <param name="centre">真实阵心。</param>
    /// <param name="core">内圈半径。</param>
    /// <param name="spin">这一帧的旋转角度。</param>
    /// <param name="fade">当前整体亮度。</param>
    /// <param name="pressure">亮段接近中心时的压亮量。</param>
    private static void DrawCore(ISpellBrush brush, Vector3 centre, float core, float spin, float fade,
        float pressure)
    {
        brush.Disc(centre, Vector2.one * core, Rim, fade * .67f);
        brush.Disc(centre, Vector2.one * (core * (.68f - pressure * .22f)), Void, fade);
        for (int arc = 0; arc < 16; arc++)
        {
            float angle = spin + arc * .392699f;
            if (arc % 5 >= 3) continue;
            float edge = core * (.91f - (arc % 5) * .074f);
            brush.Line(At(centre, edge, angle), At(centre, edge * .90f, angle - .42f),
                core * (.11f + pressure * .13f), pressure > .57f ? Spark : Material, fade * .88f);
        }
    }

    /// <summary>牵引留下沿真实位移缩短的拖线，内圈受击和挡住时只在实际触点闪亮。</summary>
    /// <param name="brush">本次施放的像素画笔。</param>
    private void DrawMarks(WorldSpellBrush brush)
    {
        for (int index = marks.Count - 1; index >= 0; index--)
        {
            var (hit, at) = marks[index];
            float progress = Mathf.Max(0f, (brush.Clock - at) / MarkTime);
            if (progress >= 1f)
            {
                marks.RemoveAt(index);
                continue;
            }

            float light = 1f - progress;
            if (hit.Kind == SpellEventKind.Pulled && hit.From is { } start)
            {
                Vector3 tip = Vector3.Lerp(start, hit.Point, progress);
                brush.Line(tip, hit.Point, .28f, Shade, light);
                brush.Line(tip, hit.Point, .15f, Material, light);
                brush.Disc(hit.Point, Vector2.one * (.10f + light * .09f), Spark, light);
                continue;
            }

            string colour = hit.Kind == SpellEventKind.Damage ? Spark : Blocked;
            Vector2 side = new(-hit.Direction.y, hit.Direction.x);
            brush.Disc(hit.Point, new Vector2(.28f, .18f) * light, colour, light);
            brush.Line(hit.Point - (Vector3)side * light * .42f, hit.Point + (Vector3)side * light * .42f,
                .12f, colour, light);
        }
    }

    /// <summary>正常结束时立即撤掉外圈，只留短短一拍暗核闭拢。</summary>
    /// <param name="brush">本次施放的像素画笔。</param>
    /// <param name="centre">结束时的阵心。</param>
    /// <param name="core">结束时内圈的半径。</param>
    /// <param name="age">结束后经过的时间。</param>
    internal void Collapse(WorldSpellBrush brush, Vector3 centre, float core, float age)
    {
        if (!GroundCoverageV4.Clear(brush.Cast, centre, centre)) return;
        float remaining = Mathf.Clamp01(1f - age / TailTime);
        DrawCore(brush.BehindActors, centre, core * remaining, -age * 4f, remaining, 0f);
        DrawMarks(brush);
    }

    /// <summary>在地面圆周上取一点。</summary>
    /// <param name="centre">旋涡中心。</param>
    /// <param name="distance">到中心的距离。</param>
    /// <param name="angle">沿地面量的角度。</param>
    private static Vector3 At(Vector3 centre, float distance, float angle) =>
        centre + new Vector3(Mathf.Cos(angle) * distance, Mathf.Sin(angle) * distance, 0f);

    /// <summary>结束后清除尚未画完的接触痕迹。</summary>
    public void Dispose() => marks.Clear();
}
