using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Crafting;
using Cultiway.Content.Semantics;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.CreatureCompositions.Components;
using Cultiway.Content.CreatureCompositions.Events;
using Cultiway.Content.Events;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Components;
using Cultiway.Core.Progression;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Cultiway.Content.Artifacts.Baibao;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>当前地图与所属洞天共用存档。每个空间按当地时间各自退场。</summary>
    public List<Sign> Signs = new();
    public long SignSequence;
    public Dictionary<long, Lineage> Lineages = new();
    public long SignMonth = -1;

    /// <summary>只为实际存在的宗门保存一个底稿和连续的兴衰观测。</summary>
    internal sealed class Lineage
    {
        public int Peak, Trend, Stable, State, Seed, Home = -1;
        public ArtifactAppearance? Emblem;
        /// <summary>实际收过供养或接获证词的宗门才建立。</summary>
        public School Practice;
    }

    private static void RegisterSigns()
    {
        ProgressionLifecycle.RegisterCommitted(Risen);
        ProductionLifecycle.RegisterCompleted(Created);
        CreaturePhenotypeEvents.RegisterExpressed(Expressed);
        Sect.Changed += (sect, actor, phase) => SectChanged(sect, actor, phase switch
        {
            Sect.Transition.Founded => Change.Found,
            Sect.Transition.Succeeded => Change.Inherit,
            _ => Change.Fall
        });
    }

    private static void Risen(ProgressionCommittedEvent change)
    {
        if (change.Actor?.Base == null || change.Kind != ProgressionKind.Major || change.Mode != ProgressionMode.Natural ||
            change.ToLevel <= change.FromLevel || change.Actor.Base.asset == Actors.Plant) return;
        var actor = change.Actor;
        int style = change.Cultisys == Cultisyses.Magic ? 1 : change.Cultisys == Cultisyses.Knight ? 2 : change.Cultisys == Cultisyses.Yao ? 3 : 0;
        Icon form = style == 1 ? Icon.Seal : style == 2 ? Icon.Portrait : style == 3 ? Icon.Portrait :
            change.ToLevel >= 3 ? Icon.Portrait : change.ToLevel == 2 ? Icon.Pearl : Icon.Flower;
        int tier = style == 2 ? 1 + change.ToLevel / 2 : change.ToLevel;
        var sign = Current.Witness(actor, Change.Rise, form, tier, style, default, change.Cultisys.id, change.ToLevel);
        if (sign != null) sign.Settlement = CrossingPlan.Select(actor, sign.Source.Path);
    }

    private static void Created(ProductionCompletedEvent completion)
    {
        var product = completion.Product;
        if (product.IsNull || completion.FinalLevel.Stage < 1 || completion.OutputCount <= 0) return;
        var form = product.HasComponent<ArtifactAppearance>() ? Icon.Relic :
            product.HasComponent<Elixir>() ? Icon.Pearl : Icon.Seal;
        Current.Witness(completion.Producer, Change.Create, form, completion.FinalLevel.Stage, 0, product);
    }

    private static void Expressed(CreaturePhenotypeExpressedEvent change)
    {
        if (change.Actor == null || change.FirstExpression || !change.MorphChanged || !change.Actor.HasCultisys<Yao>()) return;
        Current.Awakening(change.Actor, true);
    }

    internal void Awakening(ActorExtend owner, bool changed = false) =>
        Witness(owner, changed ? Change.Transform : Change.Awaken, Icon.Portrait,
            changed ? 3 : 2, 3, default);

    /// <summary>位置以活动实体而非停放在入口的原身为准。</summary>
    private static bool Locate(Actor actor, Origin source, out double now)
    {
        now = World.world.getCurWorldTime();
        var manager = ModClass.I.SubWorldManager;
        if (manager != null && manager.TryGetVisitor(actor.id, out long id, out long local))
        {
            foreach (var space in manager.Worlds)
                if (space.InstanceId == id && space.TryGetActor(local, out var body))
                {
                    var p = body.GetComponent<Position>().v2;
                    source.Space = id; source.X = p.x; source.Y = p.y;
                    now = space.Clock.LocalTime;
                    return true;
                }
            return false;
        }
        if (actor.current_tile == null) return false;
        source.X = actor.current_position.x; source.Y = actor.current_position.y;
        return true;
    }

    /// <summary>捕获成品和佩器已经提交的部件，不能把实体或装备槽带进存档。</summary>
    private static ArtifactAppearance? Equipment(ActorExtend owner, Entity product)
    {
        if (!product.IsNull && product.TryGetComponent(out ArtifactAppearance made)) return made;
        if (owner != null && owner.HasEquippedArtifacts())
            foreach (Entity item in owner.GetEquippedArtifacts())
                if (!item.IsNull && item.TryGetComponent(out ArtifactAppearance worn)) return worn;
        return null;
    }

    private static ArtifactAppearance? Freeze(ArtifactAppearance? item) => item.HasValue
        ? ArtifactBlueprintData.Clone(item.Value) : null;

    internal Sign Witness(ActorExtend owner, Change reason, Icon form, int rank, int style, Entity product) =>
        Witness(owner, reason, form, rank, style, product, null, 0);

    private Sign Witness(ActorExtend owner, Change reason, Icon form, int rank, int style, Entity product,
        string system, int level)
    {
        var actor = owner?.Base;
        if (actor?.data == null || !actor.isAlive() || !Config.game_loaded || SmoothLoader.isLoading()) return null;
        var src = new Origin
        {
            Owner = actor.id,
            SystemId = system, Level = level,
            Path = system == Cultisyses.Xian.id ? ImmortalPractice.Select(owner) : PracticeLine.None,
            Form = form,
            Reason = reason,
            Rank = Math.Clamp(rank, 1, 5),
            Style = style,
            Element = Element(owner),
            Cause = product.IsNull ? 0 : product.Id
        };
        if (!Locate(actor, src, out double now) || !Available(src, now)) return null;
        src.Name = actor.getName();
        src.Identity = actor.asset.id;
        if (reason != Change.Create || form == Icon.Relic) src.Item = Freeze(Equipment(owner, product));
        if (src.Item.HasValue) src.Count = src.Item.Value.parts?.Length ?? 0;
        else if (form == Icon.Relic) src.Form = Icon.Seal;
        if (form == Icon.Portrait) src.Face = PortraitRecord.Capture(actor, actor.asset.id, !owner.HasCultisys<Xian>());
        if (!product.IsNull && product.TryGetComponent(out InscribedDevice disc) && !disc.Mobile && disc.Nodes?.Length > 0)
        {
            src.Nodes = disc.Nodes.ToArray();
            src.Materials = disc.Parts.ToArray();
            src.Materials[0] = disc.Conductor(0);
            src.Ink = disc.Material; src.Folded = disc.Folded; src.Lowered = disc.Lowered;
            src.Count = src.Nodes.Length;
        }
        else if (!product.IsNull && ElixirInterior.Read(product) is { Cores.Length: > 0 } pill)
        {
            src.Materials = pill.Inputs.ToArray(); src.Count = pill.Cores.Length;
            src.Impurity = pill.Dose.Impurity; src.Sustained = pill.Dose.Sustained;
        }
        if (owner.TryGetComponent(out Jindan core))
        {
            src.Detail = core.formation.atoms?.Length ?? 0;
            if (!string.IsNullOrEmpty(core.formation.representative_skill_id))
                src.Ink ??= SpellV4Catalog.RecipeFor(core.formation.representative_skill_id)?.Material;
            foreach (char c in core.formation.source_signature ?? "") src.Pattern = unchecked(src.Pattern * 31 + c);
        }
        if (owner.TryGetComponent(out CreaturePhenotype body) && body.IsValid)
        {
            src.Detail += body.Organs.Count;
            if (body.BodyPlanId == "yao.dragon") src.Dragon = OrganMaterial.BodyCode(owner, body);
        }
        if (reason == Change.Rise) Attune(src, owner);
        src.Detail += src.Count;
        src.Seed = (int)FortuneSample.Mix(actor.id, src.Cause + src.Detail, (long)(now * 12));
        return CommitSign(src, now);
    }

    /// <summary>所有空间共用的独立异象上限，显示名额不影响受理。</summary>
    internal const int MaxSigns = 32;

    /// <summary>同地低阶消息合流，多个世界的密集事件不会无限创建实例。</summary>
    private bool Available(Origin src, double now)
    {
        int local = 0;
        foreach (var sign in Signs)
        {
            var a = sign.Source;
            if (a.Space != src.Space || sign.Phase(now) >= 1) continue;
            // 同一旧剪影可能对应不同体系。先区分本次进阶，场地总数仍然共用。
            bool same = a.Reason == src.Reason && a.SystemId == src.SystemId && a.Level == src.Level && a.Path == src.Path;
            if (same && a.Owner == src.Owner && a.Cause == src.Cause && a.Rank == src.Rank) return false;
            float x = a.X - src.X, y = a.Y - src.Y;
            if (x * x + y * y > 144) continue;
            local++;
            if (same && a.Form == src.Form && a.Rank >= src.Rank && src.Rank <= 2)
            {
                sign.Voices = Math.Min(64, sign.Voices + 1);
                return false;
            }
        }
        return local < 3 && Signs.Count < MaxSigns;
    }

    /// <summary>只在提交时读取环境。可见范围和以后更换的装备都不改变这份计划。</summary>
    internal Sign Show(Origin src, double now)
    {
        if (src.Rank is < 1 or > 5 || src.Element is < 0 or > 7 || !Available(src, now)) return null;
        return CommitSign(src, now);
    }

    private Sign CommitSign(Origin src, double now)
    {
        WorldTile at = null;
        if (src.Space == 0)
        {
            at = World.world.GetTile((int)src.X, (int)src.Y);
            if (at == null) return null;
            var b = InspectSky(at, FortuneWorld.Current);
            src.Rock = (float)b.Rock; src.Wood = (float)b.Wood; src.Wet = (float)b.Water;
            src.Heat = (float)b.Heat; src.Spirit = (float)b.Spirit;
        }
        int repeated = 0;
        foreach (var other in Signs)
            if (other.Source.Space == src.Space && other.Source.Form == src.Form) repeated++;
        int tier = Math.Clamp((int)src.Merit(repeated), 1, 5);
        var sign = new Sign
        {
            Source = src,
            Start = now,
            Duration = 4 + tier * 1.5f,
            Strength = tier,
            Radius = 3 + tier * 3,
            Id = ++SignSequence,
            Parts = Arrangement.Compose(src, src.Seed, tier)
        };
        if (src.Space == 0 && src.NaturalCode == 0) ObserveNature(sign);
        sign.Validate();
        Signs.Add(sign);
        if (at != null && tier >= 2 && WorldChronicle.Active)
        {
            var stamp = new HistoryStamp(now, WorldCalendar.Year(now), x: at.x, y: at.y);
            string kind = "Sign" + src.Reason;
            string key = src.Owner < 0 ? "sect:" + -src.Owner : "actor:" + src.Owner;
            sign.FactId = WorldChronicle.Book.Append(new Fact(stamp, "Phenomenon", new[] { new Cultiway.Core.Chronicles.Witness(key, src.Name ?? "", "actor") }, kind, major: tier >= 4)).Id;
            Notify(WorldLogs.LogPhenomenon, kind, at, src.Name, "", tier >= 4);
        }
        return sign;
    }

    /// <summary>实际响应复用天象组合、支付、灾害许可和落点。演出镜头没有结算权。</summary>
    private void Answer(Sign sign)
    {
        sign.Answered = true;
        if (sign.Strength < 3 || sign.Source.Space != 0 || Skies.Count >= 3 || Evolution.Charge < .45) return;
        var src = sign.Source;
        var at = World.world.GetTile((int)src.X, (int)src.Y);
        if (at == null) return;
        var fortune = FortuneWorld.Current;
        var b = InspectSky(at, fortune);
        if (!b.Ready || fortune.Month - Evolution.LastSky < 6) return;
        b.Seed = FortuneSample.Mix(src.Seed, sign.Id, fortune.Month);
        var plan = GrowSky(b, Evolution, src.Element, World.world.era_manager?.getCurrentAge()?.id,
            Math.Min(5, sign.Strength), RecentSkies.LastOrDefault());
        if (plan.Count == 1 && plan[0].Action == Act.Cloud) return;
        var mix = Weave.Compile(plan, 2, 4, 16, (uint)b.Seed);
        mix.Cause = "Sign" + sign.Id;
        mix.ParentFact = sign.FactId;
        if (!TryBegin(mix.Bind(SkyName(plan), plan), at, fortune, mix)) return;
        sign.SkyId = Skies[Skies.Count - 1].Id;
        Evolution.Charge -= .45;
    }

    /// <summary>独立时钟完成一个逻辑步时交割。按事件的已执行步数和渡口下次检查时间去重。</summary>
    private void AdvanceLocal(Core.SubWorlds.Runtime.SubWorldRuntime room)
    {
        double now = room.Clock.LocalTime;
        for (int i = Signs.Count - 1; i >= 0; i--)
        {
            var sign = Signs[i];
            if (sign.Source.Space != room.InstanceId) continue;
            float phase = sign.Phase(now);
            AdvanceExchange(sign, phase);
            if (phase >= 1) Signs.RemoveAt(i);
        }
        TendWorks(new OmenSpace(room));
        if (Crossings.Count > 0) AdvanceCrossings(new OmenSpace(room), now);
        AdvanceDomains(new OmenSpace(room), now);
    }

    internal void AdvanceSigns()
    {
        double now = World.world.getCurWorldTime();
        for (int i = Signs.Count - 1; i >= 0; i--)
        {
            var sign = Signs[i];
            double clock = now;
            if (sign.Source.Space != 0)
            {
                clock = double.PositiveInfinity;
                foreach (var world in ModClass.I.SubWorldManager.Worlds)
                    if (world.InstanceId == sign.Source.Space) { clock = world.Clock.LocalTime; break; }
            }
            float phase = sign.Phase(clock);
            if (double.IsFinite(clock)) AdvanceExchange(sign, phase);
            if (phase >= 1) Signs.RemoveAt(i);
        }
        TendWorks(default);
        AdvanceCrossings(default, now);
        AdvanceDomains(default, now);
        var month = FortuneWorld.Current.Month;
        if (month == SignMonth) return;
        SignMonth = month;
        foreach (var sect in WorldboxGame.I.Sects.list)
        {
            if (sect?.data == null || !sect.isAlive()) continue;
            if (!Lineages.TryGetValue(sect.id, out var life))
                Lineages.Add(sect.id, life = new Lineage { Seed = (int)sect.id });
            if (life.Practice != null) ReviewSchool(sect, life.Practice, month);
            int weight = sect.countUnits() + sect.buildings.Count * 2 + sect.data.ScriptureBookIDs.Count * 3;
            life.Peak = Math.Max(weight, life.Peak);
            int next = weight * 3 < life.Peak ? -1 : weight >= 12 && weight * 4 >= life.Peak * 3 ? 1 : 0;
            if (next != life.Trend) { life.Trend = next; life.Stable = 0; }
            if (++life.Stable != 3 || next == life.State) continue;
            life.State = next;
            if (next != 0) SectChanged(sect, sect.GetLeaderActor(), next > 0 ? Change.Flourish : Change.Decline);
        }
    }

    private static void SectChanged(Sect sect, Actor actor, Change reason)
    {
        var world = Current;
        if (!Config.game_loaded || SmoothLoader.isLoading() || sect?.data == null) return;
        if (!world.Lineages.TryGetValue(sect.id, out var line))
            world.Lineages.Add(sect.id, line = new Lineage { Seed = (int)FortuneSample.Mix(sect.id, World.world.map_stats.life_dna, 47) });
        if (line.Practice != null && reason is Change.Inherit or Change.Fall)
            world.CloseSchool(sect, line.Practice, reason == Change.Fall);
        if (reason == Change.Fall) world.Lineages.Remove(sect.id);
        var at = sect.GetResidenceTile() ?? actor?.current_tile;
        if (at == null && line.Home >= 0 && line.Home < World.world.tiles_list.Length)
            at = World.world.tiles_list[line.Home];
        if (at == null) return;
        line.Home = at.tile_id;
        var owner = actor?.GetExtend();
        line.Emblem ??= Freeze(Equipment(owner, default));
        // 建筑从正式驻地清单取得。拆门前保存端点，之后不再持有建筑或人物引用。
        var places = new List<InscribedNode>(16);
        var anchors = new List<Visuals.EffectAnchor>(16);
        if (actor?.current_tile is { } loc && ModClass.I.SubWorldManager?.IsAway(actor) != true)
        {
            places.Add(new InscribedNode(loc.x, loc.y));
            anchors.Add(Visuals.EffectAnchor.Person(actor.id));
        }
        foreach (var hall in sect.buildings)
        {
            if (places.Count >= 16) break;
            if (hall?.current_tile is not { } tile) continue;
            places.Add(new InscribedNode(tile.x, tile.y));
            anchors.Add(Visuals.EffectAnchor.Structure(hall.id));
        }
        var origin = new Origin
        {
            Owner = -sect.id,
            Connections = places.ToArray(),
            Anchors = anchors.ToArray(),
            Name = sect.name,
            Reason = reason,
            Form = Icon.Gate,
            Rank = reason == Change.Found ? 2 : 3,
            Item = line.Emblem,
            Element = owner == null ? 0 : Element(owner),
            Detail = sect.data.ScriptureBookIDs.Count,
            Count = Math.Min(10, sect.buildings.Count + sect.countUnits() / 4),
            Pattern = line.Seed,
            Seed = (int)FortuneSample.Mix(line.Seed, (int)reason, line.Peak),
            X = at.x + .5f,
            Y = at.y + .5f
        };
        world.Show(origin, World.world.getCurWorldTime());
    }
}
