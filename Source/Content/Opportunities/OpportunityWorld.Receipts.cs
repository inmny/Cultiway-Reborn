using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>只为在场天象保存进度。已结束的诊断明细随世界释放，不进入史册存档。</summary>
    internal sealed class SkyReceipt
    {
        public long Id;
        public int Tile, Delivered, Bolt, Ore, Fed, Quenched, Linked, Escapes, Visits;
        public double Start, Clean, Dirty, Rinsed, Spent, Purity, Drained, Heaven, Land;
        public string Name, Cause, Age, Route, Deposit;
    }

    [JsonIgnore] internal readonly Queue<SkyReceipt> CompletedSkies = new();

    private void CompleteSky(Sky sky)
    {
        if (sky.Receipt == null) return;
        if (CompletedSkies.Count >= 16) CompletedSkies.Dequeue();
        CompletedSkies.Enqueue(sky.Receipt);
    }
}
