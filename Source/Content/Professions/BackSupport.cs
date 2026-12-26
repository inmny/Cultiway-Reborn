using System;
using System.Collections.Generic;
using Cultiway.Content.CreatureCompositions.Visuals;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>承托面的尺寸来自身体自然帧，使用地面格为单位。只有选取身体时读取原图。</summary>
internal readonly struct BackSupport(float height, float span, float width, float step, SeatTrack track = null, float pixel = 0)
{
    /// <summary>背高、可坐长度、躯干厚度和一步的距离。</summary>
    internal readonly float Height = height, Span = span, Width = width, Step = step;
    /// <summary>有活动脊背或多个座位时以制作表为准。</summary>
    internal readonly SeatTrack Track = track;
    internal readonly float Pixel = pixel;

    /// <summary>乘客数量不含驭者。</summary>
    internal int Capacity => Track == null ? 0 : (Track.Frames[0].Length - 4) / 2;
    /// <summary>主座与副座共享同一帧和同一背线。</summary>
    internal Vector2 Seat(int frame, int passenger = -1)
    {
        if (Track == null) return new Vector2(0, Height);
        var row = Track.Frames[frame];
        int i = passenger < 0 ? 0 : 4 + 2 * passenger;
        return new Vector2(row[i] - row[0], row[2] - row[i + 1]) * Pixel;
    }

    /// <summary>同一原图只测量一次。换世界时与姿态画布一起回收。</summary>
    private static readonly Dictionary<Sprite, Profile> profiles = new();

    /// <summary>原帧中可承托的背线和颈部边界，按默认朝左的像素坐标表示。</summary>
    internal readonly struct Profile(int seat, int top, int length, int depth, int neck)
    {
        internal readonly int Seat = seat, Top = top, Length = length, Depth = depth, Neck = neck;
    }

    /// <summary>取有连续实体支撑的中段。去掉隆起的头颈、细尾和透明留白，已有部位表优先。</summary>
    internal static Profile Measure(Actor animal, Sprite sprite)
    {
        if (profiles.TryGetValue(sprite, out var result)) return result;
        var pixels = CreatureAppearanceService.ReadPixels(sprite);
        var regions = NativeCreatureRegions.Get(animal, sprite)?.Regions;
        int w = Mathf.RoundToInt(sprite.rect.width), h = Mathf.RoundToInt(sprite.rect.height);
        if (w < 4 || h < 3 || pixels.Length != w * h) return default;
        var roof = new int[w];
        var depth = new int[w];
        for (int x = 0; x < w; x++)
        for (int y = h - 1; y >= 0; y--)
        {
            int i = y * w + x;
            if (pixels[i].a < 96 || regions != null && regions[i] != "torso")
            {
                if (depth[x] >= 2) break;
                depth[x] = 0;
                continue;
            }
            if (depth[x]++ == 0) roof[x] = y + 1;
        }
        int centre = w / 2, rear = w * 2 / 3;
        int top = Math.Max(roof[centre], roof[rear]);
        if (Math.Abs(roof[centre] - roof[rear]) > 2) top = Math.Min(roof[centre], roof[rear]);
        int x0 = centre, x1 = centre;
        bool Solid(int x) => depth[x] >= 2 && Math.Abs(roof[x] - top) <= 1;
        while (x0 > w / 4 && Solid(x0 - 1)) --x0;
        while (x1 < w - 1 && Solid(x1 + 1)) ++x1;
        int seat = (x0 + x1 + 1) / 2;
        int thickness = Math.Min(depth[seat], Math.Min(depth[Math.Max(0, seat - 1)], depth[Math.Min(w - 1, seat + 1)]));
        return profiles[sprite] = new Profile(seat, roof[seat], x1 - x0 + 1, thickness, x0);
    }

    /// <summary>同一承重与空间判定供两界使用。关系、身份和当前能否行动由各自所在空间确认。</summary>
    internal static bool Fit(Actor keeper, Actor beast, out BackSupport support)
    {
        support = default;
        if (beast.isSapient() || beast.isBaby() || keeper.isBaby() || !keeper.asset.is_humanoid ||
            beast.asset.has_avatar_prefab || beast.stats[strings.S.size] < keeper.stats[strings.S.size] * .8f) return false;
        beast.checkAnimationContainer();
        var frames = beast.animation_container?.idle?.frames;
        if (frames == null || frames.Length == 0 || frames[0] == null) return false;
        var image = frames[0];
        float pixel = beast.actor_scale / image.pixelsPerUnit;
        if (SeatTrack.Read(beast) is { } track)
        {
            if (!track.Matches(beast.animation_container) || track.Span * pixel < keeper.actor_scale * 2.5f) return false;
            int[] row = track.Frames[0];
            support = new BackSupport((row[2] - row[1]) * pixel, track.Span * pixel, track.Depth * pixel,
                image.rect.width * pixel * .6f, track, pixel);
            return true;
        }
        var back = Measure(beast, image);
        float rise = (back.Top - image.pivot.y) * pixel;
        float run = back.Length * pixel;
        float deep = back.Depth * pixel;
        if (run < keeper.actor_scale * 2.5f || deep < keeper.actor_scale * 1.4f || rise <= 0) return false;
        support = new BackSupport(rise, run, deep, Mathf.Max(.35f, image.rect.width * pixel * .68f));
        return true;
    }

    /// <summary>世界退出后不保留原图引用。</summary>
    internal static void Clear() { profiles.Clear(); SeatTrack.Clear(); }
}

/// <summary>给定在场时间和已经提交的运动，求骑手骨盆和重心。离屏战斗不访问贴图。</summary>
internal readonly struct SeatPose(float rise, float forward, float fold, float balance, float aboard)
{
    /// <summary>相对原来站姿的抬升和前移，伏身程度、转身惯性和上鞍程度。</summary>
    internal readonly float Rise = rise, Forward = forward, Fold = fold, Balance = balance, Aboard = aboard;
    /// <summary>骑手的动作参考点与受击边界共用此偏移。</summary>
    internal Vector3 Offset(Vector2 facing) => (Vector3)facing * Forward + Vector3.forward * Rise;
}
