using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.SubWorlds.Model;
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
    private readonly List<(Vector2 Point, SubWorldMist Mist)> clouds = new();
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
        if (runtime.Settlement != null)
        {
            int well = runtime.SpawnPoints.GetRequired(SubWorldSpawnPointNames.Spring);
            spring = Pixel(grid.GetX(well) + .5f, grid.GetY(well) + .5f);
        }
        for (int y = 4; y < grid.Height - 4; y++)
        for (int x = 4; x < grid.Width - 4; x++)
        {
            var terrain = grid.GetTerrainType(grid.GetIndex(x, y));
            if (runtime.VisualProfile.mist != null)
            {
                if ((x * 7 + y + (runtime.Seed & 63)) % 11 == 0 && runtime.VisualProfile.mist(terrain) is { } mist)
                    AddMist(Pixel(x + .5f, y + .5f), mist);
                continue;
            }
            if (terrain.liquid && (HasCliff(x, y - 1) || HasCliff(x - 1, y) || HasCliff(x + 1, y)))
            {
                Vector2 edge = Pixel(x + .5f, y - 1f);
                if (!falls.Exists(existing => (edge - existing).sqrMagnitude < 24 * 24)) falls.Add(edge);
            }
            if (HasCliff(x, y) && (!HasCliff(x + 1, y) || !HasCliff(x - 1, y) || !HasCliff(x, y + 1)) &&
                (x + y + (runtime.Seed & 63)) % 5 == 0)
            {
                Vector2 point = Pixel(x + .5f, y + .5f);
                AddMist(point, new SubWorldMist("#e5f7f4", 11.75f, .72f));
            }
        }

        void AddMist(Vector2 point, SubWorldMist mist)
        {
            float spacing = Mathf.Max(8, mist.Width) * Density;
            foreach (var existing in clouds)
                if ((point - existing.Point).sqrMagnitude < spacing * spacing) return;
            clouds.Add((point, mist));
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
            {
                var (point, mist) = clouds[index];
                float width = mist.Width * Density;
                float drift = runtime.VisualProfile.mist == null ? 0 : Mathf.Sin(age * .32f + index) * width * .24f;
                valley.Landscape(point + Vector2.right * drift, new Vector2(width, width * .31f), age, 0,
                    index + 1, mist.Color, mist.Opacity);
            }
            if (runtime.Settlement != null)
                valley.Landscape(spring + new Vector2(0, -35), new Vector2(68, 17), age, 0, 30, "#e0f8eb", .40f);
            for (int index = 0; index < falls.Count; index++)
                valley.Landscape(falls[index], new Vector2(7, 23), age, 1, index + 20, "#d0f5ee", .74f);
            long meditator = runtime.Settlement == null ? 0 : runtime.Tasks.GetClaimOwner(SubWorldRuntime.SpringWork);
            if (meditator != 0 && runtime.Tasks.IsUsing(meditator))
                valley.Landscape(spring, new Vector2(23, 9), age * .6f, 0, 27, "#cff6e6", .62f);
            if (runtime.Connections != null)
            foreach (var door in runtime.Connections.Doors)
            {
                if (door.Sealed) continue;
                var grid = runtime.Grid;
                var point = new Vector2((grid.GetX(door.Tile) + .5f) * Density, (grid.Height - grid.GetY(door.Tile) - .5f) * Density);
                bool ascending = door.Ascending || door.Destination > 0 && door.Destination == runtime.Layer?.Parent;
                string color = door.Horizontal ? "#ceafff" : ascending ? "#ffdc77" : "#96fff2";
                valley.Landscape(point, new Vector2(29, 10), age, 3, door.Tile, color, .85f);
                valley.Landscape(point + new Vector2(0, -10), new Vector2(12, 23), age, 2, door.Tile, color, .9f);
            }
            if (runtime.Layer != null) DrawSources(age);
            DrawGate(valley, innerGate, age);
            valley.Publish();
        }

        var camera = MoveCamera.instance.main_camera;
        Vector2 offset = (Vector2)camera.transform.position - new Vector2(runtime.Anchor.X, runtime.Anchor.Y);
        if (runtime.EntranceId <= 0 || World.world.buildings.get(runtime.EntranceId)?.isUsable() != true ||
            Mathf.Abs(offset.x) > camera.orthographicSize * camera.aspect + 5 ||
            Mathf.Abs(offset.y) > camera.orthographicSize + 5)
        {
            outerGate.Hide();
            return;
        }
        outerGate.Clear();
        DrawGate(outerGate, new Vector2(48, 48), age);
        outerGate.Publish();
    }

    /// <summary>核心与局部气象共用真实坐标、生命和时钟，低云沿风向漂移。</summary>
    private void DrawSources(float age)
    {
        var layout = runtime.Layer.Layout;
        var plan = layout.Composition;
        float center = layout.Size * .5f;
        float scale = center - 4;
        var axis = new Vector2(Mathf.Cos(layout.Heading), -Mathf.Sin(layout.Heading));
        foreach (var node in plan.Nodes)
        {
            var part = layout.Parts[node.Part];
            var spot = new Vector2(center + part.X * scale + .5f, center - part.Y * scale - .5f) * Density;
            float energy = node.Integrity * plan.Features[node.Part].Life;
            if (energy < .05f) continue;
            var local = new Content.SpiritVeins.WonderEnvironment(plan, node.Part);
            if (local.Storm > .1f)
            {
                float flash = Mathf.Repeat(age + node.Part, 2.3f);
                if (flash < .34f)
                {
                    var start = spot + Vector2.up * -12;
                    var direction = Vector2.Perpendicular(axis) * (node.Part % 2 == 0 ? 1 : -1);
                    for (int k = 1; k <= 7; k++)
                    {
                        var end = spot + direction * (k * 7) + axis * (6 * Mathf.Sin(k * 25.6f + node.Part));
                        valley.Bar(start, end, 2, "#8e7aff", (.34f - flash) * energy);
                        valley.Bar(start, end, .82f, "#f2faff", 1 - flash / .34f);
                        start = end;
                    }
                }
            }
            if (local.Lift > .5f)
            {
                for (int i = 0; i < 3; i++)
                {
                    float t = Mathf.Repeat(age * .075f + i / 3f, 1);
                    valley.Landscape(spot + axis * (t * 125 - 62), new Vector2(45, 11), age, 0,
                        part.Seed % 100 + i, "#d5ffff", .56f * Mathf.Sin(t * Mathf.PI) * energy);
                }
            }
            if (local.Heat > .1f || local.Water > .72f || local.Poison > .45f || local.Stability < .55f)
            {
                string hue = local.Poison > .45f ? "#bcec5b" : local.Stability < .55f ? "#bb92ff" :
                    local.Heat > .1f && local.Water < .62f ? "#ff9d40" : "#c8f8ff";
                for (int i = 0; i < 4; i++)
                {
                    float t = Mathf.Repeat(age * .39f + i / 4f, 1);
                    var point = spot + new Vector2(11 * Mathf.Sin(i * 2.8f + age), -t * 32);
                    valley.Landscape(point, new Vector2(27, 13), age, 0, i + 3, hue, energy * .57f * (1 - t));
                }
            }
        }
        if (runtime.Clock.LocalTime - runtime.Layer.LastImpact < .36 &&
            ModClass.I.SubWorldManager.TryGetVisitor(runtime.Layer.ImpactAt, out long id, out long localId) &&
            id == runtime.InstanceId && runtime.TryGetActor(localId, out var entity))
        {
            var foot = entity.GetComponent<Core.Components.Position>().value;
            var point = new Vector2(foot.x, layout.Size - foot.y) * Density;
            float progress = (float)(runtime.Clock.LocalTime - runtime.Layer.LastImpact) / .36f;
            for (int i = 0; i < 8; i++)
            {
                var ray = new Vector2(Mathf.Sin(i * 2.4f), Mathf.Cos(i * 2.4f));
                valley.Bar(point + ray * (5 + 12 * progress), point + ray * (12 + 9 * progress), .9f,
                    i % 2 == 0 ? "#ff9c35" : "#fffbc2", 1 - progress);
            }
        }
    }

    /// <summary>门平时有一线玉光，开辟和往返时扩散一圈浅雾。</summary>
    private void DrawGate(PixelWorldCanvas canvas, Vector2 point, float age)
    {
        float sincePass = (float)(runtime.Clock.LocalTime - runtime.GateRippleAt);
        float opening = Mathf.Clamp01(1f - age / 5);
        float ripple = Mathf.Max(Mathf.Clamp01(1f - sincePass / 2.4f), opening);
        if (runtime.Settlement != null)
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
