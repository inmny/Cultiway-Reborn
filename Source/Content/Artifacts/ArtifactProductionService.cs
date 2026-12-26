using System;
using Cultiway.Abstract;
using Cultiway.Content.Events;
using Cultiway.Core;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

/// <summary>生产系统向已装备法器发布通用工序事件的统一入口。</summary>
public static class ArtifactProductionService
{
    public static ArtifactProductionStepEvent DispatchStep(
        ActorExtend producer,
        string process,
        object recipe,
        Entity product,
        float duration)
    {
        ArtifactProductionStepEvent evt = new(producer, process, recipe, product, duration);
        ArtifactAbilityDispatcher.Dispatch(producer.E, evt);
        if (Testing.SimulationLab.Active != null)
        {
            evt.Duration /= Testing.SimulationLab.Rate("work", producer.Base);
            Testing.SimulationLab.Active.Session.Record("step." + process, producer.Base.id, product.Pid);
        }
        return evt;
    }

    public static ArtifactProductionResultEvent DispatchResult(
        ActorExtend producer,
        string process,
        object recipe,
        Entity product)
    {
        ArtifactProductionResultEvent evt = new(producer, process, recipe, product);
        using var scope = new FortuneAction.Binding(evt.Action);
        ArtifactAbilityDispatcher.Dispatch(producer.E, evt);
        return evt;
    }

    /// <summary>已知最终品级区间后才决定精制。满品、负溢出及无差异配方不申请偏转。</summary>
    internal static ItemLevel Grade(ArtifactProductionResultEvent result, int value)
    {
        var initial = ItemLevel.FromValue(value);
        var improved = ItemLevel.FromValue(value + 1);
        if ((int)initial == (int)improved) return initial;
        using var scope = new FortuneAction.Binding(result.Action);
        return Fortune.Chance(result.Producer, FortuneUse.Craft, .1) ? improved : initial;
    }

    /// <summary>批次产量使用与品质同一份额度。</summary>
    internal static int BatchOutput(ArtifactProductionResultEvent result)
    {
        using var scope = new FortuneAction.Binding(result.Action);
        return ResolveOutputCount(result.Producer, result.YieldMultiplier);
    }

    /// <summary>把连续产量倍率解析为本次实际产出数；小数部分按概率产生额外一件。</summary>
    public static int ResolveOutputCount(ActorExtend producer, float yieldMultiplier)
    {
        float normalized = Mathf.Clamp(yieldMultiplier, 1f, 16f);
        int count = Mathf.FloorToInt(normalized);
        float remainder = normalized - count;
        return remainder > 0f && Fortune.Chance(producer, FortuneUse.Craft, remainder) ? count + 1 : count;
    }

    /// <summary>复制已定型成品，并修复实体自引用组件。</summary>
    public static Entity CloneProduct(Entity product)
    {
        Entity clone = product.Store.CloneEntity(product);
        if (clone.HasComponent<SpecialItem>()) clone.GetComponent<SpecialItem>().self = clone;
        return clone;
    }

    /// <summary>把原件及其副产物交给同一接收者。</summary>
    public static void AddOutputs(
        IHasInventory receiver,
        Entity product,
        int outputCount,
        Action<Entity> configureClone = null)
    {
        receiver.AddSpecialItem(product);
        for (int i = 1; i < outputCount; i++)
        {
            Entity clone = CloneProduct(product);
            configureClone?.Invoke(clone);
            receiver.AddSpecialItem(clone);
        }
    }
}
