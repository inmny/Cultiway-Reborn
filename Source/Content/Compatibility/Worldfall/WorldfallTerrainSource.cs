using System;
using System.Reflection;
using Cultiway.Content.Skills;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Compatibility.Worldfall;

/// <summary>在主线程读取外部实际地形，发布不依赖镜头和可变游戏对象的数值快照。</summary>
internal sealed class WorldfallTerrainSource
{
    /// <summary>外部根、采集器和高度缓存的已核对字段。</summary>
    private readonly PropertyInfo root;
    /// <summary>外部根拥有的采集器。</summary>
    private readonly FieldInfo samplerField, cacheField, heightsVersion, flagsField, outsideField;
    /// <summary>外部缓存中分开维护的墙脚与墙顶。</summary>
    private readonly FieldInfo groundField, heightsField;
    /// <summary>初始化、区域刷新及实际高度入口。</summary>
    private readonly MethodInfo ensure, refresh, sample, liquid;
    /// <summary>当前外部采集器及已绑定委托，不在每个格点反射。</summary>
    private object sampler;
    /// <summary>只在主线程调用的环境入口。</summary>
    private Func<bool> ensureWorld;
    /// <summary>区域刷新不执行外部光照重建。</summary>
    private Func<int, int, int, int, bool, int> refreshTiles;
    /// <summary>外部实际高度函数。</summary>
    private Func<float, float, float> heightAt;
    /// <summary>同一实际地形缓存中的水面高度。</summary>
    private Func<float, float, float> liquidAt;
    /// <summary>当前完整世界标识及已经采集的版本。</summary>
    private object map;
    /// <summary>外部高度版本。</summary>
    private int version = -1;
    /// <summary>同一版本的只读快照。</summary>
    private AbilityHeightField snapshot;
    /// <summary>保留影响采样的原格标记，用于识别没有改变格高的岸线变化。</summary>
    private byte[] flags;
    /// <summary>快照已采纳的墙脚和墙顶，用于找出外部绘制期间变动的地块。</summary>
    private float[] observedGround, observedTop;
    /// <summary>只在主线程采集障碍时读，不把外部数组交给工作线程。</summary>
    private float[] wallGround, wallTop;

    /// <summary>仅在可选模组边界解析已经使用的实际入口。</summary>
    /// <param name="assembly">已加载的外部程序集。</param>
    internal WorldfallTerrainSource(Assembly assembly)
    {
        const BindingFlags all = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type main = assembly.GetType("FirstPerson.WorldBoxMod", true), reader = assembly.GetType("FirstPerson.WorldSampler", true);
        Type terrain = assembly.GetType("FirstPerson.Core.TerrainCache", true);
        root = main.GetProperty("Instance", all); samplerField = main.GetField("_sampler", all);
        cacheField = reader.GetField("Cache", all); heightsVersion = reader.GetField("_heightsVersion", all);
        flagsField = terrain.GetField("Flags", all); outsideField = terrain.GetField("OutsideHeight", all);
        groundField = terrain.GetField("Ground", all); heightsField = terrain.GetField("Heights", all);
        ensure = reader.GetMethod("EnsureWorld", all); refresh = reader.GetMethod("RefreshTiles", all);
        sample = terrain.GetMethod("SampleHeight", all, null, new[] { typeof(float), typeof(float) }, null);
        liquid = terrain.GetMethod("LiquidSurface", all, null, new[] { typeof(float), typeof(float) }, null);
        if (root == null || samplerField == null || cacheField == null || heightsVersion == null || flagsField == null ||
            outsideField == null || ensure == null || refresh == null || sample == null || liquid == null)
            throw new MissingMemberException("Worldfall 地表快照入口与已核对版本不符");
    }

    /// <summary>显示接入成功后启用采集，并在切换世界时释放旧地图数组。</summary>
    internal void Install()
    {
        ConstructedAbilityService.GroundProvider = Capture;
        if (groundField != null && heightsField != null) ConstructedAbilityService.BodyWallHeights = WallHeights;
        WorldMaterialService.NativeWaterBottom = WaterBottom;
        Cultiway.Patch.PatchMapBox.RegisterActionOnClearWorld(Clear);
    }

    /// <summary>外部采集器仍可复用，但旧世界的数组和地图不得继续保留。</summary>
    private void Clear()
    {
        map = null;
        snapshot = null;
        flags = null;
        observedGround = observedTop = null;
        wallGround = wallTop = null;
        version = -1;
    }

    /// <summary>墙顶同时属于地表，碰撞体仍须从外部发布的实际墙脚起算。</summary>
    /// <param name="tile">本轮采集范围内的原版墙格。</param>
    private Vector2? WallHeights(WorldTile tile)
    {
        if (wallGround == null) return null;
        int index = tile.x + tile.y * MapBox.width;
        return new Vector2(wallGround[index], wallTop[index]);
    }

    /// <summary>只读取已刷新区域的海水标记与实际承托；零高度的平海面仍按零厚面处理。</summary>
    /// <param name="x">原版横格。</param><param name="y">原版纵格。</param>
    private float? WaterBottom(int x, int y)
    {
        if (Capture(new Rect(x, y, 1, 1)) == null || (flags[y * MapBox.width + x] & 1) == 0) return null;
        float bottom = heightAt(x + .5f, y + .5f);
        return bottom <= 0 ? bottom : null;
    }

    /// <summary>接触采集也读取真实水面，不依赖三维镜头是否开启。</summary>
    /// <param name="x">实际横向。</param><param name="y">实际纵向。</param>
    internal float LiquidSurface(float x, float y)
    {
        Capture(new Rect(x - 1f, y - 1f, 2f, 2f));
        return liquidAt(x, y);
    }

    /// <summary>先刷新活动区域，再只在高度或岸线变化后建立新数组。</summary>
    /// <param name="area">实际来源、目标和活动形体所在区域。</param>
    private AbilityHeightField Capture(Rect area)
    {
        using var observation = FrameWorkTrace.Measure("combat", "environment.ground");
        object main = root.GetValue(null); if (main == null || World.world?.tiles_map == null) return null;
        object current = samplerField.GetValue(main);
        if (!ReferenceEquals(current, sampler))
        {
            sampler = current; snapshot = null;
            wallGround = wallTop = null;
            ensureWorld = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), current, ensure);
            refreshTiles = (Func<int, int, int, int, bool, int>)Delegate.CreateDelegate(typeof(Func<int, int, int, int, bool, int>), current, refresh);
            heightAt = (Func<float, float, float>)Delegate.CreateDelegate(typeof(Func<float, float, float>), cacheField.GetValue(current), sample);
            liquidAt = (Func<float, float, float>)Delegate.CreateDelegate(typeof(Func<float, float, float>), cacheField.GetValue(current), liquid);
        }
        if (!ensureWorld()) return null;
        int width = MapBox.width, height = MapBox.height;
        int x0 = Mathf.Clamp(Mathf.FloorToInt(area.xMin), 0, width),
            x1 = Mathf.Clamp(Mathf.CeilToInt(area.xMax), 0, width);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(area.yMin), 0, height),
            y1 = Mathf.Clamp(Mathf.CeilToInt(area.yMax), 0, height);
        bool sameWorld = snapshot != null && ReferenceEquals(map, World.world.tiles_map);
        bool local = sameWorld && version == (int)heightsVersion.GetValue(current);
        refreshTiles(x0, y0, x1, y1, true);
        object cache = cacheField.GetValue(current); byte[] actual = (byte[])flagsField.GetValue(cache);
        if (groundField != null && heightsField != null)
        {
            wallGround = (float[])groundField.GetValue(cache);
            wallTop = (float[])heightsField.GetValue(cache);
        }
        int refreshedVersion = (int)heightsVersion.GetValue(current);
        bool changed = !sameWorld || version != refreshedVersion;
        if (!changed)
            for (int y = y0; y < y1 && !changed; y++) for (int x = x0; x < x1; x++)
                if ((flags[y * width + x] & 91) != (actual[y * width + x] & 91)) { changed = true; break; }
        if (!changed) return snapshot;
        float outside = (float)outsideField.GetValue(cache);
        if (sameWorld && snapshot.Outside == outside)
        {
            if (observedGround != null)
            {
                // 外部自行更新后在全部格点上找差异。主动刷新只会改本区及两格洞口边沿。
                RectInt inspect = local
                    ? ExpandedRegion(x0, y0, x1, y1, 2, width, height)
                    : new RectInt(0, 0, width, height);
                RectInt dirty = FindChangedTiles(actual, inspect, width);
                if (dirty.width > 0)
                    RefreshRegion(actual, dirty, width, height);
                version = refreshedVersion;
                return snapshot;
            }

            if (local)
            {
                RefreshRegion(actual, new RectInt(x0, y0, x1 - x0, y1 - y0), width, height);
                version = refreshedVersion;
                return snapshot;
            }
        }

        // 常规世界每格两个采样；大地图保持最多四百万格点，避免无界纹理与数组。
        float rate = Mathf.Min(2f, 2048f / Mathf.Max(width, height));
        int columns = Mathf.Max(1, Mathf.CeilToInt(width * rate)), rows = Mathf.Max(1, Mathf.CeilToInt(height * rate));
        var values = new float[columns * rows];
        for (int y = 0; y < rows; y++) for (int x = 0; x < columns; x++)
            values[y * columns + x] = heightAt((x + .5f) * width / columns, (y + .5f) * height / rows);
        snapshot = new AbilityHeightField(columns, rows, new Vector2(width, height), values, outside);
        flags = (byte[])actual.Clone();
        observedGround = wallGround == null ? null : (float[])wallGround.Clone();
        observedTop = wallTop == null ? null : (float[])wallTop.Clone();
        map = World.world.tiles_map;
        version = refreshedVersion;
        return snapshot;
    }

    /// <summary>按整数格扩展影响范围，保留洞口及平滑采样读取的邻格。</summary>
    private static RectInt ExpandedRegion(int x0, int y0, int x1, int y1, int padding, int width, int height)
    {
        int left = Math.Max(0, x0 - padding), bottom = Math.Max(0, y0 - padding);
        return new RectInt(left, bottom, Math.Min(width, x1 + padding) - left, Math.Min(height, y1 + padding) - bottom);
    }

    /// <summary>比较外部高度函数实际读取的数值，取全部变化格的最小覆盖范围。</summary>
    private RectInt FindChangedTiles(byte[] actual, RectInt area, int width)
    {
        int left = area.xMax, bottom = area.yMax, right = area.xMin, top = area.yMin;
        for (int y = area.yMin; y < area.yMax; y++)
        for (int x = area.xMin; x < area.xMax; x++)
        {
            int index = y * width + x;
            if (((flags[index] ^ actual[index]) & 91) == 0 &&
                observedGround[index] == wallGround[index] && observedTop[index] == wallTop[index]) continue;
            left = Math.Min(left, x);
            bottom = Math.Min(bottom, y);
            right = Math.Max(right, x + 1);
            top = Math.Max(top, y + 1);
        }

        return right <= left ? default : new RectInt(left, bottom, right - left, top - bottom);
    }

    /// <summary>更新已影响的采样及其源数据，继续共用其余只读格点。</summary>
    private void RefreshRegion(byte[] actual, RectInt dirty, int width, int height)
    {
        RectInt samples = ExpandedRegion(dirty.xMin, dirty.yMin, dirty.xMax, dirty.yMax, 4, width, height);
        snapshot = snapshot.WithRegion(Rect.MinMaxRect(samples.xMin, samples.yMin, samples.xMax, samples.yMax), heightAt);
        // 邻格只为求采样值读取。记录仅更新核对过的变化区，下一轮仍能识别边沿外的变化。
        RectInt observed = observedGround == null ? samples : dirty;
        for (int y = observed.yMin; y < observed.yMax; y++)
        {
            int from = y * width + observed.xMin;
            Array.Copy(actual, from, flags, from, observed.width);
            if (observedGround == null) continue;
            Array.Copy(wallGround, from, observedGround, from, observed.width);
            Array.Copy(wallTop, from, observedTop, from, observed.width);
        }
    }
}
