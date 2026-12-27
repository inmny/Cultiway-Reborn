using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>同一自然动作各帧的承载位置。第一行为停驻，其余依次对应运动帧。</summary>
internal sealed class SeatTrack
{
    /// <summary>巡航高度和一个完整动作的秒数。</summary>
    public float Flight, Cycle;
    /// <summary>能否浮渡，承载面是否足以站立。</summary>
    public bool Float, Standing;
    /// <summary>实际承载面的有效长度与厚度，单位为原图像素。</summary>
    public int Span, Depth;
    /// <summary>从左上角数起，依次为主座、脚下基线、有效图像底边及其余座位的横纵坐标对。</summary>
    public int[][] Frames;

    /// <summary>本次资源版本的只读制作表，不保存人物引用。</summary>
    private static Dictionary<string, SeatTrack> tracks;

    /// <summary>只在上鞍时核对制作资料。未声明的走兽继续按自然背线识别。</summary>
    internal static SeatTrack Read(Actor animal)
    {
        if (tracks == null)
        {
            string file = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content/BodyVisuals/supports.json");
            var rows = JsonConvert.DeserializeObject<Dictionary<string, SeatTrack>>(File.ReadAllText(file));
            foreach (var item in rows)
            {
                var path = item.Value;
                if (path.Cycle <= 0 || path.Flight < 0 || path.Span < 1 || path.Depth < 1 ||
                    path.Frames == null || path.Frames.Length < 2)
                    throw new InvalidDataException("承载资料不完整 " + item.Key);
                foreach (int[] points in path.Frames)
                    if (points.Length != path.Frames[0].Length || points.Length < 4 ||
                        points.Length % 2 != 0 || points[2] < points[1])
                        throw new InvalidDataException("座位数或基线有误 " + item.Key);
            }
            tracks = rows;
        }
        return tracks.TryGetValue(animal.asset.id, out var track) ? track : null;
    }

    /// <summary>制作点只跟原帧绑定，不能把贴图留白或图内自带的阴影算进身体高度。</summary>
    internal bool Matches(AnimationContainerUnit animation)
    {
        if (animation?.idle?.frames == null || animation.idle.frames.Length == 0 ||
            animation.walking?.frames?.Length != Frames.Length - 1) return false;
        for (int i = 0; i < Frames.Length; i++)
        {
            Sprite sprite = i == 0 ? animation.idle.frames[0] : animation.walking.frames[i - 1];
            var points = Frames[i];
            if (sprite == null || points[3] > sprite.rect.height) return false;
            for (int j = 0; j < points.Length; j += 2)
                if (j != 2 && (points[j] < 0 || points[j] >= sprite.rect.width || points[j+1] < 0 ||
                    points[j+1] >= points[3])) return false;
        }
        return true;
    }

    /// <summary>重载资源时释放制作表。</summary>
    internal static void Clear() => tracks = null;
}

/// <summary>搭载物在所属世界的数值状态，只有已结伴的实体才持有。时间步不读取贴图。</summary>
internal struct SeatMotion
{
    /// <summary>真实离地高度、步态、座位帧和当前水面状态。</summary>
    internal float Altitude, Cycle;
    internal int Frame;
    internal bool Water;
    /// <summary>垂直速度、上一次推进、停止滑翔的时刻。</summary>
    private float climb;
    private double last, glide;
    /// <summary>本轮支撑是否正在主图或独立战场上空。</summary>
    internal bool Local;

    /// <summary>步行、起飞、盘旋、俯冲和降落共用同一套速度约束。飞过水面不能突然跌落。</summary>
    internal void Advance(in BackSupport back, double now, bool moving, float enemyDistance, bool water, bool local)
    {
        var track = back.Track;
        if (track == null) return;
        float dt = last <= 0 ? 0 : Mathf.Clamp((float)(now - last), 0, .2f);
        last = now;
        Local = local;
        bool engaged = enemyDistance >= 0;
        float ceiling = track.Flight;
        if (moving || engaged) glide = now + 1.25;
        bool flying = ceiling > 0 && (now < glide || water && !track.Float);
        Water = water && track.Float && !flying;
        float dest = flying ? ceiling : Water ? .13f : 0;
        if (flying && engaged)
            dest *= Mathf.Lerp(.25f, 1, Mathf.InverseLerp(1, 7, enemyDistance));
        bool cycling = moving || Water || flying || Altitude > .16f;
        if (cycling) Cycle = Mathf.Repeat(Cycle + dt / track.Cycle, 1);
        if (flying) dest += Mathf.Sin(Cycle * Mathf.PI * 2) * .12f;
        float rate = Mathf.Max(1, ceiling * 1.6f);
        climb = Mathf.MoveTowards(climb, Mathf.Clamp((dest - Altitude) * 4, -rate, rate), rate * dt * 4);
        Altitude = Mathf.Clamp(Altitude + climb * dt, 0, ceiling + .18f);
        if (dest == 0 && Altitude < .03f) Altitude = climb = 0;
        Frame = cycling ? 1 + Mathf.Min(track.Frames.Length - 2, (int)(Cycle * (track.Frames.Length - 1))) : 0;
    }
}
