using System.Collections.Generic;
using Cultiway.Content.Autonomy;
using Cultiway.Core.ActorAI;
using Newtonsoft.Json;

namespace Cultiway.Content.Organizations;

/// <summary>保留往返两处泊位和上岸点，不保存寻路、人物或地块对象。</summary>
internal sealed class SeaPassage
{
    public long Ship, From, To;
    public int StartWater, EndWater, StartShore, EndShore, Crossings;
    public bool Aboard;

    internal bool Valid() => Ship > 0 && From > 0 && To > 0 && From != To && (uint)Crossings <= 2 &&
        StartWater >= 0 && EndWater >= 0 && StartShore >= 0 && EndShore >= 0;
}

internal sealed partial class Registry
{
    [JsonIgnore] private readonly Dictionary<long,SeaPassage> ships = new();
    internal bool Chartered(long id) => ships.ContainsKey(id);

    private static WorldTile Landing(WorldTile berth,WorldTile foot)
    {
        WorldTile best = null;
        int least = 37;
        for (int x = -6; x <= 6; x++)
        for (int y = -6; y <= 6; y++)
        {
            int distance = x*x + y*y;
            if (distance >= least) continue;
            var tile = World.world.GetTile(berth.x+x, berth.y+y);
            if (tile == null || !tile.main_type.ground || tile.Type.block || tile.isOnFire() ||
                !foot.isSameIsland(tile)) continue;
            least = distance;
            best = tile;
        }
        return best;
    }

    private static SeaPassage PassageFor(City source, City town, WorldTile passenger, WorldTile keeper)
    {
        WorldTile first = null, last = null;
        bool CanBoard(WorldTile x, WorldTile y)
        {
            if (Toolbox.SquaredDistTile(x,y) <= 4) return false;
            first = Landing(x,passenger);
            last = Landing(y,keeper);
            return first != null && last != null;
        }
        long ship = PopulationRegister.FindVessel(source,town,0,out var from,out var to,out var a,out var b,CanBoard);
        if (ship <= 0) return null;
        return new SeaPassage { Ship = ship, From = from.id, To = to.id, StartWater = a.tile_id,
            EndWater = b.tile_id, StartShore = first.tile_id, EndShore = last.tile_id };
    }

    private void ReleaseShip(SeaPassage route)
    {
        if (!ships.Remove(route.Ship)) return;
        if (route.Aboard && Person(route.Ship) is { } ship && ship.getSimpleComponent<Boat>() is { } boat &&
            boat.hasPassengers()) boat.unloadPassengers(Foot(ship) ?? ship.current_tile);
        route.Aboard = false;
    }

    private static bool Docked(Actor ship,WorldTile berth,SeaPassage route)
    {
        bool Here() => Foot(ship) is { } at && Toolbox.SquaredDistTile(at,berth) <= 1;
        if (Here())
        {
            if (ship.timer_action < 1) ship.makeWait(1);
            return true;
        }
        var trips = MainWorldActorTasks.Instance;
        if (!trips.Owns(ship))
            trips.TryJourney(ship,berth,false,_ => { },Here,() => Current.Chartered(route.Ship));
        return false;
    }

    /// <summary>仍用原工契的取料和签收。跨岛时多走一段港到港的行程，未靠岸不能开工。</summary>
    private static bool Cross(Association g,Lodge site,Industry floor,Actor bearer,bool home)
    {
        var route = floor.Cargo?.Voyage;
        if (route == null) return true;
        bool atWorkshop = route.Crossings == 1;
        if (!route.Aboard && atWorkshop != home) return true;
        WorldTile Tile(int id) => (uint)id < World.world.tiles_list.Length ? World.world.tiles_list[id] : null;
        bool Port(long id,long city) => World.world.buildings.get(id) is { } p &&
            p.asset.docks && p.isUsable() && !p.isUnderConstruction() && p.city?.id == city;
        var ship = Person(route.Ship);
        var boat = ship?.getSimpleComponent<Boat>();
        var start = Tile(home ? route.EndWater : route.StartWater);
        var end = Tile(home ? route.StartWater : route.EndWater);
        var shore = Tile(home ? route.EndShore : route.StartShore);
        var landing = Tile(home ? route.StartShore : route.EndShore);
        if (boat == null || ship.city?.id != floor.CustomerTown || !Port(route.From,floor.CustomerTown) ||
            !Port(route.To,site.City) || start?.Type.ocean != true || end?.Type.ocean != true ||
            !start.isSameIsland(end) || landing?.main_type.ground != true || landing.Type.block ||
            shore?.main_type.ground != true || route.Aboard != boat.hasPassenger(bearer))
        {
            Interrupt(g,site,floor,"舟港失联");
            return false;
        }
        if (!route.Aboard)
        {
            if (!(Gather(bearer,shore,floor,1,true) & Docked(ship,start,route)) ||
                boat.hasPassengers() || boat.taxi_request != null) return false;
            bearer.embarkInto(boat);
            route.Aboard = true;
            site.Last = bearer.getName() + (home ? " 携货归舟" : " 封匣渡海");
            return false;
        }
        if (!Docked(ship,end,route) || landing.isOnFire()) return false;
        boat.unloadPassengers(landing);
        route.Aboard = false;
        route.Crossings = home ? 2 : 1;
        site.Last = bearer.getName() + (home ? " 靠岸待签" : " 登岸赴坊");
        return false;
    }
}
