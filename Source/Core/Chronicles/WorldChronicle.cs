using System.Collections.Generic;
using Cultiway.Core.Persistence;
using Cultiway.Utils.Extension;

namespace Cultiway.Core.Chronicles;

/// <summary>随主存档交接史册。局部世界仅通过真实来访者和已提交结果记事。</summary>
public static class WorldChronicle
{
    public static Chronicle Book { get; private set; } = new();

    internal static void Initialize(WorldSaveCoordinator saves)
    {
        saves.World.Register(new SaveSection<MapBox, ChronicleArchive>("chronicles", "世界史册", 1,
            _ => Book.Capture(saves.Blocks), (_, data) => Book = Chronicle.Restore(data, saves.Blocks))
        { BeforeActors = true });
        saves.WorldCleared += () =>
        {
            Book.ReleaseArchives();
            Book = new Chronicle();
        };
    }

    public static string Person(long id) => "actor:" + id;
    internal static bool Active => World.world?.map_stats != null && ModClass.I?.WorldSaves != null &&
        !(ModClass.I.WorldSaves.Restoring && SmoothLoader.isLoading());
    internal static bool CanWrite(Actor actor) => Active && actor?.data != null && actor.asset?.skip_save == false;
    internal static Witness ActorRef(Actor actor, string role = "")
    {
        string name = actor.data.name;
        if (string.IsNullOrWhiteSpace(name) && actor.asset?.name_locale is { Length: > 0 } key)
            name = NeoModLoader.General.LM.Has(key) ? NeoModLoader.General.LM.Get(key) : "";
        return new Witness(Person(actor.id), name, role);
    }

    public static HistoryStamp Stamp(Actor actor)
    {
        double time = World.world.getCurWorldTime();
        var worlds = ModClass.I.SubWorldManager;
        if (actor?.data != null && worlds != null && worlds.TryHistoryPlace(actor, out long space, out int x, out int y))
            return new HistoryStamp(time, WorldCalendar.Year(time), space, worlds.TimeOf(actor), x, y);
        return new HistoryStamp(time, WorldCalendar.Year(time), 0, time, actor?.current_tile?.x ?? -1, actor?.current_tile?.y ?? -1);
    }

    internal static Witness Place(long space)
    {
        var runtime = ModClass.I.SubWorldManager.Get(space);
        string name = runtime.Settlement?.Name ?? ("Cultiway.SubWorld.Purpose." + runtime.Purpose).Localize();
        return new Witness("space:" + space, name, "place");
    }

    internal static void Travel(Actor actor, string kind, HistoryStamp? departure = null)
    {
        if (!CanWrite(actor)) return;
        var stamp = departure ?? Stamp(actor);
        if (stamp.Space > 0) Book.Append(new Fact(stamp, kind, new[] { ActorRef(actor), Place(stamp.Space) },
            process: $"visit/{actor.id}/{stamp.Space}"));
    }

    /// <summary>取当时关系，家乡与实际发生地点分开。</summary>
    internal static List<Witness> Context(Actor actor)
    {
        var parties = new List<Witness>(6) { ActorRef(actor) };
        if (actor.clan?.data != null) parties.Add(new Witness("clan:" + actor.clan.id, actor.clan.name, "clan"));
        if (actor.TryGetExtend(out var owner) && owner.sect?.data != null)
            parties.Add(new Witness("sect:" + owner.sect.id, owner.sect.name, "sect"));
        if (ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out long space, out _) == true)
            parties.Add(Place(space));
        else if (actor.current_tile?.zone?.city is { } city)
            parties.Add(new Witness("city:" + city.id, city.name, "place"));
        return parties;
    }
}
