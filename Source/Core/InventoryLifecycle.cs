using System;
using Cultiway.Abstract;
using Friflo.Engine.ECS;

namespace Cultiway.Core;

/// <summary>
/// 特殊物品库存变更的通用扩展点。Core 只负责通知，不感知具体内容类型。
/// </summary>
public static class InventoryLifecycle
{
    /// <summary>有明确用途的物权变更。搬运、撤销与恢复仅触发原有库存通知。</summary>
    internal static event Action<Actor, Entity, string, Actor, long> Committed;

    /// <summary>由交接双方完成物权与代价结算后调用一次。</summary>
    internal static void Commit(Actor actor, Entity item, string kind, Actor recipient = null, long request = 0) =>
        Committed?.Invoke(actor, item, kind, recipient, request);

    private static Action<IHasInventory, Entity> beforeItemAdded;
    private static Action<IHasInventory, Entity> afterItemAdded;
    private static Action<IHasInventory, Entity> beforeItemExtracted;
    private static Action<IHasInventory, Entity> afterItemExtracted;

    public static void RegisterBeforeItemAdded(Action<IHasInventory, Entity> action)
    {
        beforeItemAdded += action;
    }

    public static void RegisterAfterItemAdded(Action<IHasInventory, Entity> action)
    {
        afterItemAdded += action;
    }

    public static void RegisterBeforeItemExtracted(Action<IHasInventory, Entity> action)
    {
        beforeItemExtracted += action;
    }

    public static void RegisterAfterItemExtracted(Action<IHasInventory, Entity> action)
    {
        afterItemExtracted += action;
    }

    internal static void NotifyBeforeItemAdded(IHasInventory inventory, Entity item)
    {
        beforeItemAdded?.Invoke(inventory, item);
    }

    internal static void NotifyAfterItemAdded(IHasInventory inventory, Entity item)
    {
        afterItemAdded?.Invoke(inventory, item);
    }

    internal static void NotifyBeforeItemExtracted(IHasInventory inventory, Entity item)
    {
        beforeItemExtracted?.Invoke(inventory, item);
    }

    internal static void NotifyAfterItemExtracted(IHasInventory inventory, Entity item)
    {
        afterItemExtracted?.Invoke(inventory, item);
    }
}
