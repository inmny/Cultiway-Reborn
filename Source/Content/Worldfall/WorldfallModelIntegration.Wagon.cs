#if S3COND2_WORLDFALL
using System;
using System.Runtime.CompilerServices;
using Cultiway.Content.Visuals;
using FirstPerson.Core;
using UnityEngine;

namespace Cultiway.Content.Worldfall;

/// <summary>让马车的车轮、车夫和货斗跟随地图上的实际单位。</summary>
public sealed partial class WorldfallModelIntegration
{
    /// <summary>同一辆车切换远近模型时沿用行驶距离，车辆消失后自动释放。</summary>
    private static readonly ConditionalWeakTable<Actor, WagonDisplay> WagonDisplays = new();
    /// <summary>三档模型的零件顺序不同，按名称寻找货物。</summary>
    private static readonly string[] CargoParts = ["cargo_1", "cargo_2", "cargo_3"];

    /// <summary>每辆车独立保存轮子转角和衣服颜色。</summary>
    private sealed class WagonDisplay
    {
        /// <summary>上次绘制时的地图位置。</summary>
        internal Vector2? Last;
        /// <summary>折算到模型尺寸的行程。</summary>
        internal float Travel;
        /// <summary>只覆盖车夫衣色，保留挽马、车架和货物原色。</summary>
        internal uint[] Colors;
    }

    /// <summary>复用车轮转动算法，停车时保持角度，预览不推进里程。</summary>
    /// <param name="mesh">本帧马车。</param>
    /// <param name="wagon">实际运输单位。</param>
    private static void DrawWagonLoad(MeshInstance mesh, Actor wagon)
    {
        var display = WagonDisplays.GetOrCreateValue(wagon);
        if (!drawingCreatureFigure)
        {
            Vector2 position = wagon.current_position;
            float scale = Mathf.Sqrt(Vec3.Dot(mesh.Basis.C0, mesh.Basis.C0));
            if (display.Last.HasValue && scale > .001f)
                display.Travel += Vector2.Distance(position, display.Last.Value) / scale;
            display.Last = position;
        }
        PoseTrainWheels(mesh, display.Travel);
        var color = wagon.kingdom?.getColor();
        if (color != null)
        {
            if (display.Colors?.Length != mesh.Model.SlotColor.Length)
                display.Colors = new uint[mesh.Model.SlotColor.Length];
            color.initColor();
            int shirt = mesh.Model.SlotIndex("shirt"), dark = mesh.Model.SlotIndex("shirt_dark");
            if (shirt >= 0) display.Colors[shirt] = PackRoofColor(color.k_color_1);
            if (dark >= 0) display.Colors[dark] = PackRoofColor(color.k_color_3);
            mesh.Palette = display.Colors;
        }
        int amount = 0;
        if (wagon.getSimpleComponent<Boat>()?.hasPassengers() != true && wagon.inventory.hasResources())
            foreach (var cargo in wagon.inventory.getResources())
                amount += Math.Max(0, cargo.Value.amount);
        SetWagonCargo(mesh, amount);
    }

    /// <summary>每四份货物显示一件，空车或载客时清空车斗。</summary>
    /// <param name="mesh">本帧马车。</param>
    /// <param name="amount">货物总量。</param>
    internal static void SetWagonCargo(MeshInstance mesh, int amount)
    {
        for (int i = 0; i < CargoParts.Length; i++)
        {
            int index = mesh.Model.PartIndex(CargoParts[i]);
            if (index < 0) continue;
            ulong bit = 1UL << index;
            if (amount <= i * WagonLoadVisual.BundleSize) mesh.Hidden |= bit;
            else mesh.Hidden &= ~bit;
        }
    }
}
#endif
