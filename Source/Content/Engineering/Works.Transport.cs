using System;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class Works
{
    internal long Launch(WorldTile site)
    {
        var worlds = ModClass.I.SubWorldManager;
        if (Room > 0 || Hand == null || !CanWork(Hand) || Store < 24 || Wear >= 60 ||
            !OpportunityWorld.Current.CanExpand(worlds,SettlementGenerator.Size) || !Site(Town,site,Buildings.Berth)) return 0;
        var dock = Construct(Town,site,Buildings.Berth,14,10);
        if (dock == null) return 0;
        long id = worlds.Create(SubWorldTemplates.Haven.id,new SubWorldAnchor(site.x,site.y),
            unchecked((int)dock.id),automatic:true);
        if (!worlds.TrySetEntrance(id,dock))
        {
            worlds.Destroy(id);
            dock.removeBuildingFinal();
            SettlementStock.Deposit(Town,"wood",14);
            SettlementStock.Deposit(Town,"stone",10);
            return 0;
        }
        var space = worlds.Get(id);
        space.Port = new MovingPort { Owner=Authority, Origin=dock.id, X=site.x, Y=site.y, Fuel=24, Next=12 };
        Store -= 24;
        return Room = id;
    }

    /// <summary>桥台只有四格宽，停靠的上层建筑更宽。选址同时给塔身、两处交通口和航道留白。</summary>
    private WorldTile Mooring(WorldTile previous)
    {
        var center = Base.current_tile;
        WorldTile best = null;
        int bestCost = int.MaxValue;
        // 只在能出资的月度建造请求上选址。优先横向错开十二格，避开前方屋顶。
        for (int dx=-17; dx<=17; dx++)
        for (int dy=-14; dy<=14; dy++)
        {
            if (dx*dx+dy*dy>18*18 || Math.Abs(dx)<10 && dy<11) continue;
            int x = center.x+dx, y = center.y+dy;
            if (x<6 || x>=MapBox.width-6 || y>=MapBox.height-16) continue;
            if (previous!=null && (Math.Abs(previous.x-x)<8 ||
                Mathf.Abs(previous.y-y)>10 || (previous.x-x)*(previous.x-x)+(previous.y-y)*(previous.y-y)>26*26)) continue;
            int cost = 2*Math.Abs(Math.Abs(dx)-12)+Math.Abs(dy);
            if (cost>=bestCost) continue;
            var tile = World.world.GetTile(x,y);
            if (!Site(Town,tile,Buildings.Berth)) continue;
            for (int i=-5; i<=5 && cost<bestCost; i+=2)
            for (int j=3; j<=14; j+=2)
                if (World.world.GetTile(x+i,y+j)?.building is { } b && !b.asset.flora) cost+=3;
            if (cost>=bestCost) continue;
            bestCost=cost;
            best=tile;
        }
        return best;
    }

    private void Transport(bool survey)
    {
        if (Room == 0)
        {
            if (survey && Hand != null && Arts.Any(a=>a.Proof==Hand.id && a.Trials>=2 && !a.Lost) && Store >= 48 &&
                SettlementStock.Available(Town,"wood")>=14 && SettlementStock.Available(Town,"stone")>=10)
                Launch(Mooring(null));
            return;
        }
        var space = ModClass.I.SubWorldManager.Worlds.FirstOrDefault(w=>w.InstanceId==Room);
        if (space?.Port is not { } port) { Room=0; return; }
        if (port.Moving || space.Clock.IsPaused || port.Owner != Authority) return;
        var dock = World.world.buildings.get(space.EntranceId);
        if (dock?.current_tile?.zone?.city != Town || !dock.isUsable()) return;
        int reach = Mathf.CeilToInt(Vector2.Distance(Base.current_tile.posV,dock.current_tile.posV));
        if (Hand!=null && port.Hull<90 && SettlementStock.Withdraw(Town,"stone",1)==1)
        {
            dock.changeHealth(Math.Max(1,dock.getMaxHealth()/4));
            port.Hull=Math.Min(100,port.Hull+25);
        }
        if (reach <= 18 && port.Fuel < 64 && Store > 12)
            Send(Math.Min(6,64-port.Fuel),reach,()=>{ port.Fuel=Math.Min(64,port.Fuel+6); return true; });
        if (survey && Hand != null && SettlementStock.Available(Town,"wood")>=4 &&
            SettlementStock.Available(Town,"stone")>=2 && !Town.buildings.Any(b=>b.asset==Buildings.Berth && b!=dock && b.isNormal()))
        {
            var spot = Mooring(dock.current_tile);
            if (spot != null)
                Construct(Town,spot,Buildings.Berth,4,2);
        }
    }
}
