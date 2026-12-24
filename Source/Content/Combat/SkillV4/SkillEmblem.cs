using System;
using Cultiway.Content.KnightCombat;
using System.Collections.Generic;
using System.IO;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>构图只依赖可见结构。后招条件、作者和耗费留给说明，不能拿编号扰动像素。</summary>
internal readonly struct SkillEmblem
{
    internal readonly string Basis, Other, Child, Layout, Signature;
    internal readonly SpellGesture Gesture;
    internal readonly int Copies, Waves;
    internal readonly SpellFlightRoute Route;
    internal readonly SwarmBond Bond;
    internal readonly SpellSourceKind? Source;
    internal readonly bool Return;
    internal readonly SwarmLayout? To;

    internal SkillEmblem(string basis, SpellFacts facts = null, SpellV4Design design = null)
    {
        Basis = basis;
        Other = design?.Companions is { Length: > 0 } members ? members[0] : null;
        string next = design?.Follow ?? (design?.Stages is { Length: > 0 } stages ? stages[0].Spell : null);
        Child = next == null ? null : SpellV4Catalog.FamilyOf(next);
        Layout = design?.Cadence?.Layout.ToString() ?? facts?.Layout;
        Gesture = facts?.Gesture ?? SpellGesture.Unspecified;
        Copies = Math.Min(6, design?.Swarm?.Count ?? design?.Cadence?.Count ?? design?.Arrangement?.Slots.Length ?? 1);
        Waves = facts?.Waves ?? 1;
        Route = facts?.Route ?? SpellFlightRoute.Native;
        Bond = facts?.Bond ?? SwarmBond.Independent;
        Source = facts?.Source;
        Return = facts?.Returns > 0 || Route == SpellFlightRoute.Return;
        To = facts?.Destination;
        Signature = $"{Basis}|{Other}|{Child}|{Layout}|{Copies}|{Route}|{Bond}|{Source}|{Return}|{To}|{Gesture}|{Math.Min(4,Waves)}";
    }
}

/// <summary>主线程只负责图集解码与提交。画稿来自演武的前后景，不持有场内对象。</summary>
internal static class SkillIcons
{
    private static Dictionary<string, Color32[]> ink;
    // UI 目录重复刷新同一配方时，避免反复拆解效果和申请数组。
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SpellRecipe, SkillReading> pages = new();
    private const int Capacity = 512;
    private static readonly Dictionary<(string, int, int), LinkedListNode<Entry>> index = new();
    private static readonly LinkedList<Entry> recent = new();
    private sealed class Entry((string, int, int) key, Sprite image)
    {
        internal readonly (string, int, int) Key = key;
        internal readonly Sprite Image = image;
    }

    internal static int Hits { get; private set; }
    internal static int Misses { get; private set; }
    internal static int Bytes { get; private set; }
    internal static int Count => index.Count;

    /// <summary>目录、魔网与附体共用。原有武学、失传条目由调用处保留原图。</summary>
    internal static Sprite For(string id, int size = 32)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var draft = SpellV4Creations.Find(id);
        var technique = draft?.Knight?.Technique;
        if (technique != null || draft == null && KnightTechniqueCatalog.TryGet(id,out technique))
            return Draw(SkillReading.Technique(technique,null,draft).Emblem,size);
        var recipe = draft?.Recipe ?? SpellV4Catalog.RecipeFor(id);
        if (recipe == null) return null;
        if (!pages.TryGetValue(recipe,out var reading) || reading.Id != id)
        {
            reading = SkillReading.Spell(id,draft);
            if (reading == null) return null;
            if (!pages.TryGetValue(recipe,out _)) pages.Add(recipe,reading);
        }
        return Draw(reading.Emblem,size);
    }

    private static void Load()
    {
        if (ink != null) return;
        var poses = new Dictionary<string, Color32[]>(StringComparer.Ordinal);
        string dir = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content", "SkillArt");
        var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!File.Exists(Path.Combine(dir,"keys.txt")) || !File.Exists(Path.Combine(dir,"poses.png")) ||
                !sheet.LoadImage(File.ReadAllBytes(Path.Combine(dir,"poses.png")))) return;
            var keys = File.ReadAllLines(Path.Combine(dir,"keys.txt"));
            var pixels = sheet.GetPixels32();
            int columns = sheet.width / 64;
            if (columns == 0 || keys.Length > columns * (sheet.height / 64)) return;
            for (int i = 0; i < keys.Length; i++)
            {
                var tile = new Color32[4096];
                int first = (sheet.height - (1+i/columns)*64)*sheet.width + i%columns*64;
                for (int y = 0; y < 64; y++) Array.Copy(pixels, first+y*sheet.width, tile, y*64, 64);
                poses.Add(keys[i], tile);
            }
        }
        finally
        {
            ink = poses;
            UnityEngine.Object.Destroy(sheet);
        }
    }

    /// <summary>格子只取静帧。被选中的大图可以按四相位刷新。</summary>
    internal static Sprite Draw(SkillEmblem plan, int size = 32, int phase = 0)
    {
        if (string.IsNullOrEmpty(plan.Basis)) return null;
        int n = size <= 16 ? 16 : size <= 24 ? 24 : size <= 32 ? 32 : size <= 48 ? 48 : 64;
        var key = (plan.Signature, n, phase & 3);
        if (index.TryGetValue(key, out var node))
        {
            recent.Remove(node);
            recent.AddFirst(node);
            Hits++;
            return node.Value.Image;
        }
        Load();
        if (!ink.ContainsKey(plan.Basis)) return null;
        Misses++;
        var pixels = new EmblemPainter(ink, plan, n, phase & 3).Paint();
        var texture = new Texture2D(n,n,TextureFormat.RGBA32,false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var image = Sprite.Create(texture, new Rect(0,0,n,n), new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        image.name = plan.Basis;
        index[key] = recent.AddFirst(new Entry(key,image));
        Bytes += n*n*4;
        if (index.Count > Capacity) RemoveLast();
        return image;
    }

    private static void RemoveLast()
    {
        var entry = recent.Last.Value;
        index.Remove(entry.Key);
        recent.RemoveLast();
        Bytes -= entry.Key.Item2 * entry.Key.Item2 * 4;
        // 可见的 Image、技能栏描述仍可能使用此精灵。交给 Unity 的未引用资源回收。
    }

    internal static void Clear()
    {
        recent.Clear();
        index.Clear();
        Bytes = Hits = Misses = 0;
    }
}
