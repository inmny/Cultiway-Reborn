using System;
using Cultiway.Core.Pathfinding;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cultiway.Abstract;
using Cultiway.Utils;
using UnityEngine;

namespace Cultiway.Content
{
    public partial class TopTileTypes : ExtendLibrary<TopTileType, TopTileTypes>
    {
        /// <summary>图集内给每张地块贴图留出的边缘。</summary>
        private const int RuntimeAtlasPadding = 3;
        /// <summary>原版地块在绘制网格中的宽度。</summary>
        private const float TileCellWidth = 4f;

        private static Dictionary<string, Sprite[]> _runtimeTileSpritesByAssetId;

        /// <summary>道口单独选图，不混进普通轨道的十六种连接方向。</summary>
        internal static readonly TileSprites CrossingSprites = new();

        protected override bool AutoRegisterAssets()
        {
            return true;
        }

        [CloneSource("road")]
        public static TopTileType TrainTrack { get; private set; }

        /// <summary>东西向木桥，桥下保留航道。</summary>
        [CloneSource("road")]
        public static TopTileType BridgeHorizontal { get; private set; }

        /// <summary>南北向木桥。</summary>
        [CloneSource("road")]
        public static TopTileType BridgeVertical { get; private set; }

        /// <summary>东西向石桥。</summary>
        [CloneSource("road")]
        public static TopTileType StoneBridgeHorizontal { get; private set; }

        /// <summary>南北向石桥。</summary>
        [CloneSource("road")]
        public static TopTileType StoneBridgeVertical { get; private set; }

        /// <summary>东西向钢桥。</summary>
        [CloneSource("road")]
        public static TopTileType SteelBridgeHorizontal { get; private set; }

        /// <summary>南北向钢桥。</summary>
        [CloneSource("road")]
        public static TopTileType SteelBridgeVertical { get; private set; }

        /// <summary>石桥横向桥面的下侧护栏。</summary>
        [CloneSource("road")]
        public static TopTileType StoneBridgeHorizontalBottom { get; private set; }
        /// <summary>石桥横向桥面的上侧护栏。</summary>
        [CloneSource("road")]
        public static TopTileType StoneBridgeHorizontalTop { get; private set; }
        /// <summary>石桥纵向桥面的左侧护栏。</summary>
        [CloneSource("road")]
        public static TopTileType StoneBridgeVerticalLeft { get; private set; }
        /// <summary>石桥纵向桥面的右侧护栏。</summary>
        [CloneSource("road")]
        public static TopTileType StoneBridgeVerticalRight { get; private set; }

        /// <summary>钢桥横向桥面的下侧护栏。</summary>
        [CloneSource("road")]
        public static TopTileType SteelBridgeHorizontalBottom { get; private set; }
        /// <summary>钢桥横向桥面的上侧护栏。</summary>
        [CloneSource("road")]
        public static TopTileType SteelBridgeHorizontalTop { get; private set; }
        /// <summary>钢桥纵向桥面的左侧护栏。</summary>
        [CloneSource("road")]
        public static TopTileType SteelBridgeVerticalLeft { get; private set; }
        /// <summary>钢桥纵向桥面的右侧护栏。</summary>
        [CloneSource("road")]
        public static TopTileType SteelBridgeVerticalRight { get; private set; }

        /// <summary>铺在三级主路和四级支路上的砖石。</summary>
        [CloneSource("road")]
        public static TopTileType BrickRoad { get; private set; }

        /// <summary>与石板车道共用贴图和速度的加宽路面。</summary>
        [CloneSource("road")]
        public static TopTileType BrickRoadShoulder { get; private set; }

        /// <summary>高级建筑使用的整块水泥地面。</summary>
        [CloneSource("road")]
        public static TopTileType ConcreteGround { get; private set; }

        /// <summary>柏油路两侧的无标线路面。</summary>
        [CloneSource("road")]
        public static TopTileType AsphaltRoad { get; private set; }

        /// <summary>横向柏油路的中心格。</summary>
        [CloneSource("road")]
        public static TopTileType AsphaltRoadHorizontal { get; private set; }

        /// <summary>纵向柏油路的中心格。</summary>
        [CloneSource("road")]
        public static TopTileType AsphaltRoadVertical { get; private set; }

        /// <summary>路口内的中心格，外观与路肩相同，读档后仍能识别路线。</summary>
        [CloneSource("road")]
        public static TopTileType AsphaltRoadJunction { get; private set; }

        [CloneSource("wall_light")]
        public static TopTileType EasternHumanWall { get; private set; }

        // ---- Biome ground tiles (high/low). Cloned from grass so rank_type and tile
        // behavior carry over; biome_id is repointed to the matching BiomeAsset in OnInit.
        // AssetId forces the top-tile id to match the tiles/<id> sprite folder exactly.
        [CloneSource("grass_high"), AssetId("Bamboo_high")]     public static TopTileType BambooHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Bamboo_low")]      public static TopTileType BambooLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Candle_high")]     public static TopTileType CandleHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Candle_low")]      public static TopTileType CandleLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Cemetery_high")]   public static TopTileType CemeteryHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Cemetery_low")]    public static TopTileType CemeteryLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Coral_high")]      public static TopTileType CoralHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Coral_low")]       public static TopTileType CoralLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Dark_high")]       public static TopTileType DarkHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Dark_low")]        public static TopTileType DarkLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Fern_high")]       public static TopTileType FernHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Fern_low")]        public static TopTileType FernLow { get; private set; }
        [CloneSource("grass_high"), AssetId("FleshBlood_high")] public static TopTileType FleshBloodHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("FleshBlood_low")]  public static TopTileType FleshBloodLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Knowledge_high")]  public static TopTileType KnowledgeHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Knowledge_low")]   public static TopTileType KnowledgeLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Oak_high")]        public static TopTileType OakHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Oak_low")]         public static TopTileType OakLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Rice_high")]       public static TopTileType RiceHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Rice_low")]        public static TopTileType RiceLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Titans_high")]     public static TopTileType TitansHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Titans_low")]      public static TopTileType TitansLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Nurgle_high")]     public static TopTileType NurgleHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Nurgle_low")]      public static TopTileType NurgleLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Khorne_high")]     public static TopTileType KhorneHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Khorne_low")]      public static TopTileType KhorneLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Tzeentch_high")]   public static TopTileType TzeentchHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Tzeentch_low")]    public static TopTileType TzeentchLow { get; private set; }
        [CloneSource("grass_high"), AssetId("Slaanesh_high")]   public static TopTileType SlaaneshHigh { get; private set; }
        [CloneSource("grass_low"),  AssetId("Slaanesh_low")]    public static TopTileType SlaaneshLow { get; private set; }

        protected override void OnInit()
        {
            // Load all biome sprites (icons + tiles + drops) from disk into SpriteTextureLoader
            // before PostInit calls getSpriteList for the tiles below.
            TileTypeBase.last_z = Math.Max(TileTypeBase.last_z, (int)TileZIndexes.grey_goo + 1);

            TrainTrack.walk_multiplier = 1f;
            TrainTrack.setDrawLayer(TileZIndexes.nothing);

            RoadTravelSpeed.Register(TopTileLibrary.road, RoadTravelSpeed.Dirt);
            foreach (var (grade, speed, color) in new[] {
                (BridgeGrade.Wood, RoadTravelSpeed.Dirt, "#B58650"),
                (BridgeGrade.Stone, RoadTravelSpeed.Brick, "#918474"),
                (BridgeGrade.Steel, RoadTravelSpeed.Asphalt, "#3A3736") })
            foreach (bool horizontal in new[] { true, false })
            {
                foreach (var bridge in RoadBridge.AllDecks(grade, horizontal))
                {
                    RoadTravelSpeed.RegisterBridge(bridge, speed);
                    bridge.color_hex = color;
                    bridge.can_build_on = false;
                    bridge.can_be_set_on_fire = false;
                    bridge.setDrawLayer(TileZIndexes.road);
                }
            }
            foreach (var brick in new[] { BrickRoad, BrickRoadShoulder })
            {
                RoadTravelSpeed.Register(brick, RoadTravelSpeed.Brick);
                brick.color_hex = "#918474";
                brick.setDrawLayer(TileZIndexes.road);
            }
            ConcreteGround.road = false;
            ConcreteGround.walk_multiplier = 1f;
            ConcreteGround.can_be_set_on_fire = false;
            ConcreteGround.color_hex = "#A6A8A4";
            ConcreteGround.setDrawLayer(TileZIndexes.road);
            foreach (var asphalt in new[] { AsphaltRoad, AsphaltRoadHorizontal, AsphaltRoadVertical, AsphaltRoadJunction })
            {
                RoadTravelSpeed.Register(asphalt, RoadTravelSpeed.Asphalt);
                asphalt.color_hex = "#3A3736";
                asphalt.setDrawLayer(TileZIndexes.road);
            }

            EasternHumanWall.color_hex = "#A1B1A2";
            EasternHumanWall.edge_color_hex = "#787F87";
            EasternHumanWall.setDrawLayer(TileZIndexes.wall_light);

            ConfigureBiomeTiles("biome_bamboo", BambooLow, BambooHigh);
            ConfigureBiomeTiles("biome_candle", CandleLow, CandleHigh);
            ConfigureBiomeTiles("biome_cemetery", CemeteryLow, CemeteryHigh);
            ConfigureBiomeTiles("biome_coral", CoralLow, CoralHigh);
            ConfigureBiomeTiles("biome_dark", DarkLow, DarkHigh);
            ConfigureBiomeTiles("biome_fern", FernLow, FernHigh);
            ConfigureBiomeTiles("biome_fleshblood", FleshBloodLow, FleshBloodHigh);
            ConfigureBiomeTiles("biome_knowledge", KnowledgeLow, KnowledgeHigh);
            ConfigureBiomeTiles("biome_oak", OakLow, OakHigh);
            ConfigureBiomeTiles("biome_rice", RiceLow, RiceHigh);
            ConfigureBiomeTiles("biome_titans", TitansLow, TitansHigh);
            ConfigureBiomeTiles("biome_nurgle", NurgleLow, NurgleHigh);
            ConfigureBiomeTiles("biome_khorne", KhorneLow, KhorneHigh);
            ConfigureBiomeTiles("biome_tzeentch", TzeentchLow, TzeentchHigh);
            ConfigureBiomeTiles("biome_slaanesh", SlaaneshLow, SlaaneshHigh);
            CoralLow.liquid = false;

            // 纳垢群系：腐烂之地免疫酸蚀（wasteland 顶地块不会被酸雨/酸液降解，见 MapAction.checkAcidTerraform）
            NurgleHigh.wasteland = true;
            NurgleLow.wasteland = true;

            // 恐虐/奸奇群系：地狱火与魔焰之地不可燃烧
            //（burnable=false 时普通火无法点燃；即使被火雨等强制点燃也不掉血、不烧毁，仅短暂特效）
            KhorneHigh.can_be_set_on_fire = false;
            KhorneHigh.burnable = false;
            KhorneHigh.can_be_set_on_fire_by_burning_feet = false;
            KhorneLow.can_be_set_on_fire = false;
            KhorneLow.burnable = false;
            KhorneLow.can_be_set_on_fire_by_burning_feet = false;
            TzeentchHigh.can_be_set_on_fire = false;
            TzeentchHigh.burnable = false;
            TzeentchHigh.can_be_set_on_fire_by_burning_feet = false;
            TzeentchLow.can_be_set_on_fire = false;
            TzeentchLow.burnable = false;
            TzeentchLow.can_be_set_on_fire_by_burning_feet = false;

            // 四神群系地皮标记为 creep 地块：BuildingCreepWorker 踩到本群系 creep 地块时会
            // 走向外扩而不是原地重复转化（与原版 tumor_low/tumor_high 一致，见 BuildingCreepWorker.canPlaceWorkerOn）
            NurgleLow.creep = true;
            NurgleHigh.creep = true;
            KhorneLow.creep = true;
            KhorneHigh.creep = true;
            TzeentchLow.creep = true;
            TzeentchHigh.creep = true;
            SlaaneshLow.creep = true;
            SlaaneshHigh.creep = true;


            BuildRuntimeTileAtlas();
        }

        /// <summary>模组群系使用原版草地的对应层，高地盖过低地，群系地皮盖过裸土。</summary>
        /// <param name="biomeId">这两种地皮所属的群系。</param>
        /// <param name="low">低地地皮。</param>
        /// <param name="high">高地地皮。</param>
        private static void ConfigureBiomeTiles(string biomeId, TopTileType low, TopTileType high)
        {
            low.biome_id = high.biome_id = biomeId;
            low.color_hex = high.color_hex = null;
            low.setDrawLayer(TileZIndexes.grass_low);
            high.setDrawLayer(TileZIndexes.grass_high);
        }

        /// <summary>石板路肩沿用石板贴图，柏油路按朝向取用对应贴图。</summary>
        /// <param name="asset">已登记的地表。</param>
        private static Sprite[] GetTileSprites(TopTileType asset)
        {
            if (asset == BrickRoadShoulder) asset = BrickRoad;
            string frame = asset == AsphaltRoadHorizontal ? "0000" : asset == AsphaltRoadVertical ? "0001" :
                asset == AsphaltRoad || asset == AsphaltRoadJunction ? "0010" : null;
            if (frame != null)
                return new[] { _runtimeTileSpritesByAssetId[AsphaltRoad.id].Single(sprite => sprite.name == frame) };
            return _runtimeTileSpritesByAssetId.TryGetValue(asset.id, out var sprites) ? sprites : null;
        }

        protected override void PostInit(TopTileType asset)
        {
            base.PostInit(asset);
            HashSet<BiomeTag> biome_tags = asset.biome_tags;
            asset.has_biome_tags = biome_tags != null && biome_tags.Count > 0;
            if (asset.color_hex != null)
            {
                asset.color = Toolbox.makeColor(asset.color_hex);
            }
            if (asset.edge_color_hex != null)
            {
                asset.edge_color = Toolbox.makeColor(asset.edge_color_hex);
            }
            if (!string.IsNullOrEmpty(asset.biome_id))
            {
                asset.biome_asset = AssetManager.biome_library.get(asset.biome_id);
            }
            Sprite[] tSpritesArr = GetTileSprites(asset);
            if (tSpritesArr?.Length > 0)
            {
                asset.sprites = new TileSprites();
                foreach (Sprite tSprite in tSpritesArr)
                {
                    if (asset == TrainTrack && tSprite.name.StartsWith("crossing_", StringComparison.Ordinal))
                    {
                        CrossingSprites.addVariation(tSprite, "TrainTrack_" + tSprite.name);
                        continue;
                    }
                    asset.sprites.addVariation(tSprite, asset == TrainTrack ? "TrainTrack_" + tSprite.name : asset.id);
                }

                // color_hex 未配置时，用第一张地块贴图的平均颜色作为地块 color
                if (string.IsNullOrEmpty(asset.color_hex))
                {
                    asset.color = ColorUtils.GetAverageColor(tSpritesArr[0]);
                }
            }
            World.world.tilemap.createTileMapFor(asset);
        }

        private static void BuildRuntimeTileAtlas()
        {
            _runtimeTileSpritesByAssetId = new Dictionary<string, Sprite[]>(StringComparer.OrdinalIgnoreCase);
            string tilesRoot = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "GameResources", "tiles");
            if (!Directory.Exists(tilesRoot)) return;

            List<TileSpriteSource> sources = LoadTileSpriteSources(tilesRoot);
            AddWonderTiles(sources);

            int maxWidth = sources.Max(source => source.Width);
            int maxHeight = sources.Max(source => source.Height);
            int cellWidth = maxWidth + RuntimeAtlasPadding * 2;
            int cellHeight = maxHeight + RuntimeAtlasPadding * 2;
            int columns = Mathf.CeilToInt(Mathf.Sqrt(sources.Count));
            int rows = Mathf.CeilToInt((float)sources.Count / columns);
            int atlasWidth = Mathf.NextPowerOfTwo(columns * cellWidth);
            int atlasHeight = Mathf.NextPowerOfTwo(rows * cellHeight);
            Color32[] atlasPixels = new Color32[atlasWidth * atlasHeight];

            Texture2D atlasTexture = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, true)
            {
                name = "Cultiway_TileRuntimeAtlas",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 10
            };

            Dictionary<string, List<Sprite>> spritesByAssetId =
                new Dictionary<string, List<Sprite>>(StringComparer.OrdinalIgnoreCase);

            // 原版道路的锚点略高于中心。相同画布的桥和铺装沿用它，避免桥头上下错一像素。
            Sprite road = SpriteTextureLoader.getSpriteList("tiles/road").First();
            Vector2 roadPivot = new(road.pivot.x / road.rect.width, road.pivot.y / road.rect.height);
            for (int i = 0; i < sources.Count; i++)
            {
                TileSpriteSource source = sources[i];
                bool alignRoad = source.Width == road.rect.width && source.Height == road.rect.height &&
                    (source.AssetId == BridgeHorizontal.id || source.AssetId == BridgeVertical.id ||
                     source.AssetId == StoneBridgeHorizontal.id || source.AssetId == StoneBridgeVertical.id ||
                     source.AssetId == SteelBridgeHorizontal.id || source.AssetId == SteelBridgeVertical.id ||
                     source.AssetId == StoneBridgeHorizontalBottom.id || source.AssetId == StoneBridgeHorizontalTop.id ||
                     source.AssetId == StoneBridgeVerticalLeft.id || source.AssetId == StoneBridgeVerticalRight.id ||
                     source.AssetId == SteelBridgeHorizontalBottom.id || source.AssetId == SteelBridgeHorizontalTop.id ||
                     source.AssetId == SteelBridgeVerticalLeft.id || source.AssetId == SteelBridgeVerticalRight.id ||
                     source.AssetId == BrickRoad.id || source.AssetId == AsphaltRoad.id);
                int cellX = i % columns;
                int cellY = i / columns;
                int atlasX = cellX * cellWidth;
                int atlasY = cellY * cellHeight;
                int spriteX = atlasX + RuntimeAtlasPadding;
                int spriteY = atlasY + RuntimeAtlasPadding;

                CopySpriteToAtlas(source, atlasPixels, atlasWidth, spriteX, spriteY);

                Sprite sprite = Sprite.Create(
                    atlasTexture,
                    new Rect(spriteX, spriteY, source.Width, source.Height),
                    alignRoad ? roadPivot : new Vector2(0.5f, 0.5f),
                    source.AssetId == TrainTrack.id ? source.Width / TileCellWidth : 1f,
                    (uint)RuntimeAtlasPadding,
                    SpriteMeshType.FullRect,
                    Vector4.zero);
                sprite.name = source.Name;

                if (!spritesByAssetId.TryGetValue(source.AssetId, out List<Sprite> list))
                {
                    list = new List<Sprite>();
                    spritesByAssetId[source.AssetId] = list;
                }
                list.Add(sprite);
            }

            atlasTexture.SetPixels32(atlasPixels);
            atlasTexture.Apply(updateMipmaps: true, makeNoLongerReadable: false);

            foreach (KeyValuePair<string, List<Sprite>> pair in spritesByAssetId)
            {
                _runtimeTileSpritesByAssetId[pair.Key] = pair.Value.ToArray();
            }

            ModClass.LogInfo($"[TopTileTypes] Loaded {sources.Count} tile sprites into runtime atlas {atlasWidth}x{atlasHeight}");
        }

        private static List<TileSpriteSource> LoadTileSpriteSources(string tilesRoot)
        {
            List<TileSpriteSource> sources = new List<TileSpriteSource>();
            foreach (string directory in Directory.GetDirectories(tilesRoot).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
            {
                string assetId = Path.GetFileName(directory);
                bool track = assetId == TrainTrack.id;
                string[] files = Directory.GetFiles(directory, "*.png")
                    .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                foreach (string file in files)
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (track && (name.Length != 4 || name.Any(c => c is not ('0' or '1')))) continue;
                    Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, true)
                    {
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp
                    };
                    if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(file)))
                    {
                        UnityEngine.Object.Destroy(texture);
                        continue;
                    }

                    var source = new TileSpriteSource
                    {
                        AssetId = assetId,
                        Name = name,
                        Width = texture.width,
                        Height = texture.height,
                        Pixels = texture.GetPixels32()
                    };
                    UnityEngine.Object.Destroy(texture);
                    if (track)
                    {
                        if (source.Width != 8 || source.Height != 8) continue;
                        FitTrackToCell(source);
                    }
                    sources.Add(source);
                }
            }

            sources.Add(CrossingTile(false));
            sources.Add(CrossingTile(true));
            return sources;
        }

        /// <summary>在图集里绘制木板道口。钢轨中心与原六像素直轨对齐，两侧刷黄黑警示条。</summary>
        /// <param name="horizontal">钢轨是否横向通过。</param>
        private static TileSpriteSource CrossingTile(bool horizontal)
        {
            const int size = 12;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int rgb = x switch
                {
                    2 or 8 => 0xd4d5cc,
                    3 or 9 => 0x949894,
                    4 or 7 => 0x563f33,
                    0 or 11 when y is < 3 or > 8 => y % 2 == 0 ? 0xffcc56 : 0x49382b,
                    _ => y % 3 == 0 ? 0x79523c : y % 3 == 1 ? 0xb68c62 : 0xd5ae7a
                };
                int index = horizontal ? x * size + y : y * size + x;
                pixels[index] = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            }
            return new TileSpriteSource
            {
                AssetId = TrainTrack.id, Name = horizontal ? "crossing_horizontal" : "crossing_vertical",
                Width = size, Height = size, Pixels = pixels
            };
        }

        /// <summary>去掉八像素轨道的外边，将向下的钢轨延伸到底边，和下一格接齐。</summary>
        /// <param name="source">从轨道贴图读到的像素。</param>
        private static void FitTrackToCell(TileSpriteSource source)
        {
            const int size = 6;
            var pixels = new Color32[size * size];
            bool connectsDown = source.Name[1] == '1';
            for (int y = 0; y < size; y++)
            {
                // 像素从底部开始排列。向下接轨时，用上一行钢轨替代底座阴影。
                int sourceY = y == 0 && connectsDown ? 2 : y + 1;
                Array.Copy(source.Pixels, sourceY * source.Width + 1, pixels, y * size, size);
            }
            if (source.Name[0] == '1')
            {
                // 弯道上方那格也是轨道，补齐接缝两侧的底座，避免透明角漏出地图底色。
                int top = (size - 1) * size;
                Color32 bed = pixels[top + 2];
                if (pixels[top].a == 0) pixels[top] = bed;
                if (pixels[top + size - 1].a == 0) pixels[top + size - 1] = bed;
            }
            source.Width = source.Height = size;
            source.Pixels = pixels;
        }

        private static void CopySpriteToAtlas(TileSpriteSource source, Color32[] atlasPixels, int atlasWidth, int spriteX, int spriteY)
        {
            for (int y = -RuntimeAtlasPadding; y < source.Height + RuntimeAtlasPadding; y++)
            {
                int sourceY = Mathf.Clamp(y, 0, source.Height - 1);
                int targetY = spriteY + y;
                for (int x = -RuntimeAtlasPadding; x < source.Width + RuntimeAtlasPadding; x++)
                {
                    int sourceX = Mathf.Clamp(x, 0, source.Width - 1);
                    int targetX = spriteX + x;
                    atlasPixels[targetY * atlasWidth + targetX] = source.Pixels[sourceY * source.Width + sourceX];
                }
            }
        }

        private sealed class TileSpriteSource
        {
            public string AssetId;
            public string Name;
            public int Width;
            public int Height;
            public Color32[] Pixels;
        }

    }
}
