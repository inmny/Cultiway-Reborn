using Newtonsoft.Json;
using Cultiway.Content.Combat.SkillV4;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>闪光与地表余势只保留接触时的数值，不持有人物和地块。</summary>
    internal readonly struct SkyContact(Vector2 foot, int seed, double time, Sky source, Trace trace)
    {
        internal readonly Vector2 Foot = foot;
        internal readonly double Time = time;
        internal readonly Sky Source = source;
        internal readonly int Ordinal = System.Math.Max(0, source.Hits - 1);
        internal Pattern Rule => Source?.Rule;
        internal readonly int Seed = seed;
        internal readonly Trace Result = trace;
    }

    /// <summary>接触介质和实际结果可组合。落雷表示原版已经接受一次调用。</summary>
    [System.Flags]
    internal enum Trace { None = 0, Water = 1, Bolt = 2, Ore = 4, Quenched = 8, Fed = 16, Joined = 32 }

    /// <summary>同世界的短时画面回执。高倍速覆盖最旧的，永不积压或重播。</summary>
    [JsonIgnore] internal readonly SkyContact[] Contacts = new SkyContact[128];
    [JsonIgnore] private int cursor;

    /// <summary>在正式作用的格心记录，活跃画面与游戏结算同属主线程。</summary>
    private void Remember(Sky sky, WorldTile tile, Trace result)
    {
        if ((result & (Trace.Bolt | Trace.Ore | Trace.Quenched)) != 0)
        {
            string material = (result & Trace.Bolt) != 0 ? SpellV4Decorations.Lightning :
                (result & Trace.Quenched) != 0 ? SpellV4Decorations.Fire : SpellV4Decorations.Earth;
            SurfaceAftermath.Record(tile, material, 1.1f, sky.Direction, (result & (Trace.Water | Trace.Quenched)) != 0);
        }
        if (sky.Receipt is { } log)
        {
            if ((result & Trace.Fed) != 0) log.Fed++;
            if ((result & Trace.Bolt) != 0) log.Bolt++;
            if ((result & Trace.Ore) != 0) log.Ore++;
            if ((result & Trace.Joined) != 0) log.Linked++;
            if ((result & Trace.Quenched) != 0) log.Quenched++;
        }
        Contacts[cursor] = new SkyContact(new Vector2(tile.x + .5f, tile.y + .5f), sky.Seed + sky.Hits,
            World.world.getCurWorldTime(), sky, result);
        cursor = (cursor + 1) % Contacts.Length;
    }
}
