using System;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Railways;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;

namespace Cultiway.Content.SubWorlds;

internal sealed partial class SubWorldSimulation
{
    /// <summary>从当地建筑取得岗位，拆旧换新后无需复用原来的建筑编号。</summary>
    private static System.Collections.Generic.IEnumerable<(BuildingAsset Asset,int Tile)> Posts(SubWorldRuntime room)
    {
        foreach (var entity in room.EntityStore.Query<SubWorldBuilding>().Entities)
        {
            var building=entity.GetComponent<SubWorldBuilding>();
            var asset=AssetManager.buildings.get(building.BuildingAssetId);
            if (asset==null || asset.flora || !room.TryGetUseTile(building.LocalObjectId.Value,out int tile)) continue;
            yield return (asset,tile);
        }
    }

    private static bool Lift(SubWorldRuntime room) => Posts(room).Any(place=>place.Asset.group==Buildings.Conduit.group);

    private static bool Landing(SubWorldRuntime room, Building dock)
    {
        if (dock?.current_tile?.zone?.city?.kingdom?.id != room.Port.Owner || !dock.isUsable() ||
            !RailTrackRoutePlanner.IsSafeGround(World.world.GetTile(dock.current_tile.x,dock.current_tile.y-1))) return false;
        return !ModClass.I.SubWorldManager.Worlds.Any(w=>w!=room && (w.EntranceId==dock.id ||
            w.Port?.Destination==dock.id || w.Port?.Origin==dock.id));
    }

    /// <summary>只有停泊才能过仓。左右承重点分别计重。未被仓库接收的部分仍在船上。</summary>
    internal static int Transfer(SubWorldRuntime room, string goods, int amount, bool right)
    {
        if (room.Port is not { Moving:false } p || amount==0 || amount==int.MinValue ||
            string.IsNullOrEmpty(goods) || AssetManager.resources.get(goods)==null || room.Clock.IsPaused ||
            p.Goods!=null && p.Goods!=goods || !Posts(room).Any(post=>post.Asset.is_stockpile)) return 0;
        var dock = World.world.buildings.get(room.EntranceId);
        if (!Landing(room,dock)) return 0;
        var town = dock.current_tile.zone.city;
        int supply = right ? p.Right : p.Left;
        int delta = amount>0 ? SettlementStock.Withdraw(town,goods,Math.Min(32-supply,amount)) :
            -SettlementStock.Deposit(town,goods,Math.Min(supply,-amount));
        if (right) p.Right+=delta;
        else p.Left+=delta;
        p.Goods = p.Right+p.Left==0 ? null : goods;
        return delta;
    }

    private static float Balance(MovingPort p, int count)
    {
        float limit = p.Hull*.23f;
        return limit - (7 + count + Math.Max(p.Left,p.Right));
    }

    internal static bool Depart(SubWorldRuntime room, Building target)
    {
        if (room.Port is not { Moving:false } p || room.Clock.IsPaused || !Landing(room,target) ||
            target.asset!=Buildings.Berth ||
            !Landing(room,World.world.buildings.get(room.EntranceId)) || !Lift(room) ||
            !Posts(room).Any(post=>post.Asset.is_stockpile) || !Posts(room).Any(post=>post.Asset.can_be_living_house)) return false;
        int people = ModClass.I.SubWorldManager.GetVisitors(room).Count();
        if (Balance(p,people)<0 || people==0 || p.Fuel<16) return false;
        p.Origin=room.EntranceId;
        p.Destination=target.id;
        p.Tilt=Mathf.Clamp((p.Left-p.Right)*.6f,-8,8);
        p.Returning=false;
        p.Revision++;
        room.EntranceId=0;
        return true;
    }

    /// <summary>主世界的供能只能在泊位补充。在途推进和着陆分账。失压时转向仍能接纳的最近港。</summary>
    private static void Advance(SubWorldManager worlds,SubWorldRuntime room,int people)
    {
        var p=room.Port;
        var home=World.world.buildings.get(p.Origin);
        var to=World.world.buildings.get(p.Destination);
        Vector2 here=new(p.X,p.Y);
        int use=1+(people*2+p.Left+p.Right)/10;
        if (!p.Returning && ((to?.current_tile==null || here!=(Vector2)to.current_tile.posV) && p.Fuel < 5+use || Balance(p,people)<0 || !Landing(room,to) ||
            !Lift(room) || home?.isUsable()!=true))
        {
            p.Returning=true;
            p.Emergencies++;
        }
        if (p.Returning)
        {
            to=new[]{home,to}.Where(b=>Landing(room,b)).OrderBy(b=>(here-(Vector2)b.current_tile.posV).sqrMagnitude).FirstOrDefault();
            if (to==null)
            {
                p.Hull=Math.Max(0,p.Hull-15);
                p.Height=Math.Max(0,p.Height-1);
                if (p.Hull==0) worlds.Destroy(room.InstanceId);
                return;
            }
            p.Destination=to.id;
        }
        // 到达目的地上方后只下降，避免把下降中的低高度再当作爬升。
        if (p.Returning || p.Height>=4 || here==(Vector2)to.current_tile.posV && p.Height>0)
        {
            here=Vector2.MoveTowards(here,to.current_tile.posV,3f-Math.Abs(p.Tilt)*.15f);
            p.X=here.x; p.Y=here.y;
            room.Anchor=new SubWorldAnchor(Mathf.RoundToInt(p.X),Mathf.RoundToInt(p.Y));
            if (here==(Vector2)to.current_tile.posV)
            {
                p.Height=Math.Max(0,p.Height-1);
                p.Fuel=Math.Max(0,p.Fuel-1);
                if (p.Height==0 && worlds.TrySetEntrance(room.InstanceId,to))
                {
                    p.Trips++;
                    p.Unloading=true;
                    p.Origin=to.id;
                    p.Destination=0;
                    p.Tilt=0;
                    p.Next=room.Clock.LocalTime+18;
                    p.Revision++;
                }
                return;
            }
        }
        else p.Height++;
        if (p.Fuel < use) p.Hull=Math.Max(0,p.Hull-10);
        p.Fuel=Math.Max(0,p.Fuel-use);
    }

    private void ServicePort(SubWorldManager worlds, SubWorldRuntime room)
    {
        var p=room.Port;
        var guests=worlds.GetVisitors(room).OrderBy(v=>v.Local).ToArray();
        double now=room.Clock.LocalTime;
        if (p.Moving)
        {
            p.FromX = p.X;
            p.FromY = p.Y;
            p.FromHeight = p.Height;
            p.At = now;
            Advance(worlds,room,guests.Length);
            if (!p.Moving || p.Hull==0) return;
        }
        else
        {
            var dock=World.world.buildings.get(room.EntranceId);
            if (!Landing(room,dock))
            {
                p.Hull=Math.Max(0,p.Hull-10);
                if (p.Hull==0) worlds.Destroy(room.InstanceId);
                return;
            }
            var town=dock.current_tile.zone.city;
            p.Hull=Math.Min(p.Hull,100*dock.getHealth()/Math.Max(1,dock.getMaxHealth()));
            if (p.Unloading)
            {
                if (p.Goods!=null) Transfer(room,p.Goods,-32,false);
                if (p.Goods!=null) Transfer(room,p.Goods,-32,true);
                if (p.Goods==null && guests.Length==0 && now>=p.Next-10) p.Unloading=false;
                foreach (var g in guests)
                    if (!room.Tasks.IsRunning(g.Local,Core.ActorAI.ActorTaskPlan.Withdraw)) room.TryWithdraw(g.Local);
                return;
            }
            if (guests.Length<3 && p.Fuel>=16 && now < p.Next &&
                town.buildings.Any(b=>b!=dock && b.asset==dock.asset && Landing(room,b)) &&
                travelling.Values.Count(destination=>destination==room.InstanceId)+guests.Length<3)
            {
                var point=World.world.GetTile(dock.current_tile.x,dock.current_tile.y-1);
                var pilot = VillageMilitary.VillageMilitaryService.FindCachedState(town.id)?.Industry?.Pilot;
                var worker=town.units.Take(48).Where(a=>a.id!=pilot && a.kingdom==town.kingdom && !a.hasArmy() &&
                    CanTravel(worlds,a,point) && !travelling.ContainsKey(a.id)).OrderBy(a=>a.id).FirstOrDefault();
                if (worker!=null) SendVisitor(worlds,room,worker,point);
            }
            if (now>=p.Next && guests.Length==0) p.Next=now+12;
            if (now>=p.Next && guests.Length>0)
            {
                var destination=town.buildings.Where(b=>b.asset==dock.asset && b!=dock && Landing(room,b))
                    .OrderBy(b=>b.id).FirstOrDefault();
                if (destination!=null && p.Goods==null && p.Fuel>=24)
                {
                    // 现有城仓保留日用余量，舱内的给养不再被其他运输任务征用。
                    string goods = town.getFoodItem(guests[0].Actor.subspecies)?.id;
                    if (goods!=null && SettlementStock.Available(town,goods)>town.units.Count+4)
                    {
                        Transfer(room,goods,2,false);
                        Transfer(room,goods,2,true);
                    }
                }
                if (destination==null || !Depart(room,destination))
                {
                    if (p.Goods!=null) Transfer(room,p.Goods,-32,false);
                    if (p.Goods!=null) Transfer(room,p.Goods,-32,true);
                    foreach (var passenger in guests) room.TryWithdraw(passenger.Local);
                    p.Next=now+8;
                }
            }
        }
        if (now<p.Duty) return;
        p.Duty=now+5;
        if (guests.Length==0) return;
        var posts=Posts(room).Select(post=>post.Tile).OrderBy(t=>t).ToArray();
        if (posts.Length==0) return;
        foreach (var g in guests)
            if (!room.Tasks.Owns(g.Local) && room.TryGetActor(g.Local,out var actor))
                worlds.IssueCommand(room.InstanceId,new MoveToTileCommand(room.InstanceId,room.Revision,actor,
                    posts[(g.Local+(long)(now/5))%posts.Length]));
    }
}
