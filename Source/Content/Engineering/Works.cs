using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Railways;
using Cultiway.Content.Skills;
using Cultiway.Content.VillageMilitary;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>城市只保存建成的设备、有限储能和未完工序。所有操作都在原村庄轮转的主线程执行。</summary>
internal sealed partial class Works
{
    public long Tower, Authority, Pilot, Room, Revision;
    public int Store, Wear, Repairs, Shots, Watered, Products;
    public double Next, LastShot;
    public string Etching;
    public float Power;
    [JsonIgnore] internal int Drawn;
    [JsonIgnore] internal Actor Hand;
    [JsonIgnore] internal Building Base;
    [JsonIgnore] internal City Town;
    private const int Capacity = 96;

    internal static bool Site(City city, WorldTile site, BuildingAsset asset)
    {
        if (site == null || city == null) return false;
        var area = asset.fundament;
        for (int j = -1; j <= area.top; j++)
        for (int i = -area.left; i <= area.right; i++)
        {
            var tile = World.world.GetTile(site.x+i, site.y+j);
            if (!RailTrackRoutePlanner.IsSafeGround(tile) || tile.zone?.city != city ||
                tile.building != null && !tile.building.asset.flora ||
                j >= 0 && (tile.Type.road || !RailTrackRoutePlanner.IsBuildableSurface(tile.top_type))) return false;
        }
        return true;
    }

    internal static WorldTile Plot(City city, BuildingAsset asset, WorldTile from, int radius)
    {
        for (int r = 1; r <= radius; r++)
        for (int i = -r; i <= r; i++)
        for (int k = 0; k < 4; k++)
        {
            var t = World.world.GetTile(from.x + (k < 2 ? i : k == 2 ? r : -r),
                from.y + (k >= 2 ? i : k == 0 ? -r : r));
            if (Site(city,t,asset)) return t;
        }
        return null;
    }

    internal static Building Construct(City city, WorldTile tile, BuildingAsset asset, int wood, int stone)
    {
        if (!Site(city,tile,asset) || SettlementStock.Available(city,"wood") < wood ||
            SettlementStock.Available(city,"stone") < stone) return null;
        var b = World.world.buildings.addBuilding(asset.id, tile);
        if (b == null || SettlementStock.Build(city,wood,stone)) return b;
        b.removeBuildingFinal();
        return null;
    }

    internal static Building Build(City city, WorldTile tile)
    {
        var works = VillageMilitaryService.Get(city).Industry ??= new Works();
        if (works.Tower > 0 && World.world.buildings.get(works.Tower)?.isNormal() == true) return null;
        var b = Construct(city,tile,Buildings.Conduit,10,8);
        if (b != null) works.Tower = b.id;
        return b;
    }

    private static bool Present(City town, Actor a) => a?.data != null && a.isAlive() && a.city == town &&
        a.kingdom == town.kingdom && !a.isBaby() && !ModClass.I.SubWorldManager.IsAway(a);

    private static bool Mage(City town, Actor a) => Present(town,a) && a.TryGetExtend(out var ex) && ex.HasCultisys<Magic>();

    private bool CanWork(Actor a) => Mage(Town,a) && !a.isInsideSomething() && !a.has_attack_target &&
        !a.isInMagnet() && (a.current_position-(Vector2)Base.current_tile.posV).sqrMagnitude <= 100;

    internal static void Visit(City town, VillageMilitaryData state)
    {
        if (town.kingdom == null) return;
        double now = World.world.getCurWorldTime();
        long month = WorldCalendar.MonthIndex(now);
        town.data.get("cw.works.survey", out long previous, -1L);
        bool survey = previous != month;
        if (state.Industry == null)
        {
            if (!survey) return;
            town.data.set("cw.works.survey",month);
            if (!town.units.Take(64).Any(a => Mage(town,a))) return;
        }
        var plant = state.Industry ??= new Works();
        if (now < plant.Next) return;
        if (survey) town.data.set("cw.works.survey",month);
        plant.Next = now + 1;
        plant.Town = town;
        var b = plant.Tower > 0 ? World.world.buildings.get(plant.Tower) : null;
        if (b?.asset != Buildings.Conduit || !b.isUsable() || !b.isNormal() || b.current_tile.zone?.city != town)
        {
            plant.Base = null;
            plant.Hand = null;
            plant.Reset(0);
            if (!survey) return;
            plant.Census();
            b = town.buildings.FirstOrDefault(x => x.asset == Buildings.Conduit && x.isNormal());
            if (b != null) plant.Tower = b.id;
            else if (plant.Arts.Any(a => a.Keepers > 0) && SettlementStock.Available(town,"wood") >= 10 &&
                     SettlementStock.Available(town,"stone") >= 8)
                Build(town, Plot(town,Buildings.Conduit,town.getTile(),12));
            return;
        }
        plant.Base = b;
        if (plant.Authority != town.kingdom.id) plant.Reset(town.kingdom.id);
        if (survey) plant.Census();
        plant.Hand = plant.ChooseHand(survey);
        plant.Pilot = plant.Hand?.id ?? 0;
        plant.Step(now,survey);
    }

    /// <summary>在岗者可以供能，选任工匠另看所学和未完批次。人选相同优先继续值班。</summary>
    private Actor ChooseHand(bool survey)
    {
        Actor previous = Pilot>0 ? World.world.units.get(Pilot) : null;
        if (Job != null && World.world.units.get(Job.Owner) is { } maker && CanWork(maker) &&
            Plans(maker).Any(s=>s.Id==Job.Work)) return maker;
        if (!survey && CanWork(previous)) return previous;
        int Skill(Actor a)
        {
            int rank = 0;
            foreach (var skill in Plans(a))
            {
                if (skill.Id==Etching) return 3;
                rank = Math.Max(rank,skill.Role is BasicSpellRole.Attack or
                    BasicSpellRole.Control ? 2 : 1);
            }
            return rank;
        }
        return Town.units.Take(64).Where(CanWork).OrderByDescending(Skill)
            .ThenByDescending(a=>a.GetExtend().GetItems().Take(32).Any(i=>
                i.TryGetComponent(out MaterialLot lot) && CanProcess(lot)))
            .ThenByDescending(a=>a.id==Pilot).ThenBy(a=>a.id).FirstOrDefault();
    }

    private void Reset(long nation)
    {
        if (Authority == nation) return;
        // 易主或失去出口时立刻失去操作权。已起航的空间由自己的归属与应急规则处理。
        if (nation!=0 && Authority!=0) Room = 0;
        Authority = nation;
        Pilot = Store = Wear = 0;
        foreach (var art in Arts) { art.Trials = 0; art.Proof = 0; art.Running = false; }
        Etching = null;
        Revision++;
        Job = null;
    }

    /// <summary>一条总线。按真实出口距离扣输送损失，整项做不成时余量留给后项。</summary>
    internal bool Send(int demand, int distance, Func<bool> perform)
    {
        int cost = demand + (distance + 5) / 6;
        if (demand <= 0 || Store < cost || Drawn + cost > 32 || Wear >= 60 || !perform()) return false;
        Store -= cost;
        Drawn += cost;
        Wear++;
        return true;
    }

    // 顺序只表达负载优先级。服务各自按现有设施、材料和授权判断，失败不会阻塞后续小额请求。
    private readonly struct Shift(double time, bool survey)
    {
        internal readonly double Time = time;
        internal readonly bool Survey = survey;
    }
    private readonly struct Service(Func<Works,Shift,bool> available, Action<Works,Shift> run)
    {
        internal readonly Func<Works,Shift,bool> Available = available;
        internal readonly Action<Works,Shift> Run = run;
    }
    private static readonly Service[] Network =
    [
        new((w,_)=>w.Store>=3, (w,_)=>w.Supply(true)),
        new((w,_)=>w.Etching!=null, (w,s)=>w.Defend(s.Time)),
        new((w,s)=>w.Room!=0 || s.Survey, (w,s)=>w.Transport(s.Survey)),
        new((w,s)=>w.Hand!=null && (w.Etching==null || s.Survey), (w,_)=>w.Inscribe()),
        new((w,_)=>w.Hand!=null && w.Store>=4, (w,_)=>w.Process()),
        new((w,s)=>s.Survey && w.Store>=3, (w,_)=>w.Supply(false))
    ];

    private void Step(double now, bool survey)
    {
        Drawn = 0;
        if (Hand != null)
        {
            bool trained = Etching == null || Plans(Hand).Any(p=>p.Id==Etching);
            if (trained && Wear >= 48 && SettlementStock.Withdraw(Town,"stone",1) == 1)
            {
                Wear -= 48;
                Repairs++;
            }
            if (trained && Wear < 60 && Store <= Capacity-8)
            {
                using var bill = ConstructionResources.TryBegin(Hand.GetExtend(),SkillCastResources.Mana.id,10);
                if (bill != null) { bill.Commit(); Store += 8; }
            }

        }
        else if (survey && Etching!=null)
        {
            Wear = Math.Min(60,Wear+1);
            Store = Math.Max(0,Store-1);
        }
        var shift = new Shift(now,survey);
        foreach (var service in Network)
            if (service.Available(this,shift)) service.Run(this,shift);
        bool stone = SettlementStock.Available(Town,"stone")>0;
        foreach (var art in Arts) Inspect(art,stone);
        Base.data.set("cw.works.lit",Store > 0 && Wear < 60);
    }

    private void Supply(bool emergency)
    {
        if (Store < 3 || Wear >= 60) return;
        var origin = Base.current_tile;
        WorldTile target = null;
        for (int y = -6; y <= 6 && target == null; y++)
        for (int x = -6; x <= 6 && target == null; x++)
        {
            var t = World.world.GetTile(origin.x+x, origin.y+y);
            if (t?.zone?.city == Town && (emergency ? t.isOnFire() :
                t.building?.component_wheat is { } crop && !crop.isMaxLevel())) target = t;
        }
        if (target == null || !Pasture.Water(Town,origin)) return;
        Send(3, Mathf.CeilToInt(Vector2.Distance(origin.posV,target.posV)), () =>
        {
            World.world.drop_manager.spawnParabolicDrop(target,"rain",4,1,2);
            Watered++;
            return true;
        });
    }

    private void Defend(double now)
    {
        if (Etching == null || now < LastShot + 3 || !SpellV4Catalog.TryGet(Etching,out var spell) ||
            !SpellPort.For(spell).Independent || Store < spell.Cost) return;
        var enemy = new CombatTargeting.CastEnemies(0,Town.kingdom);
        Vector2 origin = Base.current_tile.posV;
        var foe = CombatTargeting.CandidateChunks(origin,spell.Range).Take(96)
            .Where(a => enemy.Matches(a) && !ModClass.I.SubWorldManager.IsAway(a) &&
                (a.current_position-origin).sqrMagnitude <= spell.Range*spell.Range &&
                GroundCoverageV4.Clear(null,origin,a.current_position))
            .OrderBy(a=>(a.current_position-origin).sqrMagnitude).ThenBy(a=>a.id).FirstOrDefault();
        if (foe == null) return;
        long revision = Revision, person = foe.id, tower = Tower;
        var outlet = Base;
        bool Live() => revision == Revision && outlet.data?.id == tower && outlet.isNormal() &&
            outlet.current_tile.zone?.city?.kingdom?.id == Authority && foe.data?.id == person && foe.isAlive() &&
            !ModClass.I.SubWorldManager.IsAway(foe) && enemy.Matches(foe) &&
            (foe.current_position-origin).sqrMagnitude <= spell.Range*spell.Range &&
            GroundCoverageV4.Clear(null,origin,foe.current_position);
        Send(Math.Max(1,Mathf.CeilToInt(spell.Cost)),0,() =>
        {
            var aim = new ActiveAbilityTarget(spell.TargetMode == ActiveAbilityTargetMode.Point ? null : foe,foe.current_position);
            var port = SpellPort.For(spell);
            var shot = WorldSpellCast.Emit(port,port.Recipe,null,Town.kingdom,Power,origin,aim,Live);
            if (shot == null) return false;
            LastShot = now;
            shot.OnReleased += _ => Shots++;
            return true;
        });
    }
}
