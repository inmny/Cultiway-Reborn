using Cultiway.Core.Visuals.Forms;
using System;
using System.Collections.Generic;
using System.IO;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Content.Crafting;
using Cultiway.Utils.Extension;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Cultiway.Content.UI;

/// <summary>物品小图共用一张图集。只为当前查看的实物加载一张有方向和拆解图的图集。</summary>
internal sealed partial class CreationInspection : IDisposable
{
    /// <summary>行号与灵物模型导出表对应。</summary>
    internal enum Shape { Lotus, Horn, Slices, Pill, Seal, Dragon, Sentinel, Drake, Crystal, Billet, Thread, Paper, Essence, Powder, Herb, Outcrop, Worker }

    /// <summary>静态小图按形态和材质共享，不保留物品、宿主或世界引用。</summary>
    private static readonly Dictionary<(Shape Shape, int Style), Sprite> icons = new();
    // 仅供已经入库的旧物恢复旧图集行号，新矿体始终从自身构造投影。
    private static readonly string[] legacyOre =
    [
        "ore.iron", "ore.copper", "ore.jade", "ore.agate", "ore.frost", "ore.ember",
        "ore.magnet", "ore.silt", "ore.solar", "ore.star", "ore.void", "ore.chaos"
    ];
    private static Texture2D atlas;
    private static Texture2D world, plants, resources;
    private static readonly Dictionary<(int Row, int Frame, float Height), Sprite> mapFrames = new();
    private readonly Texture2D sheet;
    private NaturalModel natural;
    internal readonly ElixirInterior Medicine;
    internal bool Section { get; private set; }
    internal int Selected => camera?.Selected ?? 0;
    private readonly FormObservation camera;
    private int angle;
    private bool opened;
    internal bool Interactive => camera != null;

    /// <summary>手势改变镜头并标记下一次需要投影。</summary>
    internal void Turn(float yaw, float pitch)
    {
        camera?.Turn(yaw, pitch);
        frame = -1;
    }

    internal void Pick(Vector2 uv)
    {
        if (layer != null && frame >= 0)
        {
            layer.Pick(camera, uv, frame);
            ApplyFinish();
            return;
        }
        camera?.Pick(uv);
        frame = -1;
    }
    private float elapsed;
    private int frame = -1;

    /// <summary>当前是否展示部件分离的结构。</summary>
    internal bool Opened => camera?.Opened ?? opened;

    /// <summary>从实际形态及材料选图，普通金丹材料与可服用丹药各自处理。</summary>
    private static (Shape Shape, int Style)? Resolve(Entity item)
    {
        if (!item.TryGetComponent(out ItemShape shape)) return null;
        item.TryGetComponent(out MaterialLot lot);
        if (item.HasComponent<Elixir>())
        {
            int color = 0;
            if (item.TryGetComponent(out CraftIngredients batch))
                foreach (var input in batch.Inputs)
                {
                    if (input.Conduction >= .9f) { color = 2; break; }
                    if (input.Activity > .3f) color = 1;
                }
            return (Shape.Pill, color);
        }
        if (item.HasComponent<Talisman>())
        {
            int paper = 0;
            if (item.TryGetComponent(out CraftIngredients materials))
                foreach (var input in materials.Inputs)
                    paper = Math.Max(paper, input.Form == "Paper" ? 2 : 1);
            return (Shape.Seal, paper);
        }
        if (!item.Tags.Has<TagIngredient>()) return null;
        switch (lot.Form)
        {
            case "Alloy":
            case "Ingot": return (Shape.Billet, 0);
            case "Carved":
            case "Tempered": return (Shape.Billet, 1);
            case "Thread": return (Shape.Thread, lot.Supports(MaterialStructure.MoonSilk) ? 1 : 0);
            case "Cloth":
            case "Paper": return (Shape.Paper, lot.Activity > .3f ? 1 : 0);
            case "Blend":
            case "Pigment":
            case "Extract": return (Shape.Essence, 0);
            case "Refined": return (Shape.Essence, 1);
            case "Powder": return (Shape.Powder, lot.Conductive ? 1 : 0);
        }
        if (lot.Form == "Whole" && lot.Part != null)
        {
            if (shape.Type == ItemShapes.Ball && lot.Part.StartsWith("yao.core.", StringComparison.Ordinal))
                return (Shape.Pill, lot.Impurity > .5f ? 0 : lot.Conduction >= .6f ? 2 : 1);
            if (PlantHarvest.Find(lot.Part) is { } herb && herb.Shape != ItemShapes.Lotus)
                return (Shape.Herb, Array.IndexOf(PlantHarvest.Types, herb));
            int row = Array.IndexOf(legacyOre, lot.Part);
            if (row >= 0) return (Shape.Outcrop, row);
        }
        if (shape.Type == ItemShapes.Crystal) return (Shape.Crystal, lot.Activity > .3f ? 1 : 0);
        if (shape.Type == ItemShapes.Horn)
            return (lot.Form is "Cut" or "Scrap" ? Shape.Slices : Shape.Horn, lot.Conduction >= .9f ? 0 : 1);
        if (shape.Type != ItemShapes.Lotus) return null;
        int style = item.TryGetComponent(out ElementRoot root) && root.Fire > root.Water ? 1 : 0;
        return (Shape.Lotus, style);
    }

    /// <summary>原图标入口在没有专用形态时仍能使用旧资源。</summary>
    internal static Sprite Icon(Entity item)
    {
        if (ElixirInterior.Read(item) is { Cores.Length: > 0 } pill)
        {
            var core = pill.Cores[0];
            return NaturalPictures.Composed((core.Kind, core.Color, pill.Dose.Impurity, pill.Conduction, pill.Dose.Sustained), () => new NaturalModel(pill, false, true));
        }
        if (item.TryGetComponent(out InscribedDevice worker) && worker.Mobile) return new WorkerView(worker).Icon();
        if (item.TryGetComponent(out MaterialLot horn) && horn.NaturalCode >> 26 == 2 && horn.Form is "Whole" or "Scrap")
            return NaturalPictures.Composed((Shape.Horn, horn.NaturalCode), () => NaturalModel.Crown(horn.NaturalCode, true));
        if (NaturalPictures.Material(item, out var form, out var part)) return NaturalPictures.Icon(form, part);
        if (Resolve(item) is not { } key) return null;
        return Decorate(GetIcon(key.Shape, key.Style), key.Shape, key.Style, Surface(item, key.Shape));
    }

    /// <summary>背包、提示与人物志取同一版小图。</summary>
    internal static Sprite GetIcon(Shape shape, int style = 0)
    {
        if (icons.TryGetValue((shape, style), out var sprite)) return sprite;
        bool natural = shape is Shape.Herb or Shape.Outcrop or Shape.Worker;
        var sheet = natural ? (resources ??= Load("resources")) : (atlas ??= Load("icons"));
        if (!sheet) return null;
        int row = natural ? shape - Shape.Herb : (int)shape;
        var rect = new Rect(style * 32, sheet.height - (row + 1) * 32, 32, 32);
        sprite = Sprite.Create(sheet, rect, Vector2.one * .5f, 32, 0, SpriteMeshType.FullRect);
        icons.Add((shape, style), sprite);
        return sprite;
    }

    /// <summary>人物志与地图都用原件确认载体。随侍位置还须核对当前的控制者。</summary>
    internal static Sprite CarrierFrame(Actor actor, Actor controller, int phase, float scale = 0)
    {
        if (actor == null || actor.isRekt() || actor.asset != Actors.GhostFire || !actor.isAlive() ||
            !actor.TryGetExtend(out var body) || !body.TryGetComponent(out DeviceCarrier link) ||
            link.Source.IsNull || !link.Source.TryGetComponent(out InscribedDevice device) ||
            device.Carrier != actor.id || !device.Mobile || !device.Deployed ||
            controller != null && (device.Autonomous || device.Owner != controller.id)) return null;
        return new WorkerView(device).Icon(phase, scale);
    }

    /// <summary>原版批量绘制完成后，按灵植品种和成熟度或当前傀儡的飞行动画取世界小图。</summary>
    internal static Sprite WorldFrame(Actor actor, Sprite basis)
    {
        if (!basis) return null;
        float height = basis.rect.height / basis.pixelsPerUnit;
        if (height <= 0) return null;
        if (actor.asset == Actors.GhostFire)
        {
            int phase = (int)(World.world.getCurWorldTime() * 8) & 7;
            return CarrierFrame(actor, null, phase, 16 / height);
        }
        var form = PlantHarvest.Form(actor);
        if (form.Valid) return NaturalPictures.Plant(actor, form, basis);
        var species = PlantHarvest.Kind(actor);
        if (species == null) return null;
        int row = Array.IndexOf(PlantHarvest.Types, species);
        int frame = PlantHarvest.GrowthFrame(actor);
        var key = (row, frame, height);
        if (mapFrames.TryGetValue(key, out var sprite)) return sprite;
        var sheet = row > 0 ? plants ??= Load("plants") : world ??= Load("world");
        if (!sheet) return null;
        int y = row > 0 ? sheet.height - row * 32 : 32;
        var rect = new Rect(frame * 32, y, 32, 32);
        sprite = Sprite.Create(sheet, rect, new Vector2(.5f, .22f), 22 / height, 0, SpriteMeshType.FullRect);
        mapFrames.Add(key, sprite);
        return sprite;
    }

    /// <summary>资源重载时释放旧的小图，已展开的大图由对应窗口归还。</summary>
    internal static void ClearIcons()
    {
        NaturalPictures.Clear();
        Worldfall.WorldfallNaturalForms.Clear();
        layers.Clear();
        foreach (var sprite in decorated.Values)
        {
            Object.Destroy(sprite.texture);
            Object.Destroy(sprite);
        }
        decorated.Clear();
        foreach (var icon in icons.Values) Object.Destroy(icon);
        icons.Clear();
        foreach (var sprite in mapFrames.Values) Object.Destroy(sprite);
        mapFrames.Clear();
        Object.Destroy(plants);
        Object.Destroy(resources);
        plants = resources = null;
        Object.Destroy(world);
        world = null;
        Object.Destroy(atlas);
        atlas = null;
    }

    /// <summary>图集使用最近邻采样，上传后归还像素副本。</summary>
    private static Texture2D Load(string name, bool readable = true)
    {
        string path = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content", "CreationModels", name + ".png");
        if (!File.Exists(path)) return null;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
        {
            name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
        };
        if (texture.LoadImage(File.ReadAllBytes(path), !readable)) return texture;
        Object.Destroy(texture);
        return null;
    }

    private CreationInspection(Texture2D sheet, FormAtlas layer, Finish finish, Shape shape)
    {
        this.sheet = sheet;
        this.layer = layer;
        colorPart = shape == Shape.Dragon ? 4 : 2;
        this.finish = finish;
        if (layer == null) return;
        camera = new FormObservation(FormAtlas.Size);
        original = sheet.GetPixels32();
        if (!finish.Plain) ApplyFinish();
    }

    /// <summary>仅在玩家选择查看时申请动态画面。</summary>
    internal static CreationInspection Open(Entity item)
    {
        if (ElixirInterior.Read(item) is { Cores.Length: > 0 } pill)
            return new CreationInspection(new NaturalModel(pill, false, false), pill);
        if (item.TryGetComponent(out InscribedDevice worker))
            return new CreationInspection(worker.Mobile ? new WorkerView(worker).Model() : new NaturalModel(worker, false));
        if (item.TryGetComponent(out MaterialLot horn) && horn.NaturalCode >> 26 == 2 && horn.Form is "Whole" or "Scrap")
            return new CreationInspection(NaturalModel.Crown(horn.NaturalCode, false));
        if (NaturalPictures.Material(item, out var form, out var part))
            return new CreationInspection(new NaturalModel(form, part, false));
        return Resolve(item) is { } key ? OpenParts(key.Shape, key.Style, Surface(item, key.Shape)) : null;
    }

    /// <summary>查看此刻的植株。观察方向和部件展开不影响地图。</summary>
    internal static CreationInspection OpenPlant(Actor actor, NaturalForm form) =>
        new(new NaturalModel(form, NaturalView.Whole, false, PlantHarvest.GrowthFrame(actor),
            PlantHarvest.Ready(actor) && !PlantHarvest.SideAvailable(actor)));

    private CreationInspection(NaturalModel model, ElixirInterior medicine = null)
    {
        Medicine = medicine;
        natural = model;
        sheet = NaturalPictures.Texture(144);
        camera = new FormObservation(sheet.width);
    }

    /// <summary>打开一个已登记的模型。</summary>
    internal static CreationInspection Open(Shape shape, int style = 0) => OpenParts(shape, style, default);

    private static CreationInspection OpenParts(Shape shape, int style, Finish tint)
    {
        var parts = Parts(shape, style);
        var texture = Load(shape.ToString().ToLowerInvariant() + style, parts != null);
        return texture ? new CreationInspection(texture, parts, tint, shape) : null;
    }

    /// <summary>切换前后左右与拆解方位。展开时每步转两个方位。</summary>
    internal void Select(int command)
    {
        if (camera != null)
        {
            if (command == 3 && Medicine != null)
            {
                Section = !Section;
                camera.Opened = false;
                natural = new NaturalModel(Medicine, Section, false);
            }
            else if (command == 2)
            {
                if (Section)
                {
                    Section = false;
                    natural = new NaturalModel(Medicine, false, false);
                }
                camera.Opened = !camera.Opened;
            }
            else camera.Turn((command == 0 ? -1 : 1) * (camera.Opened ? 45 : 22.5f), 0);
            frame = -1;
            return;
        }
        if (command == 2) opened = !opened;
        else angle = (angle + (command == 0 ? -1 : 1) * (opened ? 2 : 1) + 16) % 16;
    }

    /// <summary>固定视角展示结构，正面展示待机。画面无变化时无需写入界面。</summary>
    internal void Draw(RawImage image, float delta)
    {
        if (natural != null)
        {
            if (frame < 0) natural.Observe(sheet, camera);
            frame = 0;
            image.uvRect = new Rect(0, 0, 1, 1);
            image.texture = sheet;
            return;
        }
        elapsed = (elapsed + delta) % 1f;
        if (camera != null)
        {
            angle = Mathf.RoundToInt(camera.Yaw / 22.5f) % 16;
            opened = camera.Opened;
        }
        int next = opened ? 24 + angle / 2 : angle == 0 ? 16 + (int)(elapsed * 8) : angle;
        if (next == frame && image.texture == sheet) return;
        frame = next;
        image.texture = sheet;
        image.uvRect = new Rect(frame % 8 / 8f, (3 - frame / 8) / 4f, 1 / 8f, .25f);
    }

    /// <summary>关窗与换世界时释放当前图集。</summary>
    public void Dispose() => Object.Destroy(sheet);
}
