using System;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.SpiritVeins;

public sealed partial class SpiritVeinManager
{
    /// <summary>同一张地图重复使用的供给缓冲。</summary>
    private float[] incoming = Array.Empty<float>(), limits = Array.Empty<float>(), budgets = Array.Empty<float>(), needs = Array.Empty<float>();
    private SupplyWeights[] totals = Array.Empty<SupplyWeights>(), weights = Array.Empty<SupplyWeights>();
    private readonly FieldDemand demand = new();
    private bool[] covered = Array.Empty<bool>();

    /// <summary>缓冲只归当前地图持有，脉段重排或地图改变时按需调整。</summary>
    private static void Reset<T>(ref T[] buffer, int length)
    {
        if (buffer.Length != length) buffer = new T[length];
        else Array.Clear(buffer, 0, length);
    }

    /// <summary>依次处理源头、调拨、供给、消费与污染。</summary>
    internal void UpdateMonth()
    {
        if (!IsReady || !WorldWakanService.IsInitialized) return;
        var climate = OpportunityWorld.Current;
        float tide = climate.BeginSupply();
        RecoverSections(tide);
        TransferBetweenSections();
        SupplyField();
        climate.CloseSupply();
        WorldWakanService.CloseConsumptionMonth();
        UpdateSectionPollution();
        PropagatePollutionDownstream();
        RefreshGroundsAndEyes();
        for (int i = 0; i < sections.Count; i++) sections[i].RefreshStatus();
        AdvancePendingTerrainChanges();
        displayRevision = NextRevision(displayRevision);
        WorldWakanService.PublishDisplayValues();
    }

    private void RecoverSections(float tide)
    {
        for (int i = 0; i < sections.Count; i++)
        {
            SpiritVeinSection section = sections[i];
            float recovery = section.MonthlyRecovery * tide * OpportunityWorld.Current.LocalRecovery(section.CenterTileId) * Mathf.Lerp(0.22f, 1f, section.Purity);
            if (section.Kind == VeinSectionKind.SourceDomain) recovery *= 1.18f;
            float before = section.CurrentAmount;
            section.CurrentAmount = Mathf.Min(section.Capacity, before + recovery);
            OpportunityWorld.Current.AccountRecovery(section.CenterTileId, section.MonthlyRecovery, section.CurrentAmount - before);
            Core.Testing.ExperimentSession.Current?.Add("vein.recovered", section.CurrentAmount - before);
        }
    }

    private void TransferBetweenSections()
    {
        int maximumId = 0;
        for (int i = 0; i < sections.Count; i++) maximumId = Mathf.Max(maximumId, sections[i].Id);
        Reset(ref incoming, maximumId + 1);
        for (int i = 0; i < sections.Count; i++)
        {
            SpiritVeinSection source = sections[i];
            if (source.DownstreamSectionIds.Length == 0 || source.CurrentAmount <= 0f) continue;
            float available = Mathf.Min(
                source.CurrentAmount * 0.18f,
                source.MonthlyTransfer * Mathf.Lerp(0.08f, 1f, source.Patency));
            if (available <= 0f) continue;
            float each = available / source.DownstreamSectionIds.Length;
            float transferred = 0f;
            for (int downstreamIndex = 0; downstreamIndex < source.DownstreamSectionIds.Length; downstreamIndex++)
            {
                SpiritVeinSection target = GetSection(source.DownstreamSectionIds[downstreamIndex]);
                if (target == null) continue;
                float room = Mathf.Max(0f, target.Capacity - target.CurrentAmount - incoming[target.Id]);
                float amount = Mathf.Min(each, room);
                if (amount <= 0f) continue;
                incoming[target.Id] += amount;
                transferred += amount;
            }
            source.CurrentAmount = Mathf.Max(0f, source.CurrentAmount - transferred);
        }

        for (int i = 0; i < sections.Count; i++)
        {
            SpiritVeinSection section = sections[i];
            if ((uint)section.Id >= (uint)incoming.Length || incoming[section.Id] <= 0f) continue;
            section.CurrentAmount = Mathf.Min(section.Capacity, section.CurrentAmount + incoming[section.Id]);
        }
    }

    /// <summary>先合计每个脉节的三种权重，再分配当月预算。缺少某类需求时把份额还给基础供给。</summary>
    private struct SupplyWeights
    {
        internal float Base, Used, Focus;

        internal void Include(SupplyWeights weight, float strength)
        {
            Base += weight.Base * strength;
            Used += weight.Used * strength;
            Focus += weight.Focus * strength;
        }

        internal float Share(SupplyWeights weight, float strength)
        {
            if (Base <= 0 || strength <= 0) return 0;
            float common = weight.Base / Base;
            float consumed = Used > 0 ? weight.Used / Used : common;
            float focus = Focus > 0 ? weight.Focus / Focus : common;
            return strength * (.5f * common + .3f * consumed + .2f * focus);
        }
    }

    private void SupplyField()
    {
        if (fieldTileIds.Length == 0) return;
        int maximumId = 0;
        foreach (var section in sections) maximumId = Mathf.Max(maximumId, section.Id);
        Reset(ref limits, maximumId + 1);
        Reset(ref totals, limits.Length);
        Reset(ref weights, fieldTileIds.Length);
        Reset(ref needs, fieldTileIds.Length);
        double available = 0;
        foreach (var section in sections)
        {
            float limit = Mathf.Min(section.CurrentAmount, section.EffectiveSupply);
            limits[section.Id] = limit;
            available += limit;
        }
        demand.Resize(fieldTileIds.Length);
        for (int i = 0; i < fieldTileIds.Length; i++)
        {
            int id = fieldTileIds[i];
            demand.Input[i] = new Vector4(ResolveDynamicTarget(id), WorldWakanService.GetClean(id),
                WorldWakanService.RecentConsumption(id), field.GroundByTile[id] >= 0 ? field.Convergence[id] : 0);
        }
        bool gpu = demand.Calculate();
        Core.Testing.ExperimentSession.Current?.Add(gpu ? "vein.gpu" : "vein.cpu");
        for (int i = 0; i < fieldTileIds.Length; i++)
        {
            var row = demand.Output[i];
            if (row.w <= 0) continue;
            int id = fieldTileIds[i];
            needs[i] = row.w;
            var weight = new SupplyWeights { Base = row.x, Used = row.y, Focus = row.z };
            weights[i] = weight;
            int main = field.SectionByTile[id], guest = field.SecondarySectionByTile[id];
            if ((uint)main < totals.Length) totals[main].Include(weight, field.FieldStrength[id]);
            if ((uint)guest < totals.Length) totals[guest].Include(weight, field.SecondaryStrength[id] * .38f);
        }
        if (budgets.Length != limits.Length) budgets = new float[limits.Length];
        Array.Copy(limits, budgets, limits.Length);
        int start = supplyCursor % fieldTileIds.Length;
        int reached = 0;
        Reset(ref covered, fieldTileIds.Length);
        double supplied = 0;
        // 第一轮保留每格份额。第二轮按轮转游标回收超过目标浓度的份额，允许客脉补差。
        for (int pass = 0; pass < 2; pass++)
        for (int offset = 0; offset < fieldTileIds.Length; offset++)
        {
            int i = (start + offset) % fieldTileIds.Length;
            if (needs[i] <= 0) continue;
            int id = fieldTileIds[i];
            float before = needs[i];
            for (int source = 0; source < 2 && needs[i] > 0; source++)
            {
                int section = source == 0 ? field.SectionByTile[id] : field.SecondarySectionByTile[id];
                if ((uint)section >= budgets.Length || budgets[section] <= 0) continue;
                float strength = source == 0 ? field.FieldStrength[id] : field.SecondaryStrength[id] * .38f;
                float share = pass == 0 ? limits[section] * totals[section].Share(weights[i], strength) : budgets[section];
                float actual = SupplyTile(GetSection(section), budgets, id, Mathf.Min(needs[i], share));
                needs[i] -= actual;
                supplied += actual;
            }
            if (needs[i] < before && !covered[i])
            {
                covered[i] = true;
                reached++;
            }
        }
        OpportunityWorld.Current.Evolution.Output = supplied;
        var session = Core.Testing.ExperimentSession.Current;
        session?.Add("vein.budget", available);
        session?.Add("vein.supplied", supplied);
        session?.Add("vein.covered", reached);
        supplyCursor = (start + Mathf.Max(1, fieldTileIds.Length / 9)) % fieldTileIds.Length;
    }

    private static float SupplyTile(
        SpiritVeinSection section,
        float[] budgets,
        int tileId,
        float requested)
    {
        if (section == null || requested <= 0f || (uint)section.Id >= (uint)budgets.Length) return 0f;
        float spend = Mathf.Min(requested, Mathf.Min(budgets[section.Id], section.CurrentAmount));
        if (spend <= 0f) return 0f;
        float dirtyRatio = section.Purity < 0.4f ? Mathf.Clamp01((0.4f - section.Purity) * 0.35f) : 0f;
        float dirtyAdded = WorldWakanService.AddDirty(tileId, spend * dirtyRatio);
        float cleanAdded = WorldWakanService.AddClean(tileId, spend * (1f - dirtyRatio));
        float actual = dirtyAdded + cleanAdded;
        budgets[section.Id] = Mathf.Max(0f, budgets[section.Id] - actual);
        section.CurrentAmount = Mathf.Max(0f, section.CurrentAmount - actual);
        return actual;
    }

    private float ResolveDynamicTarget(int tileId)
    {
        float target = SpiritVeinSettings.BackgroundCleanWakan;
        SpiritVeinSection primary = GetSection(field.SectionByTile[tileId]);
        SpiritVein primaryVein = primary == null ? null : GetVeinByTopologyId(primary.VeinId);
        if (primary != null && primaryVein != null)
        {
            target += ResolveSectionContribution(
                primary,
                primaryVein,
                field.FieldStrength[tileId],
                field.Convergence[tileId],
                field.Leakage[tileId]);
        }

        SpiritVeinSection secondary = GetSection(field.SecondarySectionByTile[tileId]);
        SpiritVein secondaryVein = secondary == null ? null : GetVeinByTopologyId(secondary.VeinId);
        if (secondary != null && secondaryVein != null)
        {
            target += ResolveSectionContribution(
                secondary,
                secondaryVein,
                field.SecondaryStrength[tileId] * 0.38f,
                field.Convergence[tileId],
                field.Leakage[tileId]);
        }

        GatheringGround ground = GetGround(field.GroundByTile[tileId]);
        if (ground != null)
        {
            SpiritVeinEye eye = GetEye(ground.EyeId);
            float quality = 1.18f + (int)ground.Quality * 0.18f;
            float state = Mathf.Lerp(0.15f, 1f, ground.FillRatio) * Mathf.Lerp(0.2f, 1f, ground.Purity);
            target *= Mathf.Lerp(1f, quality, field.Convergence[tileId] * state);
            if (eye != null)
            {
                int distance = TileDistance(tileId, eye.TileId);
                float eyeFalloff = Mathf.Clamp01(1f - distance / Mathf.Max(2f, Mathf.Sqrt(ground.TileIds.Length)));
                target += eye.BaseConcentration * eyeFalloff * 0.28f * state;
            }
        }
        return Mathf.Clamp(target, SpiritVeinSettings.BackgroundCleanWakan, WorldWakanService.MaximumValue);
    }

    private static float ResolveSectionContribution(
        SpiritVeinSection section,
        SpiritVein vein,
        float strength,
        float convergence,
        float leakage)
    {
        float state = Mathf.Lerp(0.12f, 1f, section.FillRatio) *
                      Mathf.Lerp(0.2f, 1f, section.Purity) *
                      Mathf.Lerp(0.1f, 1f, section.Patency);
        float terrainShape = (0.62f + convergence * 0.58f) * (1f - leakage * 0.28f);
        return SpiritVeinSettings.ResolveBaseWakan(vein.Scale) * strength * terrainShape * state;
    }

    private void UpdateSectionPollution()
    {
        for (int i = 0; i < sections.Count; i++)
        {
            SpiritVeinSection section = sections[i];
            if (section.TileIds.Length == 0) continue;
            int sampleCount = Mathf.Clamp(
                Mathf.CeilToInt(section.TileIds.Length * SpiritVeinSettings.MonthlyPollutionSampleRatio),
                1,
                Mathf.Min(48, section.TileIds.Length));
            int stride = Mathf.Max(1, section.TileIds.Length / sampleCount);
            // 轮换抽样位置，避免每月对相同的少数地块净化，周围污染长期不动。
            int offset = (int)((section.Id + FortuneWorld.Current.Month) % stride);
            float clean = 0f;
            float dirty = 0f;
            int actualSamples = 0;
            for (int sample = 0; sample < sampleCount; sample++)
            {
                int index = Mathf.Min(section.TileIds.Length - 1, offset + sample * stride);
                int tileId = section.TileIds[index];
                clean += WorldWakanService.GetClean(tileId);
                dirty += WorldWakanService.GetDirty(tileId);
                actualSamples++;
            }
            if (actualSamples == 0) continue;
            clean /= actualSamples;
            dirty /= actualSamples;
            float pressure = dirty / Mathf.Max(SpiritVeinSettings.BackgroundCleanWakan, clean + dirty * 0.15f);
            float sensitivity = ResolvePollutionSensitivity(section.Id);
            if (pressure > 0.1f)
            {
                section.Purity = Mathf.Clamp01(
                    section.Purity - Mathf.Clamp((pressure - 0.1f) * 0.018f * sensitivity, 0.001f, 0.03f));
            }
            else
            {
                float recovery = section.Kind == VeinSectionKind.Outlet ? 0.006f : 0.0035f;
                section.Purity = Mathf.Clamp01(section.Purity + recovery / sensitivity);
            }
            // 浊气深重时仍可用积蓄缓慢净化。扣实际移除量，保留枯脉的最低储备。
            float spare = section.CurrentAmount - section.Capacity * .2f;
            if (dirty <= 0 || spare <= 0) continue;
            float cleanBudget = Mathf.Min(section.MonthlyRecovery * (pressure > .1f ? .018f : .08f), spare);
            float each = cleanBudget / actualSamples;
            float removed = 0;
            for (int sample = 0; sample < sampleCount; sample++)
            {
                int index = Mathf.Min(section.TileIds.Length - 1, offset + sample * stride);
                removed += WorldWakanService.WithdrawDirty(section.TileIds[index], each);
            }
            section.CurrentAmount -= removed;
            OpportunityWorld.Current.Evolution.Purified += removed;
        }
    }

    private float ResolvePollutionSensitivity(int sectionId)
    {
        for (int i = 0; i < eyes.Count; i++)
        {
            if (eyes[i].SectionId != sectionId) continue;
            return eyes[i].Manifestation switch
            {
                SpiritEyeManifestation.SpiritSpring => 0.7f,
                SpiritEyeManifestation.YangPool => 0.82f,
                SpiritEyeManifestation.YinPool => 1.22f,
                SpiritEyeManifestation.FireCave => 1.12f,
                SpiritEyeManifestation.ChaosBreath => 1.35f,
                _ => 1f
            };
        }
        return 1f;
    }

    private void PropagatePollutionDownstream()
    {
        int maximumId = 0;
        for (int i = 0; i < sections.Count; i++) maximumId = Mathf.Max(maximumId, sections[i].Id);
        var losses = new float[maximumId + 1];
        for (int i = 0; i < sections.Count; i++)
        {
            SpiritVeinSection source = sections[i];
            if (source.Purity >= 0.92f || source.DownstreamSectionIds.Length == 0) continue;
            float loss = (1f - source.Purity) * 0.012f * Mathf.Lerp(0.2f, 1f, source.Patency);
            float each = loss / source.DownstreamSectionIds.Length;
            for (int j = 0; j < source.DownstreamSectionIds.Length; j++)
            {
                int targetId = source.DownstreamSectionIds[j];
                if ((uint)targetId < (uint)losses.Length) losses[targetId] += each;
            }
        }
        for (int i = 0; i < sections.Count; i++)
        {
            SpiritVeinSection section = sections[i];
            if ((uint)section.Id < (uint)losses.Length && losses[section.Id] > 0f)
                section.Purity = Mathf.Clamp01(section.Purity - losses[section.Id]);
        }
    }

    private void RefreshGroundsAndEyes()
    {
        for (int i = 0; i < grounds.Count; i++)
        {
            GatheringGround ground = grounds[i];
            SpiritVeinSection primary = GetSection(ground.SectionId);
            SpiritVeinSection guest = GetSection(ground.GuestSectionId);
            float fill = primary?.FillRatio ?? 0f;
            float purity = primary?.Purity ?? 0f;
            if (guest != null)
            {
                fill = Mathf.Lerp(fill, guest.FillRatio, 0.35f);
                purity = Mathf.Lerp(purity, guest.Purity, 0.35f);
            }
            ground.FillRatio = fill;
            ground.Purity = purity;
            SpiritVeinEye eye = GetEye(ground.EyeId);
            if (eye == null) continue;
            eye.FillRatio = fill;
            eye.Purity = purity;
        }
    }

    private void InitializeWakanFromField()
    {
        if (!WorldWakanService.IsInitialized || WorldWakanService.Width != width || WorldWakanService.Height != height)
            WorldWakanService.InitializeWorld(width, height, SpiritVeinSettings.BackgroundCleanWakan);
        for (int tileId = 0; tileId < checked(width * height); tileId++)
            WorldWakanService.SetClean(tileId, SpiritVeinSettings.BackgroundCleanWakan);
        for (int i = 0; i < fieldTileIds.Length; i++)
        {
            int tileId = fieldTileIds[i];
            WorldWakanService.SetClean(tileId, ResolveDynamicTarget(tileId));
        }
    }

}
