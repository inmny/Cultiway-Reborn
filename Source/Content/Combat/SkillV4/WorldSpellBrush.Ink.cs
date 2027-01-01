using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellBrush : IInkTarget
{
    /// <summary>只记一拍已确认的触点。不持有原始人物或世界对象。</summary>
    private readonly struct Echo(InkPattern pattern, InkPose pose, Pigment color, float at, float duration, float margin, float groundRank = -1)
    {
        internal readonly InkPattern Pattern = pattern;
        internal readonly InkPose Pose = pose;
        internal readonly InkPath Shape=pose.Path?.Snapshot();
        internal readonly Pigment Color = color;
        internal readonly float At = at, Duration = duration, Margin = margin;
        internal readonly float GroundRank = groundRank;
    }

    /// <summary>仅有余势的施放才需要这张表。</summary>
    private List<Echo> echoes;

    /// <summary>将本拍的局部坐标交给所属场地，施法源只负责确定出口。</summary>
    internal bool Paint(InkPattern pattern, in InkPose pose, in Pigment color, float margin = .4f, bool decoration = false) =>
        Cast.Batch?.Ink.Add(this, pattern, pose, color, margin, decoration) == true;

    /// <summary>同一副骨架托起主笔与旁支。后招另用自己的身法，不把前招的锋、弦或阵眼重复画上。</summary>
    internal void Figure(InkPattern pattern, in InkPose pose, in Pigment color, float margin,int? source = null)
    {
        if (!Paint(pattern,pose,color,margin) || Cast.Emphasis is not { } mark ||
            Cast.PartAt(source ?? pose.Seed) is not { IsFollowUp:false }) return;
        Paint(mark,pose,color,margin);
    }

    /// <summary>滚动实体统一用已走距离限制成形半径，岩面、地影和尾尘使用同一落脚点。</summary>
    /// <param name="frame">本拍真实位置和朝向。</param>
    /// <param name="distance">已经滚过的路程。</param>
    /// <param name="limit">包含实际规模的半径上限。</param>
    /// <param name="surface">翻动表面的画法。</param>
    internal void RollingRock(in SpellFrame frame, float distance, float limit, in Pigment surface)
    {
        float radius = Mathf.Min(distance, limit);
        if (radius <= .01f) return;
        Vector2 foot = InkPose.Project(frame.Position);
        var pose = new InkPose(foot + Vector2.up * (radius * HeightProjection),
            Vector2.right * radius, Vector2.up * radius, frame.Age,
            distance / radius * (frame.Forward.x < 0 ? -1 : 1), frame.DetailScale, Seed + frame.Seed, frame.Forward, ground: frame.Position.y);
        if (!Paint(InkPatterns.Tumble, pose, surface, radius + 1f)) return;
        if (Config.shadows_active) Shade.Shadow(frame.Position, radius, radius * .56f);
        Paint(InkPatterns.Wake, new(foot, -frame.Forward, frame.Side, frame.Age, 0, radius, pose.Seed),
            surface, radius + 1f, decoration: true);
    }

    /// <summary>本拍结算时距真实触点的秒数。</summary>
    internal float FeedbackAge;

    /// <summary>按从接触开始的时间播放。跳过画面不影响真实寿命。</summary>
    internal void After(InkPattern pattern, in InkPose pose, in Pigment color, float duration, float margin = 1f, float age = 0)
    {
        if (age < duration) (echoes ??= new()).Add(new(pattern, pose, color, elapsed - age, duration, margin));
    }

    /// <summary>一次点燃、回冻或退水可交付数百格。只在已改变的地块上取八处相隔的余势。
    /// 优先级由落脚格和来势决定。已画出的余势不挪位，不干预逐格结算与接招。</summary>
    internal void GroundEcho(InkPattern pattern, in InkPose pose, in Pigment color, float duration, float margin)
    {
        if (FeedbackAge >= duration) return;
        int seed = unchecked(pose.Seed * 7577 + Mathf.FloorToInt(pose.At.x) * 7883 +
            Mathf.FloorToInt(pose.At.y) * 6971);
        float rank = global::PixelFx.PixelMotion.Noise(seed, 23);
        float at = elapsed - FeedbackAge;
        int count = 0, nearest = -1, weakest = -1;
        float lowest = rank;
        echoes ??= new();
        for (int j = echoes.Count - 1; j >= 0; j--)
        {
            var prior = echoes[j];
            if (prior.GroundRank < 0 || elapsed - prior.At >= prior.Duration || prior.Pattern != pattern) continue;
            count++;
            if ((prior.Pose.At - pose.At).sqrMagnitude < 3.8f)
            {
                if (prior.At != at || nearest >= 0 || prior.GroundRank >= rank) return;
                nearest = j;
            }
            if (prior.At == at && prior.GroundRank < lowest)
            {
                lowest = prior.GroundRank;
                weakest = j;
            }
        }
        const int limit = 8;
        int replace = nearest >= 0 ? nearest : count >= limit ? weakest : -1;
        if (replace < 0 && count >= limit) return;
        var echo = new Echo(pattern, pose, color, at, duration, margin, rank);
        if (replace >= 0) echoes[replace] = echo;
        else echoes.Add(echo);
    }

    /// <summary>按当前时点还原持续中的余势，过期不补播。</summary>
    private void DrawEchoes()
    {
        if (echoes == null) return;
        for (int i = 0; i < echoes.Count;)
        {
            Echo echo = echoes[i];
            float age = elapsed - echo.At;
            if (age >= echo.Duration)
            {
                echoes.RemoveAt(i);
                continue;
            }
            InkPose pose = echo.Pose;
            Paint(echo.Pattern, new(pose.At, pose.X, pose.Y, pose.Time + age, age / echo.Duration, pose.Scale, pose.Seed,
                    pose.Extrusion, pose.Motion, pose.Behind, age, pose.Flow, pose.Ground,
                    pose.Working,pose.Night,pose.Section,echo.Shape,pose.Contents,pose.Tension,pose.Token,pose.Stroke,removed:pose.Removed),
                echo.Color, echo.Margin);
            i++;
        }
    }

    /// <summary>演武使用自己的画框。其它场地在主线程确认是否可见，再使用本拍固定的镜头。</summary>
    public bool Visible(SpellInkBatch batch, in InkPose pose, float margin, out float detail)
    {
        detail = 1f;
        if(closed)return false;
        if (canvas.IsPreview) return true;
        return root != null && root.gameObject.activeInHierarchy &&
            batch.InView(pose, Cast?.Local != null || Cast==null&&localFrame ? (Vector2)root.position : Vector2.zero, margin, out detail);
    }

    /// <summary>已有世界画布共用像素原点，三角形按原顺序写入，避免每个面临时建数组。</summary>
    void IInkTarget.Apply(InkLines lines)
    {
        if(closed||Cast?.Ended==true)return;
        Vector2 corner = new(worldArea.xMin, worldArea.yMax);
        // 没有主动拆件的复合画也要保持笔顺，不能让同深度的底色随机盖过贴片。
        canvas.Bind(WorldPlane.Upright(lines.Ground),lines.Marks.Count);
        int next = 0;
        for (int i = 0; i < lines.Marks.Count; i++)
        {
            lines.BindPart(canvas, i, ref next);
            var mark = lines.Marks[i];
            mark.Draw(mark.Rear ? RearSurface : canvas, corner, Density);
        }
        canvas.Publish();
        behind?.Surface.Publish();
    }
}
