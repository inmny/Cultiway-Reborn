using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;

namespace Cultiway.UI.SubWorlds.Render;

/// <summary>根据实地崖谷和泉水绘制洞天低云、细瀑与两侧门光。</summary>
internal sealed class SubWorldLandscape
{
    /// <summary>沿用原版地图八像素一格的绘制密度。</summary>
    private const int Density = 8;
    private readonly SubWorldRuntime runtime;
    private readonly PixelWorldCanvas valley;
    private readonly PixelWorldCanvas outerGate;
    private readonly List<Vector2> clouds = new();
    private readonly List<Vector2> falls = new();
    private readonly Vector2 innerGate;
    private readonly Vector2 spring;

    /// <summary>一次从地图选出云雾和流水的位置，动画由同一批着色器绘制。</summary>
    internal SubWorldLandscape(SubWorldRuntime runtime, SubWorldSpatialSlot slot, Transform parent)
    {
        this.runtime = runtime;
        var grid = runtime.Grid;
        valley = new PixelWorldCanvas(parent, "洞天云雾", RenderSortingLayerNames.EffectsBack_3, 0,
            grid.Width * Density, grid.Height * Density);
        valley.Place(slot.WorldBounds.center, false);
        outerGate = new PixelWorldCanvas(parent, "洞天门光", RenderSortingLayerNames.EffectsTop_5,
            PixelWorldSharedLayers.ActorOverlayOrder, 96, 96);
        outerGate.Place(new Vector2(runtime.Anchor.X + .5f, runtime.Anchor.Y + 1.5f), false);
        int entry = runtime.SpawnPoints.GetRequired(SubWorldSpawnPointNames.Entry);
        innerGate = Pixel(grid.GetX(entry) + .5f, grid.GetY(entry) + 2.5f);
        int well = runtime.SpawnPoints.GetRequired(SubWorldSpawnPointNames.Spring);
        spring = Pixel(grid.GetX(well) + .5f, grid.GetY(well) + .5f);
        for (int y = 4; y < grid.Height - 4; y++)
        for (int x = 4; x < grid.Width - 4; x++)
        {
            var terrain = grid.GetTerrainType(grid.GetIndex(x, y));
            if (terrain.liquid && (HasCliff(x, y - 1) || HasCliff(x - 1, y) || HasCliff(x + 1, y)))
            {
                Vector2 edge = Pixel(x + .5f, y - 1f);
                if (!falls.Exists(existing => (edge - existing).sqrMagnitude < 24 * 24)) falls.Add(edge);
            }
            if (HasCliff(x, y) && (!HasCliff(x + 1, y) || !HasCliff(x - 1, y) || !HasCliff(x, y + 1)) &&
                (x + y + (runtime.Seed & 63)) % 5 == 0)
            {
                Vector2 point = Pixel(x + .5f, y + .5f);
                if (!clouds.Exists(existing => (point - existing).sqrMagnitude < 96 * 96))
                    clouds.Add(point);
            }
        }

        Vector2 Pixel(float x, float y) => new(x * Density, (grid.Height - y) * Density);
        bool HasCliff(int x, int y) => grid.GetMainType(grid.GetIndex(x, y)).id == "mountains";
    }

    /// <summary>可见时提交谷底与水边，建筑和人物盖在薄雾前。</summary>
    internal void Draw(bool visible)
    {
        float age = (float)runtime.Clock.LocalTime;
        if (!visible) valley.Hide();
        else
        {
            valley.Clear();
            for (int index = 0; index < clouds.Count; index++)
                valley.Landscape(clouds[index], new Vector2(94, 29), age, 0, index + 1, "#e5f7f4", .72f);
            valley.Landscape(spring + new Vector2(0, -35), new Vector2(68, 17), age, 0, 30, "#e0f8eb", .40f);
            for (int index = 0; index < falls.Count; index++)
                valley.Landscape(falls[index], new Vector2(7, 23), age, 1, index + 20, "#d0f5ee", .74f);
            long meditator = runtime.Tasks.GetClaimOwner(SubWorldRuntime.SpringWork);
            if (meditator != 0 && runtime.Tasks.IsUsing(meditator))
                valley.Landscape(spring, new Vector2(23, 9), age * .6f, 0, 27, "#cff6e6", .62f);
            DrawGate(valley, innerGate, age);
            valley.Publish();
        }

        var camera = MoveCamera.instance.main_camera;
        Vector2 offset = (Vector2)camera.transform.position - new Vector2(runtime.Anchor.X, runtime.Anchor.Y);
        if (Mathf.Abs(offset.x) > camera.orthographicSize * camera.aspect + 5 ||
            Mathf.Abs(offset.y) > camera.orthographicSize + 5)
        {
            outerGate.Hide();
            return;
        }
        outerGate.Clear();
        DrawGate(outerGate, new Vector2(48, 48), age);
        outerGate.Publish();
    }

    /// <summary>门平时有一线玉光，开辟和往返时扩散一圈浅雾。</summary>
    private void DrawGate(PixelWorldCanvas canvas, Vector2 point, float age)
    {
        float sincePass = (float)(runtime.Clock.LocalTime - runtime.GateRippleAt);
        float opening = Mathf.Clamp01(1f - age / 5);
        float ripple = Mathf.Max(Mathf.Clamp01(1f - sincePass / 2.4f), opening);
        canvas.Landscape(point, new Vector2(4 + 13 * opening, 15), age, 2, 0, "#95f7de", .48f + .36f * opening);
        if (ripple > 0)
            canvas.Landscape(point + new Vector2(0, 7), new Vector2(20, 8) * (2f - ripple),
                age, 3, 0, "#cbfff2", ripple * .48f);
    }

    /// <summary>退出世界时从共用画层释放本地画布。</summary>
    internal void Dispose()
    {
        valley.Dispose();
        outerGate.Dispose();
    }
}
