using System;
using System.Collections.Generic;

namespace Cultiway.Core;

/// <summary>一张场的非流动部分。由该场所有者串行交割，按占用格子遍历，无人物引用。</summary>
internal sealed class ResourceDeposits
{
    private readonly Dictionary<int, float> stock = new();
    private readonly List<int> tiles = new();
    internal double Phase;
    internal int Count => stock.Count;
    internal float Read(int tile) => stock.Count != 0 && stock.TryGetValue(tile, out var n) ? n : 0;
    internal void Add(int tile, float amount)
    {
        if (amount > 0) stock[tile] = Read(tile) + amount;
    }

    internal float Take(int tile, float request)
    {
        float n = Read(tile);
        if (n <= 0 || request <= 0) return 0;
        if (request >= n) stock.Remove(tile);
        else stock[tile] = n - request;
        return Math.Min(n, request);
    }

    /// <summary>按完整时段释放，细碎尾数一次归入游离场。位移和天气不会改变已经给付的总量。</summary>
    internal void Advance(double days, double period, float halfLife, Action<int, float> release)
    {
        if (days <= 0 || halfLife <= 0 || period <= 0) return;
        Phase += days;
        if (Phase < period) return;
        double elapsed = Math.Floor(Phase / period) * period;
        Phase -= elapsed;
        if (stock.Count == 0) return;
        float fraction = (float)(1 - Math.Pow(.5, elapsed / halfLife));
        tiles.Clear();
        tiles.AddRange(stock.Keys);
        foreach (int tile in tiles)
        {
            float n = stock[tile];
            float amount = n * fraction;
            release(tile, Take(tile, n - amount < .01f ? n : amount));
        }
    }

    internal void Overlay(float[] totals)
    {
        foreach (var pair in stock) totals[pair.Key] += pair.Value;
    }

    internal Dictionary<int,float> Capture() => stock.Count > 0 ? new(stock) : null;
}
