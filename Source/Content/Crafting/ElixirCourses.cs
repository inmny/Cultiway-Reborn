using System;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Core;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

/// <summary>每个人的一份用药记录。多丸各自结清，只给最早的时刻排队。</summary>
internal struct ElixirCourse : IComponent
{
    /// <summary>控制单人常驻成本，成品数量不受影响。</summary>
    internal const int Limit = 6;
    /// <summary>只存未结束的药，按服用顺序排列。</summary>
    public List<DoseTrack> Tracks;
    /// <summary>当前最长的剩余段数，供原有人口记录读取。</summary>
    public int Portions;
    /// <summary>所在世界的下一次结算时间。</summary>
    public double NextAt;
    /// <summary>供观察者读取的在服药效合计。</summary>
    public float Applied;

    /// <summary>同一方必须先炼完。其他方按体内余量判断。</summary>
    internal readonly bool Allows(string formula)
    {
        if (Tracks == null) return true;
        if (Tracks.Count >= Limit) return false;
        foreach (var track in Tracks) if (track.Formula == formula) return false;
        return true;
    }

    /// <summary>按物性算入体时的吸收和损耗。寒热相冲优先，清心配补血、净化配聚雷可调和。</summary>
    internal readonly (float Efficiency, float Waste) Mix(in ElixirProfile profile)
    {
        if (Tracks == null) return (1, 0);
        float factor = 1, waste = 0;
        foreach (var track in Tracks)
        {
            if ((profile.Structure & MaterialStructure.Cold) != 0 && (track.Structure & MaterialStructure.Heat) != 0 ||
                (profile.Structure & MaterialStructure.Heat) != 0 && (track.Structure & MaterialStructure.Cold) != 0)
            {
                factor -= .35f;
                waste += .3f;
                continue;
            }
            if ((profile.Kind, track.Kind) is (MedicineKind.Mind, MedicineKind.Blood) or (MedicineKind.Blood, MedicineKind.Mind)
                or (MedicineKind.Marrow, MedicineKind.Storm) or (MedicineKind.Storm, MedicineKind.Marrow))
                factor += .15f;
            else if (profile.Kind == track.Kind) factor -= .12f;
        }
        return (Math.Max(.25f, Math.Min(1.3f, factor)), Math.Min(1, waste));
    }

    /// <summary>新药入体时只需更新最早期限。</summary>
    internal void Add(ActorExtend owner, DoseTrack track)
    {
        Tracks ??= new List<DoseTrack>(2);
        Tracks.Add(track);
        Store(owner);
    }

    /// <summary>按服药顺序推进，记录实际反馈，未到期的药不会反复执行。</summary>
    internal void Settle(ActorExtend owner, bool hurt = false, Actor attacker = null)
    {
        double now = DoseTrack.Now(owner.Base);
        for (int i = 0; i < Tracks.Count;)
        {
            var track = Tracks[i];
            if (hurt || track.NextAt <= now) track.Advance(owner, now, hurt, attacker);
            if (track.Portions > 0) { i++; continue; }
            Tracks.RemoveAt(i);
            track.Finish(owner.Base);
        }
        Store(owner);
    }

    /// <summary>每次换药后重算单个到期点，末丸结清时归还调度位置。</summary>
    internal void Store(ActorExtend owner)
    {
        if (Tracks.Count == 0)
        {
            owner.E.RemoveComponent<ElixirCourse>();
            ElixirCourseSystem.Unschedule(owner);
            return;
        }
        NextAt = double.MaxValue;
        Portions = 0;
        Applied = 0;
        foreach (var track in Tracks)
        {
            Applied += track.Applied;
            NextAt = Math.Min(NextAt, track.NextAt);
            Portions = Math.Max(Portions, track.Portions);
        }
        owner.E.AddComponent(this);
        ElixirCourseSystem.Schedule(owner, NextAt);
    }
}
