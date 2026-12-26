using System;
using System.Collections.Generic;
using Cultiway.Core.Performance;

namespace Cultiway.Content;

public static partial class WorldWakanService
{
    private static Core.ResourceDeposits sediment = new();
    /// <summary>存档分开写两层。普通读取及显示仍提供两层合计。</summary>
    internal static float Mobile(int tile) => dirtyValues[tile];

    private static ScalarMapDiffusion cleanField, dirtyField;
    /// <summary>只登记净灵的实际提取，扩散和脉节间调拨不计入。</summary>
    private static readonly Dictionary<int, float> consumption = new();

    internal static float RecentConsumption(int tile) => consumption.TryGetValue(tile, out float value) ? value : 0;
    /// <summary>消费账在供给完成后移交，借用只到本次月结结束。</summary>
    internal static Dictionary<int, float> Withdrawals => consumption;
    internal static void CloseConsumptionMonth() => consumption.Clear();

    internal static DiffusionState CaptureDiffusion() => new()
    {
        CleanSeconds = cleanField.Elapsed,
        DirtySeconds = dirtyField.Elapsed,
        Deposits = sediment.Capture(),
        Phase = sediment.Phase,
        Consumption = new Dictionary<int, float>(consumption)
    };

    internal static void RestoreDiffusion(DiffusionState state)
    {
        if (state == null) return;
        sediment.Phase = state.Phase;
        if (state.Deposits != null)
            foreach (var pair in state.Deposits)
            {
                sediment.Add(pair.Key, pair.Value);
                CultivationField.Signal(CultivationResources.TileDirtyWakan, pair.Key, GetDirty(pair.Key));
            }
        cleanField.Elapsed = state.CleanSeconds;
        dirtyField.Elapsed = state.DirtySeconds;
        foreach (var pair in state.Consumption) consumption[pair.Key] = pair.Value;
    }

    private static void ResetDiffusion(int mapWidth, int mapHeight)
    {
        sediment = new();
        CultivationField.ClearSites();
        consumption.Clear();
        cleanField?.Dispose();
        dirtyField?.Dispose();
        cleanField = mapWidth > 0 ? new ScalarMapDiffusion(mapWidth, mapHeight) : null;
        dirtyField = mapWidth > 0 ? new ScalarMapDiffusion(mapWidth, mapHeight) : null;
    }

    /// <summary>两张场按同一日历月推进。沿用旧档的 10.24 单位一轮，保留未发布的轮数和相位。</summary>
    internal static void DiffuseDays(double days, bool clean)
    {
        float delta = (float)(days * (ScalarMapDiffusion.Interval / Cultiway.Const.TimeScales.DaysPerMonth));
        Core.Testing.ExperimentSession.Current?.Add("spread.due", (clean ? 2 : 1) * days / Cultiway.Const.TimeScales.DaysPerMonth);
        sediment.Advance(days, Core.WorldCalendar.ShiftDays, CultivationResources.TileDirtyWakan?.HalfLifeDays ?? 0, Release);
        Diffuse(delta, clean);
    }

    private static void Release(int tile, float amount)
    {
        Flow(tile, amount);
        Core.Testing.ExperimentSession.Current?.Add("ecology.released", amount);
    }

    /// <summary>净灵与浊气各自发布。关闭净灵扩散时暂停该层计时，浊气照常运行。</summary>
    internal static void Diffuse(float delta, bool clean)
    {
        if (clean) displayPending |= cleanField.Advance(ref cleanValues, delta, MaximumValue);
        displayPending |= dirtyField.Advance(ref dirtyValues, delta, MaximumValue);
    }
}

/// <summary>存档使用最近发布的库存，尚未发布的时长随档保留，读档后从该库存重算。</summary>
internal sealed class DiffusionState
{
    public double CleanSeconds, DirtySeconds, Phase;
    public Dictionary<int, float> Deposits;
    public Dictionary<int, float> Consumption;

    internal bool Valid(int count)
    {
        if (Consumption == null || !(CleanSeconds >= 0 && CleanSeconds <= double.MaxValue) ||
            !(DirtySeconds >= 0 && DirtySeconds <= double.MaxValue)) return false;
        if (!(Phase >= 0 && Phase < Core.WorldCalendar.ShiftDays)) return false;
        if (Deposits != null)
            foreach (var pair in Deposits)
                if ((uint)pair.Key >= count || !(pair.Value > 0 && pair.Value <= WorldWakanService.MaximumValue)) return false;
        foreach (var pair in Consumption)
            if ((uint)pair.Key >= count || !(pair.Value > 0 && pair.Value <= float.MaxValue)) return false;
        return true;
    }
}
