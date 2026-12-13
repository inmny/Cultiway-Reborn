using Cultiway.Content.Crafting;
using UnityEngine;

namespace Cultiway.Content.Visuals.Nature;

/// <summary>同一份机架和挂具同时驱动卷册、行囊和地图动画。</summary>
internal readonly struct WorkerView
{
    private readonly int chassis, left, right, rack, insert;
    private readonly Color32[] body, core;

    internal WorkerView(InscribedDevice device)
    {
        chassis = InscribedDevices.Tool(device, DeviceSlot.Base) switch
        {
            DeviceTool.Legs => 1, DeviceTool.Float => 2, _ => 0
        };
        left = (int)InscribedDevices.Tool(device, DeviceSlot.Left);
        right = (int)InscribedDevices.Tool(device, DeviceSlot.Right);
        rack = (int)InscribedDevices.Tool(device, DeviceSlot.Rack);
        body = NaturalModel.MaterialRamp(device.Parts[0]);
        if (InscribedDevices.Tool(device, DeviceSlot.Core) == DeviceTool.Cell)
        {
            var lot = device.Conductor(0);
            core = NaturalModel.MaterialRamp(lot);
            if (lot.Form == "Whole" && !lot.NaturalSide) insert = lot.NaturalCode;
        }
    }

    internal NaturalModel Model(int frame = 0, bool small = false, bool distant = false) =>
        new(chassis, left, right, rack, body, core, frame / 8f, small, distant, insert);

    internal Sprite Icon(int frame = 0, float scale = 0)
    {
        var view = this;
        return NaturalPictures.Composed((view, frame, scale), () => view.Model(frame, true), scale);
    }
}
