using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

/// <summary>一次完整投影的图像和结构锚点一起缓存。世界间不共享可写网格或资源句柄。</summary>
internal sealed class ManifestForm
{
    private static readonly Color[] colors = {
        new(.92f,.76f,.43f), new(.16f,.87f,.63f), new(1,.61f,.14f), new(.51f,.38f,.98f),
        new(1,.32f,.07f), new(.22f,.79f,1), new(.28f,.45f,.54f), new(.32f,.48f,1),
        new(.92f,.1f,.22f), new(1,.53f,.78f)
    };

    internal static Color Tint(Patina tint) => colors[(int)tint];
    private readonly struct Frame(PixelImage image, FormGrowth rig, FormTile tile = null)
    {
        internal readonly PixelImage Image = image;
        internal readonly FormTile Tile = tile;
        internal readonly Vector2 Tip = rig.Tip, Crown = rig.Crown, Edge = rig.Edge;
    }

    private sealed class Pool : Dictionary<(string, Icon, Patina, Gesture, int, bool), System.WeakReference<ManifestForm>> { }
    private static readonly ConditionalWeakTable<OpportunityWorld, Pool> pools = new();

    /// <summary>仅外观完全相同的投影可复用。不可变成品以完整构造键区分，个人、阵盘和药芯归各自场次。</summary>
    internal static ManifestForm Resolve(OpportunityWorld world, Origin src, Figure part, bool main, List<System.Action> jobs)
    {
        if (part.Duty is Role.Shell or Role.Foundation or Role.Conduit || part.Form == Icon.Portrait || main && src.Materials != null || src.NaturalCode != 0)
            return new ManifestForm(src, part, main, jobs);
        string material = part.Form == Icon.Relic ? src.Item?.GetCacheKey() : null;
        var key = (material, part.Form, part.Surface, part.Motion, material == null ? Pattern(src) : 0, main);
        var pool = pools.GetOrCreateValue(world);
        if (pool.TryGetValue(key, out var link) && link.TryGetTarget(out var previous)) return previous;
        if (pool.Count >= 128) pool.Clear();
        var result = new ManifestForm(src, part, main, jobs);
        pool[key] = new(result);
        return result;
    }

    private static int Pattern(Origin source) => (source.Pattern != 0 ? source.Pattern : source.Seed) & 65535;
    private FormGrowth rig;
    private NaturalModel model;
    private readonly ArtifactAppearanceMesh mesh;
    private readonly Components.ArtifactAppearance item;
    private ArtifactAppearanceRasterizer.SemanticBuffer buffer;
    private readonly bool accelerated;
    private FormProjection geometry;
    private FormLens[] inspection;
    private readonly FormGrowth.Path path;
    private readonly bool dragon;
    private readonly PixelImage[] person;
    private readonly int size, steps;
    private readonly Frame[] frames;
    private Frame current;
    internal Vector2 Crown => current.Crown;
    internal Vector2 Tip => current.Tip;
    internal bool Slim => rig.Slim;
    internal int Count => rig.Count;
    internal int Groups => rig.Groups;
    internal object Image => (object)current.Tile ?? current.Image;

    internal ManifestForm(Origin src, Figure part, bool main) : this(src, part, main, null) { }

    internal ManifestForm(Origin src, Figure part, bool main, List<System.Action> jobs)
    {
        accelerated = FormDrawBatch.Projection.Enabled;
        size = main ? 144 : 72;
        steps = main ? 16 : 6;
        frames = new Frame[2 * steps + 9];
        path = part.Motion switch
        {
            Gesture.Gather => FormGrowth.Path.Condense,
            Gesture.Descend => FormGrowth.Path.Descend,
            Gesture.Open => FormGrowth.Path.Assemble,
            Gesture.Burst => FormGrowth.Path.Burst,
            Gesture.Fade => FormGrowth.Path.Fall,
            _ => FormGrowth.Path.Extend
        };
        var form = part.Form;
        if (form == Icon.Relic && src.Item is { } appearance && ArtifactAppearanceRenderer.TryGetMesh(appearance, out mesh))
        {
            item = appearance;
            rig = FormGrowth.Bind(mesh);
            return;
        }
        // 人物图集与器物目录只能在调用线程取得。工作项只持有冻结的几何输入。
        int body = src.Dragon;
        dragon = form == Icon.Portrait && body != 0;
        bool embodied = form == Icon.Portrait && !dragon && src.Face != null &&
            (src.Face.Species == strings.SA.human || src.Face.Species == Actors.EasternHuman.id) &&
            (src.Style == 2 || !src.Face.Scholar);
        if (form == Icon.Portrait && !dragon && !embodied && src.Face != null) person = Portrait(src);
        System.Func<NaturalModel> build = null;
        if (part.Duty is Role.Shell or Role.Foundation)
        {
            var tint = Tint(part.Surface);
            build = () => new NaturalModel(part.Duty, Pattern(src), tint);
        }
        else if (embodied)
        {
            path = FormGrowth.Path.Assemble;
            var face = src.Face;
            var colorAsset = ColorAsset.getExistingColorAsset(face.Dye ?? "");
            Color dye = colorAsset?.getColorMainSecond() ?? Tint(part.Surface);
            var grip = src.Grip ?? (string.IsNullOrEmpty(face.Weapon) ? null : AssetManager.items.get(face.Weapon)?.group_id);
            build = () => new NaturalModel(face, src.Armored, grip, dye, !main);
        }
        else if (dragon)
            build = () => new NaturalModel(body & 65535, (body >> 23) & 7, (body >> 16) & 63, false, !main);
        else if (main && src.Materials?.Length > 0)
        {
            if (src.Nodes != null && src.Nodes.Length == src.Materials.Length)
                model = new NaturalModel(new InscribedDevice
                {
                    Nodes = src.Nodes,
                    Material = src.Ink,
                    Parts = src.Materials,
                    Folded = src.Folded,
                    Lowered = src.Lowered
                }, false);
            else if (src.Nodes == null)
            {
                var pill = new ElixirInterior(new ElixirProfile(src.Impurity, src.Sustained), src.Materials);
                if (pill.Cores.Length > 0) build = () => new NaturalModel(pill, true, false);
            }
        }
        else if (new NaturalForm(src.NaturalCode) is { Valid: true } nature &&
            (nature.Ore ? form == Icon.Peak : form is Icon.Tree or Icon.Flower))
            model = new NaturalModel(nature, NaturalView.Whole, !main, src.Growth);
        int pattern = Pattern(src);
        var color = Tint(part.Surface);
        void Prepare()
        {
            model ??= build == null ? new NaturalModel(form, pattern, color, !main, part.Accent) : build();
            rig = model.Rig();
            if (accelerated && jobs != null) geometry = model.Projection(rig);
        }
        if (jobs != null) jobs.Add(Prepare);
        else Prepare();
    }

    /// <summary>完整动作帧与环绕结构独立提交，保持个人面貌、衣色和原有动作。</summary>
    private static PixelImage[] Portrait(Origin src)
    {
        var face = src.Face;
        if (face.Scholar)
        {
            var dye = ColorAsset.getExistingColorAsset(face.Dye ?? "")?.getColorMainSecond() ?? Color.white;
            var atlas = Cultiway.UI.ActorPortraitStage.PaintPixels(face.Sex == ActorSex.Female, face.Skin, face.Shade, dye);
            if (atlas != null)
            {
                var frames = new PixelImage[16];
                for (int n = 0; n < frames.Length; n++)
                {
                    var rect = Cultiway.UI.ActorPortraitStage.PoseFrame((src.Style == 0 && src.Rank == 3 ? 16 : 0) + n);
                    var canvas = new PixelSurface(64, 56);
                    int start = RoundToInt(rect.y * 224) * 512 + RoundToInt(rect.x * 512);
                    for (int y = 0; y < 56; y++)
                        for (int x = 0; x < 64; x++) canvas.Set(x, y, Rgba(atlas[start + y * 512 + x]));
                    frames[n] = canvas.Capture();
                }
                return frames;
            }
        }
        var sprite = face.Render(src.Owner, out var owned);
        if (sprite == null) return null;
        var frame = PixelFxMeshView.SpriteImage(sprite);
        if (owned != null) { Object.Destroy(sprite); Object.Destroy(owned); }
        return new[] { frame };
    }

    private static Rgba32 Rgba(Color32 c) => new(c.r, c.g, c.b, c.a);

    internal bool UsesCatalog => accelerated || mesh != null;

    /// <summary>主线程先取缓存；未命中时返回需要生成的姿态编号。</summary>
    internal int Select(Passage beat, float phase)
    {
        float build = beat.Grow(phase), dissolve = beat.Leave(phase);
        if (build <= 0 || dissolve >= 1) { current = default; return -1; }
        int turn = steps == 6 ? 0 : RoundToInt(8 * Sin(PI * InverseLerp(beat.Ready, beat.Release, phase)));
        int k = build < 1 ? Min(steps - 1, (int)(build * steps)) : beat.Exit == Departure.Collapse && dissolve > 0 ?
            steps + 9 + Min(steps - 1, (int)(dissolve * steps)) : steps + turn;
        current = frames[k];
        if (current.Tile is { Valid: true } tile)
        {
            FormDrawBatch.Projection.Touch();
            tile.Last = Time.frameCount;
            if (geometry != null) geometry.Last = tile.Last;
            return -1;
        }
        return current.Image == null ? k : -1;
    }

    /// <summary>独立曲面只读模型，工作区由当前模型独占。目录和器物材质在主线程取样。</summary>
    internal void Project(int k)
    {
        int turn = k >= steps && k < steps + 9 ? k - steps : 0;
        rig.Pose(path, k < steps ? (k + .5f) / steps : 1, k > steps + 8 ? (k - steps - 8.5f) / steps : 0,
                dragon ? turn * .12f : 0);
        model?.PoseGrip(rig, turn / 8f);
        if (accelerated)
        {
            FormLens lens;
            if (mesh != null)
            {
                geometry ??= ArtifactAppearanceProjectionMesh.Build(mesh, item, rig, size);
                inspection ??= new FormLens[9];
                if (inspection[turn].Scale == 0)
                {
                    var catalog = ArtifactAppearanceCatalogLoader.Current;
                    var shot = ArtifactAppearanceRasterizer.Inspection(mesh, catalog.Templates[item.template_key], size, 20 + turn * 4, 8 + turn);
                    inspection[turn] = new FormLens(shot.Target, shot.Orientation, shot.Scale / size, .63f / (mesh.Max - mesh.Min).magnitude, shot.Light);
                }
                lens = inspection[turn];
            }
            else
            {
                geometry ??= model.Projection(rig);
                lens = model.Lens(size, turn * 2.5f);
            }
            var tile = FormDrawBatch.Projection.Render(geometry, lens, rig, size);
            if (tile != null)
            {
                frames[k] = current = new Frame(null, rig, tile);
                return;
            }
        }
        Color32[] pixels;
        if (mesh != null)
        {
            var catalog = ArtifactAppearanceCatalogLoader.Current;
            pixels = ArtifactAppearanceRasterizer.Inspect(mesh, item, catalog.Templates[item.template_key],
                catalog, size, 20 + turn * 4, 8 + turn, buffer ??= new ArtifactAppearanceRasterizer.SemanticBuffer(size), rig).Composite;
        }
        else pixels = model.Evolve(size, turn * 2.5f, rig);
        var page = new PixelSurface(size, size);
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i].a != 0) page.Set(i % size, mesh == null ? i / size : size - 1 - i / size, Rgba(pixels[i]));
        frames[k] = current = new Frame(page.Capture(), rig);
    }

    internal Vector2 Mount(Port port, int side) => port switch
    {
        Port.Tip => Tip,
        Port.Crown => Crown,
        Port.Edge => new(current.Edge.x * side, current.Edge.y),
        Port.Outlet => Vector2.down * Max(.1f, Crown.y * .75f),
        Port.Surface => current.Edge * .52f,
        _ => Vector2.zero
    };

    internal void Draw(MapSpriteEffects air, Vector2 center, float width, float phase, Color color, float turn = 0)
    {
        if (Image == null) return;
        if (current.Tile is { } tile) air.Stamp(tile, center, width, color, turn);
        else air.Stamp(current.Image, center, width, color, turn);
        if (person != null)
            air.Stamp(person[(int)(phase * 48) % person.Length], center + (person.Length > 1 ?
                new Vector2(-.058f, .046f) * width : Vector2.zero), width * .54f, color);
    }
}
