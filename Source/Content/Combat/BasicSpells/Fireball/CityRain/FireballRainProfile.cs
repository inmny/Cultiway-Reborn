using System.Diagnostics;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

/// <summary>记录城区火雨的提交量，只在采样时计时。</summary>
internal static class FireballRainProfile
{
    internal struct Sample
    {
        public int MeshBytes, Clouds;
        public long SimulationTicks, DrawingTicks, UploadTicks;
    }

    internal static bool Enabled = false;
    internal static Sample Frame;

    internal static void BeginFrame()
    {
        if (Enabled) Frame = default;
    }

    internal static long Stamp() => Enabled ? Stopwatch.GetTimestamp() : 0;

    internal static void AddSimulation(long start)
    {
        if (start != 0) Frame.SimulationTicks += Stopwatch.GetTimestamp() - start;
    }

    internal static void AddDrawing(long start)
    {
        if (start != 0) Frame.DrawingTicks += Stopwatch.GetTimestamp() - start;
    }

    internal static void AddUpload(long start, int meshBytes)
    {
        if (start == 0) return;
        Frame.UploadTicks += Stopwatch.GetTimestamp() - start;
        Frame.MeshBytes += meshBytes;
    }

    internal static void RecordClouds(int count, int bytes)
    {
        if (!Enabled) return;
        Frame.Clouds += count;
        Frame.MeshBytes += bytes;
    }
}
