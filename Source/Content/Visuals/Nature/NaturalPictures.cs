using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Visuals.Nature;

/// <summary>世界小图仅缓存可见组合，跨帧分摊新图投影。物品图标按批次构造共享。</summary>
internal static class NaturalPictures
{
    private static readonly Dictionary<(int Code, NaturalView View, int Stage, bool Cut, float Scale), Sprite> pictures = new();
    private static readonly Dictionary<int, int> lastSeen = new();
    private static int frame, prepared, lastTrim;

    /// <summary>只为未经加工的实物取原构造。粉、液、丝和坯沿用工序成品模型。</summary>
    internal static bool Material(Entity item, out NaturalForm form, out NaturalView part)
    {
        form = default;
        part = NaturalView.Whole;
        if (!item.Tags.Has<TagIngredient>() || !item.TryGetComponent(out MaterialLot lot) || lot.Form != "Whole") return false;
        form = new NaturalForm(lot.NaturalCode);
        if (!form.Valid) return false;
        if (!form.Ore || lot.Part is "ore.core" or "ore.matrix")
            part = lot.NaturalSide ? NaturalView.Side : NaturalView.Produce;
        return true;
    }

    internal static Texture2D Texture(int size) => new(size, size, TextureFormat.RGBA32, false)
    {
        name = "NaturalForm", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
    };

    internal static Sprite Icon(NaturalForm form, NaturalView part) => Picture(form, part, 7, false, 0);

    /// <summary>图标按外观参数复用。只在首次可见时生成低密度几何。</summary>
    private static readonly Dictionary<object, Sprite> composed = new();
    internal static Sprite Composed(object key, System.Func<NaturalModel> create, float scale = 0, int size = 32)
    {
        if (composed.TryGetValue(key, out var cached))
        {
            if (scale > 0) lastSeen[cached.GetInstanceID()] = Time.frameCount;
            return cached;
        }
        if (scale > 0 && !CanPrepare(Time.frameCount)) return null;
        var image = Texture(size);
        create().Paint(image, 0, false);
        var pivot = new Vector2(.5f, scale > 0 ? .1f : .5f);
        var sprite = Sprite.Create(image, new Rect(0, 0, size, size), pivot, scale > 0 ? scale : size, 0, SpriteMeshType.FullRect);
        composed.Add(key, sprite);
        if (scale > 0) lastSeen[sprite.GetInstanceID()] = Time.frameCount;
        return sprite;
    }

    internal static Sprite Plant(Actor actor, NaturalForm form, Sprite basis)
    {
        int stage = PlantHarvest.GrowthFrame(actor);
        float height = basis.rect.height / basis.pixelsPerUnit;
        return Picture(form, NaturalView.Whole, stage, stage == 7 && !PlantHarvest.SideAvailable(actor),
            24 / (height * (1.67f + .43f * stage)));
    }

    /// <summary>内景花果和矿体保持各自的稀疏、成熟或采空外观。</summary>
    internal static Sprite HarvestSite(NaturalForm form, bool depleted, float progress)
    {
        int stage = depleted ? Mathf.Clamp((int)(progress * 7), 0, 6) : 7;
        return Picture(form, NaturalView.Whole, stage, depleted, depleted ? 17 - stage : 9);
    }

    internal static Sprite Deposit(NaturalForm form, Sprite basis) => basis == null ? null :
        Picture(form, NaturalView.Whole, 7, false, 26 * basis.pixelsPerUnit / Mathf.Max(1, basis.rect.height));

    /// <summary>屏内对象优先复用，淘汰离开镜头一百二十帧以上的地图图片。卷册图标可能仍被物品格引用。</summary>
    private static Sprite Picture(NaturalForm form, NaturalView part, int stage, bool cut, float scale)
    {
        bool world = scale > 0;
        int now = Time.frameCount;
        var key = (form.Code, part, stage, cut, scale);
        if (pictures.TryGetValue(key, out var cached))
        {
            if (world) lastSeen[cached.GetInstanceID()] = now;
            return cached;
        }
        if (world && !CanPrepare(now)) return null;
        var texture = Texture(32);
        new NaturalModel(form, part, true, stage, cut).Paint(texture, 0, false);
        var pivot = new Vector2(.5f, world ? .16f : .5f);
        var sprite = Sprite.Create(texture, new Rect(0, 0, 32, 32), pivot, world ? scale : 32, 0, SpriteMeshType.FullRect);
        pictures.Add(key, sprite);
        if (world) lastSeen.Add(sprite.GetInstanceID(), now);
        return sprite;
    }

    private static bool CanPrepare(int now)
    {
        if (now != frame)
        {
            prepared = 0;
            frame = now;
            if (lastSeen.Count > 384 && now - lastTrim > 120) Trim(now);
        }
        return prepared++ < 5;
    }

    private static void Trim(int now)
    {
        lastTrim = now;
        var oldFrames = new List<object>();
        foreach (var entry in composed)
            if (lastSeen.TryGetValue(entry.Value.GetInstanceID(), out int seen) && now - seen > 120) oldFrames.Add(entry.Key);
        foreach (var key in oldFrames)
        {
            var sprite = composed[key];
            lastSeen.Remove(sprite.GetInstanceID());
            Release(sprite);
            composed.Remove(key);
        }
        var expired = new List<(int, NaturalView, int, bool, float)>();
        foreach (var entry in pictures)
            if (entry.Key.Scale > 0 && now - lastSeen[entry.Value.GetInstanceID()] > 120) expired.Add(entry.Key);
        foreach (var key in expired)
        {
            var sprite = pictures[key];
            lastSeen.Remove(sprite.GetInstanceID());
            Release(sprite);
            pictures.Remove(key);
        }
    }

    private static void Release(Sprite sprite)
    {
        Object.Destroy(sprite.texture);
        Object.Destroy(sprite);
    }

    internal static void Clear()
    {
        foreach (var sprite in pictures.Values) Release(sprite);
        pictures.Clear();
        foreach (var sprite in composed.Values) Release(sprite);
        composed.Clear();
        lastSeen.Clear();
        frame = prepared = lastTrim = 0;
    }
}
