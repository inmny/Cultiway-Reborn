using Cultiway.Const;
using Cultiway.Content.Exploration;
using Cultiway.Core;
using UnityEngine;

namespace Cultiway.Content.MapModeVisuals;

/// <summary>未知地面用暗云完全遮住，已探索区域退出本国视野后覆上灰云。</summary>
internal sealed class WarFogRenderer : ICustomMapModeRenderer
{
    /// <summary>灰云遮住约九成地面，保留一成透光。</summary>
    private const byte MemoryOpacity = 230;
    /// <summary>每次只发布完整视野。并行绘制不读取模拟正在改写的集合。</summary>
    private sealed class Frame(Kingdom owner, WarMap map)
    {
        internal readonly Kingdom Owner = owner;
        internal readonly System.Collections.Generic.HashSet<int> Visible = new(map.Visible);
    }
    private static volatile Frame viewer;
    /// <summary>沿用地图工具的触点归属，忽略从窗口起笔或拖动镜头的操作。</summary>
    private readonly Cultiway.UI.UiMapTool selection = new();
    private Kingdom country;
    private WarMap sight;
    private MapStats world;
    private SpriteRenderer layer;
    private Texture2D texture;
    /// <summary>沿用游戏后处理的模糊着色器，单独设置采样距离，不改变相机效果。</summary>
    private Material blur;
    /// <summary>按区块记录原始遮蔽状态，避免把柔化后的边缘当成视野变化。</summary>
    private byte[] opacityByZone;
    /// <summary>未知区边界改变时，相邻区块也需要重画遮蔽带。</summary>
    private bool[] dirty;
    private Color32[] pixels;
    private byte[] clouds;
    private int revision = -1;

    /// <summary>本国单位始终保留，其他单位须位于当前视野内。渲染线程只读已采集的视野。</summary>
    internal static bool Hidden(Actor actor) =>
        viewer != null && actor != null && HiddenAt(actor.kingdom, actor.current_tile);

    /// <summary>实体和托管行人使用同一份已发布的视野，不影响户籍、移动和交战。</summary>
    internal static bool HiddenAt(Kingdom owner, WorldTile tile)
    {
        var view = viewer;
        return view != null && owner != view.Owner && !view.Visible.Contains(tile?.zone?.id ?? -1);
    }

    /// <summary>无所属单位的战斗标记也不能揭示远方战况。</summary>
    internal static bool CanSee(WorldTile tile)
    {
        var view = viewer;
        return view == null || view.Visible.Contains(tile?.zone?.id ?? -1);
    }

    /// <summary>改变观察视角，不修改国家探索任务。</summary>
    internal void Select(Kingdom target)
    {
        if (target == null || !target.isAlive() || target.wild || !target.isCiv() ||
            World.world.kingdoms.get(target.id) != target) return;
        country = target;
        world = World.world.map_stats;
        sight = SightSystem.For(country);
        SetAllDirty();
    }

    /// <summary>退出图层后清除选中状态，下次进入从全图选国。</summary>
    public void SetVisible(bool visible)
    {
        if (visible)
        {
            selection.Begin(null);
            Select(SelectedMetas.selected_kingdom ?? SelectedMetas.selected_city?.kingdom);
            return;
        }
        selection.Finish();
        if (viewer != null)
        {
            viewer = null;
            if (World.world?.unit_layer != null) World.world.unit_layer.timer = 0;
        }
        country = null;
        sight = null;
        world = null;
        if (layer != null) layer.enabled = false;
    }

    /// <summary>每轮视野更新后检查云层，只重画明暗发生变化的区域。</summary>
    public void Update(float elapsed)
    {
        // 复用地图输入，窗口上的操作和拖动镜头不切换观察对象。
        if (selection.Poll() && Input.GetMouseButtonUp(0) &&
            !Zones.isPowerForcedMapModeEnabled() && World.world.getMouseTilePosCachedFrame()?.zone is { } zoneAtMouse)
        {
            if (world == World.world.map_stats && country != null && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                if (sight.Terrain[zoneAtMouse.id] == 0) sight.Expedition.Direct(sight, zoneAtMouse.id);
            }
            else Select(zoneAtMouse.city?.kingdom);
        }
        if (country == null) return;
        if (world != World.world.map_stats || !country.isAlive())
        {
            SetVisible(false);
            return;
        }
        if (revision == sight.Revision && layer != null) return;
        World.world.unit_layer.timer = 0;
        if (layer == null) CreateLayer();
        bool changed = false;
        foreach (var zone in World.world.zone_calculator.zones)
        {
            byte opacity = sight.Terrain[zone.id] == 0 ? byte.MaxValue :
                sight.Visible.Contains(zone.id) ? (byte)0 : MemoryOpacity;
            byte previous = opacityByZone[zone.id];
            if (previous == opacity) continue;
            opacityByZone[zone.id] = opacity;
            dirty[zone.id] = true;
            if (previous == byte.MaxValue || opacity == byte.MaxValue)
                foreach (var adjacent in zone.neighbours_all) dirty[adjacent.id] = true;
            changed = true;
        }
        if (changed || !layer.enabled)
        {
            foreach (var zone in World.world.zone_calculator.zones)
            {
                if (!dirty[zone.id]) continue;
                DrawZone(zone, opacityByZone[zone.id]);
                dirty[zone.id] = false;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            SmoothEdges();
        }
        layer.enabled = true;
        viewer = new Frame(country, sight);
        revision = sight.Revision;
    }

    /// <summary>未知区连边缘也完全不透光，防止海岸和道路轮廓透出。</summary>
    /// <param name="zone">要更新的地图区域。</param>
    /// <param name="opacity">当前视野透明，记忆区九成遮蔽，未知区完全遮蔽。</param>
    private void DrawZone(TileZone zone, byte opacity)
    {
        bool edge = false;
        if (opacity != byte.MaxValue)
            foreach (var near in zone.neighbours_all)
                if (opacityByZone[near.id] == byte.MaxValue) { edge = true; break; }
        foreach (var tile in zone.tiles)
        {
            int i = tile.data.tile_id;
            // 模糊采样和显示插值各需一格，把未知区的过渡留在已探索一侧。
            bool covered = opacity == byte.MaxValue || edge && NearUnknown(tile);
            byte shade = (byte)(covered ? clouds[i] / 3 : clouds[i] + 28);
            pixels[i] = new Color32(shade, shade, (byte)(shade + 4), covered ? byte.MaxValue : opacity);
        }
    }

    /// <summary>两格内最多跨过一条横向和纵向区界，检查四角即可覆盖全部相邻区块。</summary>
    /// <param name="tile">已探索边缘的地格。</param>
    private bool NearUnknown(WorldTile tile)
    {
        int left = Mathf.Max(0, tile.x - 2), right = Mathf.Min(MapBox.width - 1, tile.x + 2);
        int bottom = Mathf.Max(0, tile.y - 2), top = Mathf.Min(MapBox.height - 1, tile.y + 2);
        return Unknown(left, bottom) || Unknown(right, bottom) || Unknown(left, top) || Unknown(right, top);

        bool Unknown(int x, int y) => opacityByZone[World.world.GetTileSimple(x, y).zone.id] == byte.MaxValue;
    }

    /// <summary>视野发生变化时才对整张云图滤波，结果留在显卡上供原图层使用。</summary>
    private void SmoothEdges()
    {
        if (blur == null) return;
        var previous = RenderTexture.active;
        var output = RenderTexture.GetTemporary(texture.width, texture.height, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        try
        {
            RenderTexture.active = output;
            if (!blur.SetPass(0)) return;
            // 游戏的双重滤波着色器直接读取裁剪空间坐标，普通 Blit 只会覆盖四分之一画面。
            GL.Begin(GL.QUADS);
            GL.TexCoord2(0, 0); GL.Vertex3(-1, -1, 0);
            GL.TexCoord2(0, 1); GL.Vertex3(-1, 1, 0);
            GL.TexCoord2(1, 1); GL.Vertex3(1, 1, 0);
            GL.TexCoord2(1, 0); GL.Vertex3(1, -1, 0);
            GL.End();
            RenderTexture.active = previous;
            Graphics.CopyTexture(output, texture);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(output);
        }
    }

    /// <summary>按地块生成深灰蓝色云纹，三层大小不同的噪声只在创建纹理时计算一次。</summary>
    private void CreateLayer()
    {
        int w = MapBox.width, h = MapBox.height;
        opacityByZone = new byte[World.world.zone_calculator.zones.Count];
        dirty = new bool[opacityByZone.Length];
        pixels = new Color32[w * h];
        clouds = new byte[pixels.Length];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float noise = 0.55f * Mathf.PerlinNoise(x / 18f, y / 18f)
                        + 0.32f * Mathf.PerlinNoise(x / 7f, y / 7f)
                        + 0.13f * Mathf.PerlinNoise(x / 3f, y / 3f);
            clouds[y * w + x] = (byte)Mathf.SmoothStep(22, 68, (noise - 0.22f) * 1.8f);
        }
        texture = new Texture2D(w, h, TextureFormat.RGBA32, false, true)
        {
            filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        var shader = Shader.Find("Sleek Render/Post Process/Downsample Dualfilter Blur");
        if (shader != null && shader.isSupported &&
            (SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.RTToTexture) != 0)
        {
            blur = new Material(shader) { name = "Cultiway_WarFogBlur", hideFlags = HideFlags.DontSave };
            blur.SetTexture("_MainTex", texture);
            blur.SetVector("_TexelSize", new Vector4(.5f / w, .5f / h, w, h));
        }
        layer = new GameObject("[layer] War Fog").AddComponent<SpriteRenderer>();
        layer.enabled = false;
        layer.transform.SetParent(World.world.transform, false);
        layer.sortingLayerName = RenderSortingLayerNames.MapOverlay_6;
        layer.sortingOrder = 10;
        layer.sprite = Sprite.Create(texture, new Rect(0, 0, w, h), Vector2.zero, 1f, 0, SpriteMeshType.FullRect);
    }

    /// <summary>强制下次刷新。</summary>
    public void SetAllDirty() => revision = -1;

    /// <summary>换世界时释放旧地图资源。</summary>
    public void ClearWorld()
    {
        SetVisible(false);
        if (layer != null)
        {
            Object.Destroy(layer.sprite);
            Object.Destroy(layer.gameObject);
        }
        if (texture != null) Object.Destroy(texture);
        if (blur != null) Object.Destroy(blur);
        blur = null;
        opacityByZone = null;
        dirty = null;
        layer = null;
        texture = null;
        pixels = null;
        clouds = null;
    }
}
