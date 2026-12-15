using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Behaviours;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json.Linq;
using Library = Cultiway.Content.Libraries.Manager;

namespace Cultiway.Content.Testing;

/// <summary>仅用于实验副本的场景。记录名字与真实人物编号，跨档只用稳定编号重新解析。</summary>
public sealed class ExperimentScene
{
    /// <summary>准备后写入报告，用来跟踪多人和重新载入。</summary>
    public readonly Dictionary<string, long> People = new();
    private readonly Dictionary<string, Entity[]> materials = new();
    private readonly Dictionary<string, string> recipes = new();
    /// <summary>人工准备或指定执行的事实，与自然产出分开。</summary>
    public readonly List<object> Actions = new();

    /// <summary>通过名字或现存编号查人，失效时拒绝继续使用旧引用。</summary>
    public Actor Resolve(string name)
    {
        if (name == null || !People.TryGetValue(name, out var id) && !long.TryParse(name, out id))
            throw new ArgumentException($"未指定人物 {name}");
        var actor = World.world.units.get(id);
        if (actor == null || !actor.isAlive()) throw new InvalidOperationException($"人物已离场 {id}");
        return actor;
    }

    /// <summary>批量预备角色。可使用现有城市，或在允许建城的空地建立新城。</summary>
    public void Populate(JArray groups)
    {
        if (groups == null) return;
        foreach (JObject group in groups)
        {
            int count = (int?)group["count"] ?? 1;
            if (count < 1 || count > 10000) throw new ArgumentException("人数超出试验范围");
            string name = (string)group["name"] ?? "试炼者";
            string cityRef = (string)group["city"];
            City city = cityRef switch
            {
                null or "new" => null,
                "existing" => World.world.cities.list.First(c => c.zones.Count > 0),
                _ => Resolve(cityRef).city ?? throw new ArgumentException("目标人物无城市")
            };
            WorldTile tile = group["x"] == null && city != null ? city.zones.First().centerTile :
                Tile((int?)group["x"] ?? MapBox.width / 2, (int?)group["y"] ?? MapBox.height / 2);
            for (int i = 0; i < count; i++)
            {
                string alias = count == 1 ? name : name + (i + 1);
                if (People.ContainsKey(alias)) throw new ArgumentException($"重名人物 {alias}");
                Actor actor = World.world.units.createNewUnit((string)group["species"] ?? "human", tile,
                    pAdultAge:true, pSpawnWithItems:false);
                if (actor == null) throw new InvalidOperationException("生成失败 " + alias);
                People.Add(alias, actor.id);
                actor.setName(alias);
                if (cityRef == "new" && city == null)
                {
                    actor.joinLanguage(World.world.languages.newLanguage(actor, true));
                    actor.setCulture(World.world.cultures.newCulture(actor, true));
                    World.world.kingdoms.makeNewCivKingdom(actor);
                    city = World.world.cities.buildNewCity(actor, tile.zone);
                    if (city == null) throw new InvalidOperationException("建城失败");
                    city.recalculateNeighbourZones();
                }
                if (city != null)
                {
                    actor.joinCity(city);
                    if (actor.city != city) throw new InvalidOperationException("入城失败");
                }
                if (group["traits"] is JArray traits)
                    foreach (string trait in traits) actor.addTrait(trait);
                actor.updateStats();
                var owner = actor.GetExtend();
                if (group["realm"] != null) PrepareRealm(owner, group);
                if ((bool?)group["book"] == true)
                {
                    var book = CultibookRuleComposer.CreateDraft(owner);
                    Library.CultibookLibrary.AddDynamic(book);
                    owner.SetMainCultibook(book);
                    owner.AddMainCultibookMastery(100);
                    owner.Master(book, 100);
                }
                if (group["spells"] is JArray spells)
                    foreach (string id in spells)
                        if (!LearnedSpellV4Abilities.TryLearn(owner, id)) throw new InvalidOperationException("无法学习 " + id);
                Actions.Add(new { action = "spawn", alias, actor.id, city = actor.city?.id });
            }
        }
    }

    /// <summary>通过正式授予路径生成各境界成果，包括功力与法术来源。</summary>
    private static void PrepareRealm(ActorExtend owner, JObject row)
    {
        if (row["root"] is JArray root)
        {
            var weights = root.ToObject<float[]>();
            if (weights.Length != 8 || weights.Any(v => v < 0 || float.IsNaN(v) || float.IsInfinity(v)) || weights.Sum() <= 0)
                throw new ArgumentException("灵根需要八项非负权重");
            var elementRoot = new ElementRoot(weights);
            if (owner.HasElementRoot()) owner.GetComponent<ElementRoot>() = elementRoot;
            else owner.AddComponent(elementRoot);
        }
        else if (!owner.HasElementRoot()) owner.AddComponent(ElementRoot.Roll());
        if (!owner.HasCultisys<Xian>()) owner.NewCultisys(Cultisyses.Xian);
        int level = (int)row["realm"];
        if (level < 0 || level > Cultisyses.Xian.GetHighestGrantableRealm(0))
            throw new ArgumentException("境界超出正式授予范围");
        if (level > 0) Cultisyses.Xian.GrantToRealm(owner, level);
        if (owner.GetCultisys<Xian>().CurrLevel != level) throw new InvalidOperationException("无法授予目标境界 " + level);
        int steps = (int?)row["minor"] ?? 0;
        if (steps < 0 || steps > 100) throw new ArgumentException("小阶段数量无效");
        for (int i = 0; i < steps; i++)
        {
            var result = Cultisyses.Xian.GrantNextMinor(owner);
            if (result.Code != Core.Progression.ProgressionResultCode.MinorAdvanced)
                throw new InvalidOperationException("小阶段授予失败 " + result.Reason);
        }
        owner.MarkCultiwayStatsDirty();
        owner.Base.setStatsDirty();
        owner.Base.updateStats();
        if ((bool?)row["full"] == true)
            CultivationSettlementService.GainWakan(owner, owner.Base.stats[BaseStatses.MaxWakan.id]);
    }

    private static WorldTile Tile(int x, int y)
    {
        if (x < 0 || y < 0 || x >= MapBox.width || y >= MapBox.height) throw new ArgumentException("地块越界");
        return World.world.GetTileSimple(x, y);
    }

    /// <summary>可选地形准备。只修改声明的矩形区域，不占用其他城市的建筑。</summary>
    public static void Landscape(JArray areas)
    {
        if (areas == null) return;
        foreach (JObject area in areas)
        {
            int[] box = area["area"].ToObject<int[]>();
            if (box.Length != 4 || box[0] > box[2] || box[1] > box[3]) throw new ArgumentException("地块区间无效");
            Tile(box[0], box[1]);
            Tile(box[2], box[3]);
            for (int x = box[0]; x <= box[2]; x++)
            for (int y = box[1]; y <= box[3]; y++)
            {
                var tile = Tile(x, y);
                if ((bool?)area["grass"] == true && tile.zone.city == null)
                {
                    tile.building?.removeBuildingFinal();
                    tile.setTileTypes(TileLibrary.soil_low, TopTileLibrary.grass_low);
                }
                if (area["clean"] != null) WorldWakanService.SetClean(tile.tile_id, (float)area["clean"]);
                if (area["dirty"] != null) WorldWakanService.SetDirty(tile.tile_id, (float)area["dirty"]);
                if ((bool?)area["fire"] == true) tile.setFireData(true);
            }
        }
    }

    /// <summary>按正式关系和生产入口请求操作。预期拒绝的用例也核实实际返回值。</summary>
    public void Execute(JArray commands)
    {
        if (commands == null) return;
        foreach (JObject row in commands)
        {
            string op = (string)row["action"];
            var owner = Resolve((string)row["actor"]).GetExtend();
            string key = (string)row["batch"] ?? op;
            bool success;
            switch (op)
            {
                case "recruit":
                    var student = Resolve((string)row["target"]).GetExtend();
                    int attempts = (int?)row["tries"] ?? 1;
                    if (attempts is < 1 or > 50) throw new ArgumentException("收徒次数无效");
                    success = false;
                    for (int i = 0; i < attempts && !success; i++) success = owner.TryRecruit(student);
                    break;
                case "found":
                    success = WorldboxGame.I.Sects.BuildSect(owner.Base) != null;
                    break;
                case "join":
                    success = WorldboxGame.I.Sects.JoinSect(Resolve((string)row["target"]).GetExtend().sect, owner.Base);
                    break;
                case "stock":
                    var stock = ((JArray)row["shapes"]).Select(id => Give(owner, (string)id, (int?)row["level"] ?? 5)).ToArray();
                    materials.Add(key, stock);
                    if ((bool?)row["formula"] == true)
                    {
                        var recipe = Library.ElixirLibrary.NewElixir(stock);
                        owner.Master(recipe, 1);
                        recipes.Add(key, recipe.id);
                    }
                    success = true;
                    break;
                case "process":
                    success = MaterialWorkshop.TryProcess(owner.Base, materials[key].Single(), (string)row["form"], out var processed);
                    if (success) materials[key] = new[] { processed };
                    break;
                case "discover":
                    success = ElixirDiscoveryService.TryDiscover(owner.Base, materials[key], out _, out _);
                    break;
                case "talisman":
                    success = new BehCraftTalisman().execute(owner.Base) == ai.behaviours.BehResult.Continue;
                    break;
                case "alchemy":
                case "refine":
                    success = Produce(owner, key, op == "alchemy");
                    break;
                case "advance":
                    var result = Cultisyses.Xian.TryAdvanceNaturally(owner);
                    success = result.Code is Core.Progression.ProgressionResultCode.MinorAdvanced or
                        Core.Progression.ProgressionResultCode.MajorAdvanced or Core.Progression.ProgressionResultCode.ChallengeStarted;
                    break;
                case "spell":
                    success = LearnedSpellV4Abilities.TryLearn(owner, (string)row["id"]);
                    break;
                default: throw new ArgumentException("未知准备操作 " + op);
            }
            Actions.Add(new { action = op, actor = owner.Base.id, success });
            if (success != ((bool?)row["expect"] ?? true)) throw new InvalidOperationException($"{op} 实际结果 {success}");
        }
    }

    private static Entity Give(ActorExtend owner, string name, int quality)
    {
        ItemShapeAsset shape = ModClass.L.ItemShapeLibrary.get(name.Contains(".") ? name : "Cultiway.ItemShape." + name);
        if (shape == null) throw new ArgumentException("未登记的原料 " + name);
        var lot = MaterialFacts.Harvest(shape, owner.Base.asset.id, null);
        var item = SpecialItemUtils.StartBuild(shape, World.world.getCurWorldTime(), owner.Base.getName(), 1000000, owner.Base.asset.id)
            .AddComponent(new EntityName(name)).AddComponent(ItemLevel.FromValue(quality)).AddComponent(lot).AddTag<TagIngredient>().Build();
        owner.AddSpecialItem(item);
        return item;
    }

    /// <summary>定向测试逐步执行原行为，跳过行为间等待。检验实际耗料、成品组件和接收仓。</summary>
    private bool Produce(ActorExtend owner, string batch, bool alchemy)
    {
        var actor = owner.Base;
        if (actor.city == null || !materials.TryGetValue(batch, out var items) ||
            items.Any(e => e.IsNull) || alchemy && !recipes.ContainsKey(batch) || CraftSessionService.HasActiveCraft(actor))
            return false;
        actor.setTask(alchemy ? ActorTasks.CraftElixir.id : ActorTasks.CraftArtifact.id, pForceAction:true);
        Entity product;
        bool accepted = alchemy ? CraftSessionService.TryBeginElixir(actor, recipes[batch], 0, out product, out _)
            : CraftSessionService.TryBeginArtifact(actor, items, 0, out product, out _);
        if (!accepted) return false;
        var locked = product.GetRelations<CraftOccupyingRelation>();
        var ingredients = new Entity[locked.Length];
        for (int i = 0; i < locked.Length; i++) ingredients[i] = locked[i].item;
        var brew = new BehCraftElixir();
        var forge = new BehCraftArtifact();
        for (int i = 0; i <= ingredients.Length && !product.IsNull && product.HasComponent<CraftSession>(); i++)
        {
            if (alchemy) brew.execute(actor);
            else forge.execute(actor);
        }
        if (product.IsNull || ingredients.Length == 0 || ingredients.Any(e => !e.IsNull)) return false;
        bool received = alchemy ? product.HasComponent<Elixir>() && actor.city.GetExtend().GetItems().Contains(product)
            : product.HasComponent<Artifact>() && owner.GetItems().Contains(product);
        Actions.Add(new { batch, product = product.Pid, consumed = ingredients.Length, received });
        return received;
    }
}
