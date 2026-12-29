using System;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>主动功课只定义谁可以试、怎样取景和如何理解已付清的一段。选址、取灵和悟篇共用原入口。</summary>
internal abstract class PracticeCourse(string key, PracticeLine line, PracticeEvent source, Func<ActorTrait> trait)
{
    internal readonly string Key = key;
    internal readonly PracticeLine Line = line;
    internal readonly PracticeEvent SourceEvent = source;
    internal virtual bool Independent => false;
    protected virtual bool Interested(ActorExtend owner) => trait != null && owner.Base.hasTrait(trait().id);
    internal static CultivateMethodAsset First(ActorExtend owner)
    {
        if (!GeneralSettings.EnableCultibookSystems || owner?.Base?.asset?.civ != true || !owner.HasCultisys<Xian>()) return null;
        foreach (var method in CultivateMethods.Openings)
            if (method.Course.Interested(owner)) return method;
        return null;
    }

    internal virtual WorldTile Site(ActorExtend owner, CultivateMethodAsset method) =>
        CultivationEnvironmentService.ResolveSite(owner, method);
    internal virtual float Available(ActorExtend owner) => float.PositiveInfinity;
    internal virtual int Source(WorldTile tile) => 0;
    /// <summary>九日三候。前后快慢相抵，整段和分段按同一条曲线积分。</summary>
    internal static float Cycle(double first, double days, double opening)
    {
        if (!(days > 0)) return 0;
        static double Total(double t, double adjustment)
        {
            double part = t % 9;
            return t + adjustment * (Math.Min(3, part) - Math.Max(0, part - 6));
        }
        return (float)((Total(first + days, opening) - Total(first, opening)) / days);
    }

    internal virtual float Window(ActorExtend owner, string method, float days) => 1;
    internal abstract bool Proven(in CultivationPracticeState state);
    internal abstract void Receive(ActorExtend owner, CultivateMethodAsset method, double days, float gain, int source);
}

/// <summary>亲证过的取舍可以反复推演。再练增加实际行功，不能重复证明当年的得失。</summary>
internal sealed class ReflectionCourse() : PracticeCourse("Cultiway.Weighing", PracticeLine.Balance, PracticeEvent.Reflect, null)
{
    protected override bool Interested(ActorExtend owner) => WayInsight.Read(owner)?.Sources > 0;
    internal override bool Proven(in CultivationPracticeState state) => state.inquiry?.Sources > 0;
    internal override void Receive(ActorExtend owner, CultivateMethodAsset method, double days, float gain, int source)
    {
        var note = WayInsight.Write(owner);
        note.Review += days;
        note.Received += gain;
        Systems.Render.RealmDisplayRenderSystem.Exert(owner.Base);
    }
}

/// <summary>同一落脚处只能听六日地脉。新地点必须在当前世界内走出三格，隔界不计算路程。</summary>
internal sealed class JourneyCourse() : PracticeCourse("Cultiway.Pilgrimage", PracticeLine.Footpath, PracticeEvent.Journey,
    () => ActorTraits.Wanderer)
{
    internal override bool Independent => true;
    internal override bool Proven(in CultivationPracticeState state) => state.inquiry?.Legs >= 2;

    private static (long space,int x,int y) Place(ActorExtend owner)
    {
        var worlds = ModClass.I.SubWorldManager;
        if (worlds.Locate(owner.Base, out var room, out var at)) return (room.InstanceId,(int)at.x,(int)at.y);
        var tile = owner.Base.current_tile;
        return (0,tile.x,tile.y);
    }

    internal static bool Far(int x, int y, int a, int b) => (x-a)*(x-a)+(y-b)*(y-b)>=9;

    internal override float Available(ActorExtend owner)
    {
        var note = WayInsight.Read(owner);
        if (note == null || note.Journey == 0) return 6;
        var here = Place(owner);
        if (here.space != note.Space || Far(here.x,here.y,note.X,note.Y)) return 6;
        return (float)Math.Max(0, 6 - note.Stay);
    }

    internal override WorldTile Site(ActorExtend owner, CultivateMethodAsset method)
    {
        var from = owner.Base.current_tile;
        if (Available(owner) > .0001f && CultivationEnvironmentService.CanMeditateOutside(owner.Base,from) &&
            WorldWakanService.GetClean(from.tile_id)>0) return from;
        var note = WayInsight.Read(owner);
        // 从上次实际停留处向外选，避免站在两格之间反复计算一程。
        int first = (int)((owner.Base.id + (note?.Legs ?? 0) * 3) % 8);
        for (int i=0;i<16;i++)
        {
            var dir = from.neighboursAll[(first+i)%from.neighboursAll.Length];
            if (dir == null) continue;
            int steps = i<8 ? 4 : 6;
            var tile = World.world.GetTile(from.x+(dir.x-from.x)*steps,from.y+(dir.y-from.y)*steps);
            if (tile == null || !CultivationEnvironmentService.CanMeditateOutside(owner.Base,tile) ||
                note is { Journey: > 0, Space: 0 } && !Far(tile.x,tile.y,note.X,note.Y) ||
                WorldWakanService.GetClean(tile.tile_id)<=0) continue;
            return tile;
        }
        return null;
    }

    internal override void Receive(ActorExtend owner, CultivateMethodAsset method, double days, float gain, int source)
    {
        var here = Place(owner);
        var note = WayInsight.Write(owner);
        if (note.Journey == 0 || note.Space != here.space || Far(here.x,here.y,note.X,note.Y))
        {
            if (note.Journey > 0 && note.Space == here.space)
            {
                note.Legs++;
                ResultArt.Show(PracticeArt.Waypoint,owner.Base);
            }
            note.Space = here.space;
            note.X = here.x;
            note.Y = here.y;
            note.Stay = 0;
        }
        note.Stay += days;
        note.Journey += days;
        note.Received += gain;
        Systems.Render.RealmDisplayRenderSystem.Exert(owner.Base);
    }
}
