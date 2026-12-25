using System;
using Cultiway.Content.KnightCombat;
using System.Collections.Generic;
using System.IO;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>构图只依赖可见结构。后招条件、作者和耗费留给说明，不能拿编号扰动像素。</summary>
internal readonly struct SkillEmblem
{
    internal readonly string Basis, Other, Child, Layout, Signature;
    internal readonly SpellGesture Gesture;
    internal readonly int Copies, Waves;
    internal readonly string[] Members;
    internal readonly CastPicture Formation;
    internal readonly Vector3[] Trail;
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
        Formation = facts?.Formation;
        Members = design?.Companions == null ? null : (string[])design.Companions.Clone();
        Copies = Formation?.Slots.Length ?? 1;
        Waves = facts?.Waves ?? 1;
        Route = facts?.Route ?? SpellFlightRoute.Native;
        Bond = facts?.Bond ?? SwarmBond.Independent;
        Source = facts?.Source;
        Return = facts?.Returns > 0 || Route == SpellFlightRoute.Return;
        Trail = SamplePath(Formation?.Path, Route);
        To = facts?.Destination;
        // 只有画面发生改变时才需要新缓存项。来源、成员顺序和路径不得与另一件成品串图。
        string companions = Members == null ? "" : string.Join(",", Members);
        var key = new System.Text.StringBuilder($"{Basis}|{companions}|{Child}|{Layout}|{Copies}|{Route}|{Bond}|{Source}|{Return}|{To}|{Gesture}|{Waves}");
        if (Formation != null)
        {
            foreach (var path in Formation.Path) key.Append((char)('A'+(int)path));
            foreach (var slot in Formation.Slots)
            {
                key.Append('|').Append(slot.Member).Append(',').Append(slot.Delay).Append(',').Append(slot.Turn);
                key.Append(',').Append((int)(slot.End.x*256)).Append(',').Append((int)(slot.End.y*256)).Append(',').Append((int)(slot.End.z*256));
            }
        }
        Signature = key.ToString();
    }

    /// <summary>出手方向沿用实际曲线，无需在后台创建虚拟施术者。</summary>
    private static Vector3[] SamplePath(SpellFlightRoute[] path, SpellFlightRoute route)
    {
        if (path is not { Length: > 0 } && route == SpellFlightRoute.Native) return null;
        int count = path is { Length: > 0 } ? path.Length : 1;
        var trail = new Vector3[count*12+1];
        for (int i=0;i<count;i++)
        {
            var way = path is { Length: > 0 } ? path[i] : route;
            Vector3 origin = trail[i*12], aim = origin+Vector3.right*6;
            for (int j=1;j<=12;j++)
                trail[i*12+j] = way == SpellFlightRoute.Native ? Vector3.Lerp(origin,aim,j/12f) :
                    SpellFlight.At(way,origin,aim,Vector3.zero,Vector2.right,j/12f,1,1);
        }
        return trail;
    }
}

/// <summary>主线程只负责图集解码与提交。画稿来自演武的前后景，不持有场内对象。</summary>
internal static class SkillIcons
{
    private static Dictionary<string, PoseInk> ink;
    // UI 目录重复刷新同一配方时，避免反复拆解效果和申请数组。
    private static System.Runtime.CompilerServices.ConditionalWeakTable<SpellRecipe, SkillReading> pages = new();
    private const int Capacity = 512;
    private static int generation;
    private static int movingBytes;
    private const int AnimationLimit = 8*1024*1024, StillLimit = 16*1024*1024;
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
    internal static Sprite For(string id, int size = 32) =>
        Resolve(id) is { } plan ? Draw(plan, size) : null;

    /// <summary>封面借用同一份术式画稿，先合成再上传，不回读显存。</summary>
    internal static Color32[] Imprint(string id, int size)
    {
        if (Resolve(id) is not { } plan || string.IsNullOrEmpty(plan.Basis)) return null;
        Load();
        return ink.ContainsKey(plan.Basis) ? new EmblemPainter(ink, plan, size, 0).Paint() : null;
    }

    private static SkillEmblem? Resolve(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var draft = SpellV4Creations.Find(id);
        var technique = draft?.Knight?.Technique;
        if (technique != null || draft == null && KnightTechniqueCatalog.TryGet(id,out technique))
            return SkillReading.Technique(technique,null,draft).Emblem;
        var recipe = draft?.Recipe ?? SpellV4Catalog.RecipeFor(id);
        if (recipe == null) return null;
        if (!pages.TryGetValue(recipe,out var reading) || reading.Id != id)
        {
            reading = SkillReading.Spell(id,draft);
            if (reading == null) return null;
            if (!pages.TryGetValue(recipe,out _)) pages.Add(recipe,reading);
        }
        return reading.Emblem;
    }

    private static void Load()
    {
        if (ink != null) return;
        var poses = new Dictionary<string, PoseInk>(StringComparer.Ordinal);
        string dir = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content", "SkillArt");
        var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!File.Exists(Path.Combine(dir,"keys.txt")) || !File.Exists(Path.Combine(dir,"poses.png")) ||
                !sheet.LoadImage(File.ReadAllBytes(Path.Combine(dir,"poses.png")))) return;
            var keys = File.ReadAllLines(Path.Combine(dir,"keys.txt"));
            var pixels = sheet.GetPixels32();
            const int side = PoseInk.Side;
            int columns = sheet.width / side;
            if (columns == 0 || keys.Length > columns * (sheet.height / side)) return;
            for (int i = 0; i < keys.Length; i++)
            {
                var tile = new Color32[side*side];
                int first = (sheet.height - (1+i/columns)*side)*sheet.width + i%columns*side;
                for (int y = 0; y < side; y++) Array.Copy(pixels, first+y*sheet.width, tile, y*side, side);
                poses.Add(keys[i], new PoseInk(tile));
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
        int n = size < 20 ? 16 : size < 28 ? 24 : size < 40 ? 32 : size < 56 ? 48 : 64;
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
        return Upload(plan,n,phase & 3,pixels);
    }

    private static Sprite Upload(SkillEmblem plan,int n,int phase,Color32[] pixels)
    {
        var key = (plan.Signature,n,phase);
        if (index.TryGetValue(key,out var existing)) return existing.Value.Image;
        var texture = new Texture2D(n,n,TextureFormat.RGBA32,false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var image = Sprite.Create(texture, new Rect(0,0,n,n), new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        image.name = plan.Basis;
        index[key] = recent.AddFirst(new Entry(key,image));
        Bytes += n*n*4;
        if (phase!=0) movingBytes += n*n*4;
        while (index.Count > Capacity || movingBytes > AnimationLimit || Bytes-movingBytes > StillLimit) RemoveLast();
        return image;
    }

    private static void RemoveLast()
    {
        var entry = recent.Last.Value;
        index.Remove(entry.Key);
        recent.RemoveLast();
        int bytes = entry.Key.Item2 * entry.Key.Item2 * 4;
        Bytes -= bytes;
        if (entry.Key.Item3!=0) movingBytes -= bytes;
        // 可见的 Image、技能栏描述仍可能使用此精灵。交给 Unity 的未引用资源回收。
    }

    /// <summary>一个可见详情只持有一张工作票，后台仅写像素。更换页面或世界后不再上传旧图。</summary>
    internal sealed class Preview : IDisposable
    {
        private readonly int epoch = generation;
        private readonly SkillEmblem plan;
        private readonly Color32[][] pending = new Color32[4][];
        private readonly Sprite[] images = new Sprite[4];
        private readonly SimulationWorkerPool.WorkTicket ticket;
        private volatile bool closed;
        private bool collecting;

        internal Preview(SkillEmblem plan)
        {
            this.plan = plan;
            images[0]=Draw(plan,48);
            if (images[0]==null) return;
            for (int i=1;i<4;i++)
                if (index.TryGetValue((plan.Signature,48,i),out var found)) images[i]=found.Value.Image;
            bool[] missing = {false,images[1]==null,images[2]==null,images[3]==null};
            if (!missing[1] && !missing[2] && !missing[3]) return;
            var atlas = ink;
            collecting = true;
            ticket = SimulationWorkerPool.Instance.BeginIndexed(1,4,i=>
            {
                if (!closed && missing[i]) pending[i]=new EmblemPainter(atlas,plan,48,i).Paint();
            });
        }

        internal Sprite Frame(int phase)
        {
            if (closed || generation!=epoch) return null;
            if (collecting)
            {
                var pool=SimulationWorkerPool.Instance;
                if (!pool.IsCompleted(ticket)) return images[0];
                collecting=false;
                pool.Complete(ticket);
            }
            int part=phase & 3;
            if (pending[part]!=null)
            {
                images[part]=Upload(plan,48,part,pending[part]);
                pending[part]=null;
            }
            return images[part] ?? images[0];
        }

        public void Dispose()
        {
            closed=true;
            if (!collecting) return;
            collecting=false;
            var pool=SimulationWorkerPool.Instance;
            pool.Wait(ticket);
            pool.Complete(ticket);
        }
    }

    internal static void Clear()
    {
        generation++;
        pages = new();
        movingBytes=0;
        recent.Clear();
        index.Clear();
        Bytes = Hits = Misses = 0;
    }
}
