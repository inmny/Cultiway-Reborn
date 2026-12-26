using System;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Components;

/// <summary>随永久身份保存。零值是尚未参与机会的占位，不必逐月遍历所有人物。</summary>
public struct Qiyun : IComponent
{
    /// <summary>先天容量。临时属性不写回此值。</summary>
    public float MaxValue;
    /// <summary>最近结算时的个人余额、厄运和短期已支用额度。</summary>
    public float Value, Burden, Spent;
    /// <summary>本月防御单独限额。连续环境来源按类型去重，不为每次受击建表。</summary>
    public float GuardSpent;
    public uint Hazards;
    /// <summary>正式判定序号，查询和预览不累加。</summary>
    public long Sequence;
    /// <summary>已结算到的个人月数与最后一次明显转机。</summary>
    public double Settled;
    public int LastPurpose, LastYear;
    public float LastCost;
    public bool Blessed;

    /// <summary>名册与活动人物使用相同的先天命数。单独分出少数高潜力者。</summary>
    public static float Potential(long seed, long person)
    {
        uint value = FortuneSample.Mix(seed, person, 37);
        return 60 + Band(seed, person) * 20 + value % 20 + (value % 997 == 0 ? 120 : 0);
    }

    /// <summary>命格倾向只依赖永久身份和用途。读取不会创建组件或消耗序号。</summary>
    public static double Aptitude(long seed, long person, int purpose) =>
        .75 + .5 * new FortuneSample(seed, 0, person, 0, purpose, 0, 41).Unit();

    /// <summary>批量判定使用同一命数区间，不需要读取每个人的组件。</summary>
    internal static int Band(long seed, long id) => (int)((id ^ seed) & 3);

    /// <summary>按当前空间的时钟换算月份，不因跨门多领一份。</summary>
    internal static double Month(double time) => WorldCalendar.CalendarTime(time) / (WorldCalendar.DaySeconds * 30d);

    /// <summary>在副本上计算到期恢复，查询结果无需写回。</summary>
    public void Advance(double month, float capacity)
    {
        double elapsed = Math.Floor(month - Settled);
        if (elapsed > 0)
        {
            Value += (float)Math.Min(elapsed, 24) * capacity / 24f;
            Burden = Math.Max(0, Burden - (float)elapsed);
            Spent = GuardSpent = 0;
            Hazards = 0;
            Blessed = false;
            Settled += elapsed;
        }
        Value = Math.Min(capacity, Math.Max(0, Value));
    }

    /// <summary>读取有效上限和当前运势，供界面和正式行动共用。</summary>
    public static Qiyun Read(ActorExtend owner, out float capacity)
    {
        Actor actor = owner.Base;
        owner.TryGetComponent(out Qiyun q);
        double now = Month(ModClass.I.SubWorldManager?.TimeOf(actor) ?? World.world.getCurWorldTime());
        if (q.MaxValue <= 0)
        {
            q.MaxValue = Potential(World.world.map_stats.life_dna, actor.id);
            q.Value = q.MaxValue * .55f;
            q.Settled = now;
        }
        capacity = Math.Max(0, actor.stats[WorldboxGame.BaseStats.MaxQiyun.id]);
        if (capacity == 0 && actor.stats[WorldboxGame.BaseStats.MaxQiyun.id] == 0) capacity = q.MaxValue;
        q.Advance(now, capacity);
        return q;
    }

    /// <summary>已经发生过的机会才保存额外数据。</summary>
    internal static Qiyun? Capture(ActorExtend actor) =>
        actor.TryGetComponent(out Qiyun value) && value.MaxValue > 0 ? value : null;
}
