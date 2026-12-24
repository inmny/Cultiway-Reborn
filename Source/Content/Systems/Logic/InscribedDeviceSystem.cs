using System.Collections.Generic;
using Cultiway.Content.Crafting;
using Cultiway.Core.Performance;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Systems.Logic;

/// <summary>只收集已展开且到时的阵眼与傀儡。完成查询后再进行原版召回和施术。</summary>
internal sealed class InscribedDeviceSystem : QuerySystem<InscribedDevice>
{
    private readonly List<Entity> due = new();

    protected override void OnUpdate()
    {
        double now = SimulationTime.Now;
        InscribedDevices.Active.Clear();
        InscribedDevices.Wards.Clear();
        due.Clear();
        Query.ForEachEntity((ref InscribedDevice device, Entity item) =>
        {
            if (device.Owner <= 0) return;
            InscribedDevices.Active.Add(item);
            // 读档后先恢复几何，布阵期间可见但不能拦截、感应或工作。
            if (device.Pattern != null && device.Field == null)
            {
                device.Parents = new int[device.Nodes.Length];
                InscribedDevices.RefreshNetwork(ref device);
            }
            if (device.OpensAt > now) return;
            if (device.Momentum > 0 && now > device.Expires)
            {
                if (device.Focus != null) device.AbortWave();
                device.ResetFormation();
            }
            InscribedDevices.Observe(ref device, now);
            if (device.Work == DeviceWork.Ward) InscribedDevices.Wards.Add(item);
            if (device.NextAt <= now || device.Field?.Echoes.Count > 0) due.Add(item);
        });
        foreach (var item in due)
        {
            if (item.IsNull || !item.TryGetComponent(out InscribedDevice device)) continue;
            if (device.Field?.Echoes.Count > 0) InscribedDevices.Sustain(ref item.GetComponent<InscribedDevice>(), item, now);
            if (device.NextAt <= now) InscribedDevices.Tick(item, now);
        }
        due.Clear();
    }
}

/// <summary>原物到期或销毁时，回收失去控制核心的实体。</summary>
internal sealed class DeviceCarrierSystem : QuerySystem<ActorBinder, DeviceCarrier>
{
    private readonly List<Actor> expired = new();

    protected override void OnUpdate()
    {
        expired.Clear();
        Query.ForEachEntity((ref ActorBinder binder, ref DeviceCarrier link, Entity _) =>
        {
            var body = binder.Actor;
            if (body == null || body.isRekt() || !body.isAlive()) return;
            if (!link.Source.IsAvailable() || !link.Source.TryGetComponent(out InscribedDevice device) ||
                device.Carrier != body.id || device.Owner == 0) expired.Add(body);
        });
        foreach (var body in expired) body.dieAndDestroy(AttackType.None);
        expired.Clear();
    }
}
