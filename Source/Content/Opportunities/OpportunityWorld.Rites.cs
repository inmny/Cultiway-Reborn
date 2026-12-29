using Cultiway.Content.Semantics;
using Cultiway.Core.Performance;
using Friflo.Engine.ECS;
using System;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Libraries;
using Cultiway.Core.Components;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>外轮的运动和地上的阵位可以分开选择。</summary>
    internal enum Mantle { Petals, Curtains, Ribs, Wings, Sabres, Eclipse, Mirrors, Dipper }
    internal enum Layout { Banks, Line, Enclosure, Fan, Ring }

    /// <summary>可相互组合的地面作用。生命与资材只从本人和本地支取。</summary>
    [Flags]
    internal enum Work { None = 0, Incubate = 1, Feed = 2, Salvage = 4, Draw = 8, Relay = 16, Lure = 32 }

    /// <summary>把形体、支点、排列和作用组合到原有仙道四境上。只登记差异。</summary>
    internal sealed class Rite(Mantle form, Color tint, Layout shape, Func<BuildingAsset> root,
        Func<BuildingAsset> node = null, Work tasks = Work.None, Func<ActorAsset> shade = null, bool block = false)
    {
        internal readonly Mantle Form = form;
        internal readonly Color Tint = tint;
        internal readonly Layout Shape = shape;
        internal readonly Func<BuildingAsset> Node = node;
        internal readonly Func<ActorAsset> Shade = shade;
        internal readonly bool Blocks = block;
        internal bool Has(Work task) => (tasks & task) != 0;

        /// <summary>同一门修法逐境增加有效阵位、储量和可见层次，受地形和余灵限制。</summary>
        private Ascent[] Stages()
        {
            var forms = new Ascent[4];
            for (int i = 0; i < forms.Length; i++)
                forms[i] = new Ascent((Emblem)i, 3 + i * 2, 1 + i / 2, 2 + i, 1 + i)
                    { Array = this, Duty = Service.Array, Root = root };
            return forms;
        }

        internal static readonly Dictionary<PracticeLine, Ascent[]> Forms = new()
        {
            [PracticeLine.Blood] = new Rite(Mantle.Petals, new(1,.18f,.34f), Layout.Banks, () => Buildings.LotusAltar).Stages(),
            [PracticeLine.Echo] = new Rite(Mantle.Curtains, new(.22f,.99f,.88f), Layout.Fan, () => Buildings.SoulMast,
                () => Buildings.WayLight, shade: () => Actors.Wanderer).Stages(),
            [PracticeLine.Ossuary] = new Rite(Mantle.Ribs, new(.96f,.79f,.52f), Layout.Enclosure, () => Buildings.Crypt,
                () => Buildings.BoneSeal, Work.Incubate, block: true).Stages(),
            [PracticeLine.Nest] = new Rite(Mantle.Wings, new(.73f,.98f,.24f), Layout.Ring, () => Buildings.BroodHive,
                () => Buildings.SilkPod, Work.Incubate | Work.Feed).Stages(),
            [PracticeLine.Battle] = new Rite(Mantle.Sabres, new(1,.36f,.08f), Layout.Line, () => Buildings.ArmsBarrow,
                tasks: Work.Salvage, shade: () => Actors.Vanguard, block: true).Stages(),
            [PracticeLine.Hunger] = new Rite(Mantle.Eclipse, new(.52f,.38f,1), Layout.Ring, () => Buildings.VoidWell,
                () => Buildings.Siphon, Work.Draw).Stages(),
            [PracticeLine.Dream] = new Rite(Mantle.Mirrors, new(1,.32f,.88f), Layout.Line, () => Buildings.MirrorHall,
                () => Buildings.MirrorPane, Work.Lure, () => Actors.Double, true).Stages(),
            [PracticeLine.Fate] = new Rite(Mantle.Dipper, new(1,.83f,.26f), Layout.Fan, () => Buildings.StarAxis,
                () => Buildings.StarNail, Work.Relay).Stages()
        };

        /// <summary>靠近空地的一侧优先。让出破境者脚下、阵眼和每个节点的南侧落脚点。</summary>
        internal (int X, int Y) Offset(int index) => Shape switch
        {
            Layout.Line => (2, (index % 2 == 0 ? 1 : -1) * ((index + 1) / 2)),
            Layout.Enclosure => index switch { 0 => (-1, 1), 1 => (1, 1), 2 => (0, 2), 3 => (2, 0), _ => (-2, 0) },
            Layout.Fan => index switch { 0 => (-3, 0), 1 => (2, 0), 2 => (-4, 2), 3 => (3, 2), _ => (-2, 3) },
            _ => index switch { 0 => (1, -2), 1 => (-3, 0), 2 => (2, 1), 3 => (-2, 3), _ => (-1, -2) }
        };
    }

    /// <summary>一个临时身份、一份可回收残料和一笔本地余额。没有全人口附加状态。</summary>
    internal sealed class ArrayState
    {
        public long Spirit, Source;
        public int Cursor, Link, Pulses, Meals;
        public bool Sent, Done, Flowing;
        public double Next;
        public float Held, Taken, Given;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public MaterialLot? Stock;

        internal bool Valid(Ascent plan) => double.IsFinite(Next) && Spirit >= 0 && Link >= 0 &&
            Cursor >= 0 && Cursor <= plan.Reach && Link <= plan.Reach &&
            (Spirit == 0 || plan.Array.Shade != null && Sent) && Pulses >= 0 && float.IsFinite(Held + Taken + Given) &&
            Held >= 0 && Held <= plan.Uses + .001f && Taken >= 0 && Given >= 0 &&
            (Stock == null || plan.Array.Has(Work.Salvage) && !Done && Stock.Value.Units == 10 && Stock.Value.Supports(MaterialStructure.Metal));
    }

    /// <summary>每拍只申请一个阵位。水畔、现有建筑或道路遮挡时，另试对侧。</summary>
    private bool GrowArray(OmenSpace land, Domain d, Rite rite)
    {
        if (d.Progress >= d.Plan.Reach) return false;
        var (x, y) = rite.Offset(d.Progress++);
        int cx = d.From % land.Width, cy = d.From / land.Width;
        for (int side = 1; side >= -1; side -= 2)
        {
            int cell = land.At(cx + x * side, cy + y);
            if (cell < 0 || Reserved(d.Space, cell) || (x * side == -1 && y == 0)) continue;
            if (Build(land, d, cell, rite.Node?.Invoke(), rite.Blocks ? TopTileTypes.OathStone : null)) return true;
        }
        return false;
    }

    /// <summary>每次只转至下一座仍在的支点。末灯熄灭时，已经派出的短命生灵也随之消散。</summary>
    private static void Pulse(OmenSpace land, Domain d, Rite rite, double now)
    {
        var state = d.Array;
        if (now < state.Next) return;
        state.Next = now + .62;
        int count = d.Parts.Count - 1, alive = 0;
        state.Link = 0;
        for (int i = 0; i < count; i++)
        {
            int slot = 1 + (state.Cursor + i) % count;
            if (d.Parts[slot].Gone) continue;
            if (alive++ == 0) state.Link = slot;
        }
        if (alive == 0)
        {
            if (d.Progress >= d.Plan.Reach) d.Closed = true;
            return;
        }
        state.Cursor = state.Link;
        state.Pulses++;
        state.Flowing = false;
        int point = d.Parts[state.Link].Cell;
        if (rite.Shade != null) Guide(land, d, rite, point);
        if (rite.Has(Work.Incubate) && !state.Done) Ripen(land, d, rite, alive);
        if (rite.Has(Work.Salvage) && !state.Done) Collect(land, d);
        if (rite.Has(Work.Draw) || rite.Has(Work.Relay)) Convey(land, d, rite, point);
    }

    /// <summary>临时生灵只派一次，遭到消灭不复生。诱引走普通寻路，不能打断在办事务。</summary>
    private static void Guide(OmenSpace land, Domain d, Rite rite, int point)
    {
        var state = d.Array;
        var asset = rite.Shade();
        if (!state.Sent && land.Landing(d.From) && !land.Occupied(d.From))
        {
            state.Spirit = land.Send(d.From, asset);
            state.Sent = state.Spirit > 0;
        }
        if (!state.Sent) return;
        if (!land.Track(state.Spirit, asset.id, out var at))
        {
            state.Spirit = 0;
            return;
        }
        int to = land.Approach(point);
        if (to >= 0) land.Walk(state.Spirit, to);
        if (!rite.Has(Work.Lure) || d.Used >= d.Plan.Uses) return;
        int lure = land.At((int)at.x, (int)at.y);
        if (lure < 0 || !land.Landing(lure)) return;
        var observer = land.User(lure, 5, d.Founder, d.People, watch: true);
        if (observer == null || !land.CallTo(observer, lure)) return;
        d.People.Add(observer.id);
        d.Used++;
    }

    /// <summary>只加快一批已获准的养成。主人离场、断粮或已结契都暂停，成熟与扣费仍走原交割。</summary>
    private static void Ripen(OmenSpace land, Domain d, Rite rite, int active)
    {
        var actor = land.Near(d.Founder, d.From, 6);
        if (actor == null || !actor.TryGetExtend(out var owner) || YaoBeasts.SpiritBond.Bound(actor) ||
            PracticeShares.Read(owner) is not { Lot: { Count: > 0, Use: PracticeUse.Incubate } lot } balance ||
            PracticeShares.Claimant(owner)?.id != lot.Edition) return;
        var state = d.Array;
        if (state.Source != 0 && state.Source != lot.Source) return;
        state.Source = lot.Source;
        if (lot.Days > 0)
        {
            if (rite.Has(Work.Feed))
            {
                int food = actor.getNutrition();
                if (food <= 2 || actor.isHungry()) return;
                actor.setNutrition(food - 2);
                if (actor.getNutrition() >= food) return;
                state.Meals++;
            }
            balance.Lot.Days = Math.Max(0, lot.Days - (.65 + .4 * active));
            owner.GetComponent<PracticeReserve>() = balance;
            d.Used++;
        }
        if (balance.Lot.Days > 0) return;
        state.Done = true;
        PracticeShares.CompleteLot(owner);
    }

    /// <summary>先从含金原矿分出十份，留在冢中。来人只能取这一份，余矿始终在原主身上。</summary>
    private static void Collect(OmenSpace land, Domain d)
    {
        var state = d.Array;
        if (state.Stock == null)
        {
            var owner = land.Near(d.Founder, d.From, 6);
            if (owner == null || !owner.TryGetExtend(out var ext)) return;
            foreach (var item in ext.GetItems())
            {
                if (!MaterialWorkshop.Shareable(item, out var lot) || !lot.Supports(MaterialStructure.Metal, 11) ||
                    lot.Part is not ("ore.crystal" or "ore.layer")) continue;
                item.GetComponent<MaterialLot>().Units -= 10;
                lot.Units = 10;
                lot.Parent = lot.Batch;
                lot.Batch = $"{lot.Batch}/barrow/{d.Space}/{d.Event}";
                state.Stock = lot;
                return;
            }
            return;
        }
        if (land.User(d.From, 0, d.Founder) is { } guest) HandBack(d, guest);
    }

    /// <summary>只归还实存份额，保留矿性和来源。</summary>
    private static void HandBack(Domain d, Actor guest)
    {
        var lot = d.Array.Stock.Value;
        var piece = SpecialItemUtils.StartBuild(ItemShapes.Stone, SimulationTime.Now, guest.getName(), 1e6f)
            .AddTag<TagIngredient>().AddComponent(lot).AddComponent(ItemLevel.FromValue(1 + Mathf.FloorToInt(lot.Activity * 15)))
            .AddComponent(new EntityName("Cultiway.ShardOfWar".Localize())).Build();
        IngredientColorService.Apply(piece);
        guest.GetExtend().AddSpecialItem(piece);
        d.Array.Stock = null;
        d.Array.Done = true;
        d.Used++;
    }

    /// <summary>吸纳与分流都以来源实际减少量为准。洞天用本地的小额储量。</summary>
    private static void Convey(OmenSpace land, Domain d, Rite rite, int point)
    {
        var s = d.Array;
        float rate = d.Space == 0 ? 1 : .0625f;
        if (rite.Has(Work.Draw))
        {
            float room = d.Plan.Uses * rate - s.Held;
            if (room > 0)
            {
                float paid = land.Take(point, Math.Min(room, rate * .32f));
                s.Flowing = paid > 0;
                s.Taken += paid;
                s.Held += paid;
            }
            if (s.Held > 0 && land.User(d.From, 0, d.Founder) is { } guest)
            {
                float given = Supply(guest, s.Held);
                s.Given += given;
                s.Held -= given;
            }
            return;
        }
        var recipient = land.User(point, 1, d.Founder);
        if (recipient == null && d.Space != 0) return;
        float amount = land.Take(d.From, .2f * rate);
        if (amount <= 0) return;
        float received = recipient == null ? 0 : Supply(recipient, amount);
        if (d.Space == 0 && received < amount) received += land.Return(point, amount - received);
        if (amount > received) land.Return(d.From, amount - received);
        s.Flowing = received > 0;
        s.Taken += received;
        s.Given += received;
    }

    private static float Supply(Actor actor, float amount) =>
        actor.TryGetExtend(out var owner) && owner.HasCultisys<Xian>()
            ? WakanResourceService.Gain(owner, ref owner.GetCultisys<Xian>(), amount) : 0;

    /// <summary>只退回没有领走的余量，不重发已交割的矿料或身份。</summary>
    private static void Disperse(OmenSpace land, Domain d)
    {
        var s = d.Array;
        if (s.Held > 0) { land.Return(d.From, s.Held); s.Held = 0; }
        if (s.Stock.HasValue && land.Near(d.Founder, d.From, 6) is { } owner) HandBack(d, owner);
        if (s.Spirit > 0 && land.Track(s.Spirit, d.Plan.Array.Shade().id, out _)) land.Dismiss(s.Spirit);
        s.Spirit = 0;
    }
}
