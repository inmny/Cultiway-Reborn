using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Friflo.Engine.ECS;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.Content.Persistence;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Components;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.UI.CreatureInfoPages.ActorOverview;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>卷内只读图。每人只查一次邻居，收放后沿仍然打开的支系重新确定可见人物。</summary>
internal sealed class KinNetwork
{
    /// <summary>从当前人看向邻居的称谓。代差决定传承方向，同辈保持在同一代。</summary>
    internal readonly struct Link(long target, string role, string detail = null)
    {
        internal readonly long Target = target;
        internal readonly string Role = role, Detail = detail;
        internal int Group => Role switch
        {
            "Teacher" or "Student" or "Successor" => 1,
            "Parent" or "Child" or "Partner" or "Clan" or "ClanChief" or "ClanSteward" or "ClanHeir" => 2,
            _ => 3
        };
        /// <summary>逆向查询同一段关系时保持同样的键。</summary>
        internal (long Start, long End, int Group, bool Directed) Key(long source)
        {
            bool reverse = Direction < 0 || Direction == 0 && source > Target;
            return (reverse ? Target : source, reverse ? source : Target, Group, Direction != 0);
        }

        internal int Direction => Role switch
        {
            "Teacher" or "Parent" or "ClanChief" or "SectHead" or "SpiritKeeper" => -1,
            "Student" or "Successor" or "Child" or "ClanHeir" or "SpiritCompanion" => 1,
            _ => 0
        };
    }

    /// <summary>一个编号只占一处。资料在进入画面后读取，无需唤醒城册人物。</summary>
    internal sealed class Node(long id)
    {
        internal readonly long Id = id;
        internal string Name, Chapter, Detail, Role;
        internal Sprite Picture;
        internal Texture2D Owned;
        internal Fact Departure;
        internal int Year = int.MaxValue;
        internal string OldName;
        internal bool Gone => Departure != null;
        internal Vector2 Position;
        internal Node From;
        internal int Level, Depth, Group;
        /// <summary>大图里把末梢亲友放在所属人物周围，减少跨列长线。</summary>
        internal Node Cluster;
        internal List<Node> Leaves;
        internal Vector2 Offset;
        internal int Rings;
        internal List<Link> Links;
        internal bool Branch;
        internal readonly List<string> Roles = new();
        internal readonly List<Node> Neighbors = new();

        /// <summary>只有整条来路都是同一方向的亲子或师徒，才能相对卷主推断辈分。</summary>
        internal string Title()
        {
            if (Depth < 2 || Math.Abs(Level) != Depth || Group > 2) return Role;
            for (var person = this; person.From != null; person = person.From)
            {
                if (person.Group != Group || person.Roles.Count != 1) return Role;
                if (Group == 2 && person.Roles[0] is not ("Child" or "Parent")) return Role;
            }
            string key = (Group, Level) switch
            {
                (1, -2) => "KinGrandTeacher", (1, -3) => "KinElderTeacher", (1, 2) => "KinGrandPupil",
                (2, -2) => "KinGrandparent", (2, -3) => "KinGreatGrandparent",
                (2, 2) => "KinGrandchild", (2, 3) => "KinGreatGrandchild",
                (1, _) => Level > 0 ? "KinLaterPupil" : "KinEarlierTeacher",
                _ => Level > 0 ? "KinDescendant" : "KinAncestor"
            };
            return string.Format(T(key), Depth);
        }

        /// <summary>同人与中心有多个关系时，优先显示最短路径上的全部身份。</summary>
        internal void Describe()
        {
            if (Name == null)
            {
                var frame = Departure;
                if (frame == null && Year != int.MaxValue)
                    frame = WorldChronicle.Book.Memories(Id, Year)
                        .Where(f => f.Kind == "Portrait" && Chronicle.PersonId(f.Lead) == Id)
                        .OrderByDescending(f => f.At.Time).FirstOrDefault();
                if (frame != null)
                {
                    Name = People.PastName(Id, frame);
                    Picture = People.Portrait(Id, frame).Render(Id, out Owned);
                }
                else if (Year == int.MaxValue)
                {
                    var unit = World.world.units.get(Id);
                    if (unit != null && unit.isAlive())
                    {
                        Name = unit.getName();
                        Picture = ActorPortraitStage.Frame(unit) ?? unit.asset.getSpriteIcon();
                    }
                    else (Name, Picture) = PopulationRegister.Card(Id);
                }
                if (string.IsNullOrEmpty(Name)) Name = string.IsNullOrEmpty(OldName) ? null : OldName;
                Name ??= T("UnavailablePerson");
                Picture ??= UiResources.GetSprite("cultiway/icons/iconMasterApprentice");
            }
            Role ??= string.Join(" · ", Roles.Select(T));
        }
    }

    /// <summary>族谱和师承分别连线，同一条有向边从两端读取也只画一次。</summary>
    internal readonly struct Edge(Node start, Node end, int group, bool directed)
    {
        internal readonly Node Start = start, End = end;
        internal readonly int Group = group;
        internal readonly bool Directed = directed;
    }

    internal readonly Node Root;
    internal readonly List<Node> Nodes = new();
    internal readonly List<Edge> Edges = new();
    internal readonly HashSet<long> Expanded = new();
    internal Rect Bounds;
    internal int Filter;
    private readonly int until;
    private readonly Dictionary<long, Node> known = new();
    private readonly PopulationRegister.Descendants family = new();
    private readonly HashSet<(long, long, int, bool)> lines = new();
    private readonly HashSet<long> reached = new();

    /// <summary>只读当前人的一圈作为初始视图。</summary>
    internal KinNetwork(long id, int year = int.MaxValue)
    {
        until = year;
        Root = new Node(id) { Year = year, Departure = People.Departure(id,year) };
        Root.Describe();
        known.Add(id, Root);
        Read(Root);
    }

    /// <summary>只回收自己从留影创建的图片，原版缓存由游戏持有。</summary>
    internal void Release()
    {
        foreach (var node in known.Values)
            if (node.Owned != null)
            {
                UnityEngine.Object.Destroy(node.Picture);
                UnityEngine.Object.Destroy(node.Owned);
            }
    }

    /// <summary>打开节点时保存这一圈的完整关系。筛选和重复展开只用缓存。</summary>
    private List<Link> Read(Node node)
    {
        if (node.Links != null) return node.Links;
        var links = node.Links = new List<Link>();
        Query(node, links);
        links.Sort((a, b) =>
        {
            int order = a.Group.CompareTo(b.Group);
            if (order == 0) order = a.Direction.CompareTo(b.Direction);
            return order != 0 ? order : a.Target.CompareTo(b.Target);
        });
        return links;
    }

    /// <summary>师徒查两向关系，血缘读原版和城册。只问有无新分支时，遇到第一条未展示的边即返回。</summary>
    private bool Query(Node node, List<Link> output)
    {
        bool probe = output == null;
        var actor = World.world.units.get(node.Id);
        if (actor != null && !actor.isAlive()) actor = null;
        foreach (var link in People.FormerRelations(node.Id, until))
        {
            if (Filter != 0 && probe && new Link(link.Other,link.Role).Group != Filter) continue;
            if (Add(link.Other,link.Role,pastName:link.Name)) return true;
        }
        if (until != int.MaxValue) return false;
        ActorExtend owner = null;
        actor?.TryGetExtend(out owner);
        var entity = owner?.E ?? WorldObjectSaveService.Holder(node.Id);
        if (!entity.IsNull && (!probe || Filter == 0 || Filter == 1))
        {
            var masters = entity.GetRelations<MasterApprenticeRelation>();
            for (int i = 0; i < masters.Length; i++)
            {
                var link = masters[i];
                if (!link.Master.IsNull && Add(WorldObjectSaveService.PersonId(link.Master), "Teacher", Transmission(link))) return true;
            }
            foreach (var pupil in entity.GetIncomingLinks<MasterApprenticeRelation>().Entities)
                if (pupil.TryGetRelation<MasterApprenticeRelation, Entity>(entity, out var link) &&
                    Add(WorldObjectSaveService.PersonId(pupil), link.IsSuccessor ? "Successor" : "Student", Transmission(link))) return true;
        }
        if (!probe || Filter == 0 || Filter == 2)
        {
            var parents = actor != null ? (actor.data.parent_id_1, actor.data.parent_id_2) : PopulationRegister.ParentsOf(node.Id);
            if (Add(parents.Item1, "Parent") || Add(parents.Item2, "Parent")) return true;
            if (Add(actor?.lover?.id ?? PopulationRegister.SpouseOf(node.Id), "Partner")) return true;
            foreach (long child in family.Children(node.Id)) if (Add(child, "Child")) return true;
        }
        if ((!probe || Filter == 0 || Filter == 3) && actor != null && YaoBeasts.SpiritBond.Other(actor) is { } partner &&
            Add(partner.id, YaoBeasts.SpiritBond.IsKeeper(actor) ? "SpiritCompanion" : "SpiritKeeper")) return true;
        if (!node.Gone && node == Root && owner?.sect != null)
        {
            Organization(-1, owner.sect.name, "Sect", "iconSect", nameof(SectPage));
            Add(owner.sect.GetLeaderActor()?.id ?? owner.sect.data.LeaderActorID, "SectHead");
        }
        if (node == Root && actor?.clan != null)
        {
            Organization(-2, actor.clan.name, "Clan", "cultilog/log_cat_sect", nameof(ForcePage));
            var steward = ClanLineage.Steward(actor.clan);
            if (steward != null) Add(steward.id, steward == actor.clan.getChief() ? "ClanChief" : "ClanSteward");
            if (ClanLineage.Successor(actor.clan) is { } heir) Add(heir.id, "ClanHeir");
        }
        return false;

        string Transmission(MasterApprenticeRelation relation) => probe ? null : string.Format(T("Transmission"),
            relation.TransferredCultibookCount, relation.TransferredSkillCount);
        bool Add(long id, string role, string detail = null, string pastName = null)
        {
            if (id <= 0 || id == node.Id) return false;
            var link = new Link(id, role, detail);
            if (probe && lines.Contains(link.Key(node.Id))) return false;
            if (!known.ContainsKey(id))
            {
                var departed = World.world.units.get(id)?.isAlive() == true ? null : People.Departure(id,until);
                if (departed == null && World.world.units.get(id)?.isAlive() != true && !PopulationRegister.InDirectory(id) && string.IsNullOrEmpty(pastName) && until == int.MaxValue) return false;
                if (!probe) known.Add(id, new Node(id) { Year = until, Departure = departed, OldName = pastName });
            }
            output?.Add(link);
            return probe;
        }
        void Organization(long id, string name, string role, string icon, string chapter)
        {
            known.Add(id, new Node(id) { Name = name, Chapter = chapter, Picture = UiResources.GetSprite("cultiway/icons/" + icon) });
            output.Add(new Link(id, role));
        }
    }

    /// <summary>共同后辈两侧都已经展开时不再显示无效加号。</summary>
    private bool HasBranch(Node node)
    {
        if (node.Id <= 0 || node == Root) return false;
        if (Expanded.Contains(node.Id)) return true;
        if (node.Links == null) return Query(node, null);
        foreach (var link in node.Links)
            if ((Filter == 0 || link.Group == Filter) && !lines.Contains(link.Key(node.Id))) return true;
        return false;
    }

    /// <summary>打开当前一层。大图一次最多查一批，下一次从未查的同层节点接续。</summary>
    internal void Next()
    {
        int count = 0, depth = 0;
        foreach (var node in Nodes)
        {
            if (Expanded.Contains(node.Id) || !node.Branch) continue;
            if (count > 0 && node.Depth > depth) break;
            depth = node.Depth;
            Expanded.Add(node.Id);
            if (++count == 48) break;
        }
    }

    /// <summary>收起一支后只移除没有其他路径的后辈，互拜、双亲和跨支连线都由编号去重。</summary>
    internal void Build()
    {
        Nodes.Clear();
        Edges.Clear();
        lines.Clear();
        reached.Clear();
        Expanded.Add(Root.Id);
        Visit(Root, null, default);
        for (int i = 0; i < Nodes.Count; i++)
        {
            var source = Nodes[i];
            if (!Expanded.Contains(source.Id)) continue;
            foreach (var link in Read(source))
            {
                if (Filter != 0 && link.Group != Filter) continue;
                var other = known[link.Target];
                if (!reached.Contains(other.Id)) Visit(other, source, link);
                if (other.From == source && !other.Roles.Contains(link.Role)) other.Roles.Add(link.Role);
                var key = link.Key(source.Id);
                if (other.From == source && other.Detail == null) other.Detail = link.Detail;
                if (!lines.Add(key)) continue;
                var a = known[key.Start];
                var b = known[key.End];
                Edges.Add(new Edge(a, b, link.Group, key.Directed));
                a.Neighbors.Add(b);
                b.Neighbors.Add(a);
            }
        }
        Expanded.IntersectWith(reached);
        foreach (var node in Nodes) node.Branch = HasBranch(node);
        Arrange();
    }

    /// <summary>离中心最近的路径决定称谓和代际，后续路径仍保留连线。</summary>
    private void Visit(Node node, Node source, Link link)
    {
        reached.Add(node.Id);
        Nodes.Add(node);
        node.From = source;
        node.Roles.Clear();
        node.Neighbors.Clear();
        node.Role = null;
        node.Cluster = null;
        node.Leaves?.Clear();
        node.Rings = 0;
        node.Detail = link.Detail;
        node.Group = link.Group;
        node.Level = source == null ? 0 : source.Level + link.Direction;
        node.Depth = source == null ? 0 : source.Depth + 1;
    }

    /// <summary>当一代容纳不下时，在各自的父辈周围布置末梢。按圈增加容量，同圈错开方位。</summary>
    private void GatherLeaves()
    {
        foreach (var node in Nodes)
        {
            if (node.From == null || node.Neighbors.Any(other => other.From == node)) continue;
            (node.From.Leaves ??= new List<Node>()).Add(node);
        }
        foreach (var parent in Nodes)
        {
            var leaves = parent.Leaves;
            if (leaves == null || leaves.Count < 4) continue;
            int offset = 0;
            while (offset < leaves.Count)
            {
                int ring = ++parent.Rings;
                int amount = Math.Min(6 * ring, leaves.Count - offset);
                float turn = (ring % 2 == 0 ? .5f : 0) + .12f * (parent.Id % 5);
                for (int i = 0; i < amount; i++)
                {
                    var leaf = leaves[offset++];
                    float angle = (i + turn) * (2 * Mathf.PI / amount);
                    leaf.Cluster = parent;
                    leaf.Offset = new Vector2(Mathf.Cos(angle) * 81, Mathf.Sin(angle) * 61) * ring;
                }
            }
        }
    }

    /// <summary>左为前辈，右为后辈。按邻居重心排序减少交叉，宽代按人数折列。</summary>
    private void Arrange()
    {
        if (Nodes.Count > 18) GatherLeaves();
        var layers = Nodes.Where(n => n.Cluster == null).GroupBy(n => n.Level).OrderBy(group => group.Key)
            .Select(group => group.ToList()).ToArray();
        foreach (var layer in layers)
            for (int i = 0; i < layer.Count; i++) layer[i].Position = new Vector2(0, i - (layer.Count - 1) * .5f);
        foreach (var layer in layers) Order(layer, -1);
        for (int i = layers.Length - 1; i >= 0; i--) Order(layers[i], 1);
        int rows = Mathf.Max(3, Mathf.CeilToInt(Mathf.Sqrt(layers.Sum(l => l.Count) * .65f)));
        float x = 0;
        foreach (var layer in layers)
        {
            int rings = layer.Max(n => n.Rings);
            float pad = rings * 81;
            int rowLimit = rings == 0 ? rows : Mathf.Max(2, Mathf.RoundToInt(Mathf.Sqrt(layer.Count * .5f)));
            int columns = (layer.Count + rowLimit - 1) / rowLimit;
            int height = (layer.Count + columns - 1) / columns;
            bool centre = layer[0].Level == 0;
            if (centre)
            {
                layer.Remove(Root);
                layer.Insert(layer.Count / 2, Root);
            }
            x += pad;
            for (int i = 0; i < layer.Count; i++)
            {
                int column = i / height;
                int n = Math.Min(height, layer.Count - column * height);
                float y = ((n - 1) * .5f - i % height) * ((centre ? 71 : 55) + rings * 122);
                if (rings > 0 && column % 2 == 1) y += rings * 28;
                float bend = n == 3 && columns == 1 && rings == 0 ? (1 - Mathf.Abs(y) / 55) * Math.Sign(layer[i].Level) * 13 : 0;
                layer[i].Position = new Vector2(x + column * (93 + 2 * pad) + bend, y);
            }
            x += 111 + pad + (columns - 1) * (93 + 2 * pad);
        }
        var offset = Root.Position;
        var min = Vector2.zero;
        var max = Vector2.zero;
        foreach (var node in Nodes)
        {
            // 广度优先顺序保证所属节点已经换算到卷主坐标。
            node.Position = node.Cluster == null ? node.Position - offset : node.Cluster.Position + node.Offset;
            min = Vector2.Min(min, node.Position);
            max = Vector2.Max(max, node.Position);
        }
        Bounds = Rect.MinMaxRect(min.x - 45, min.y - 30, max.x + 45, max.y + 30);
    }

    /// <summary>每条边只参加相邻两层的排序，编号用于稳定同权重顺序。</summary>
    private static void Order(List<Node> layer, int side)
    {
        foreach (var node in layer)
        {
            float total = 0;
            int count = 0;
            foreach (var other in node.Neighbors)
                if (other.Cluster == null && Math.Sign(other.Level - node.Level) == side) { total += other.Position.y; count++; }
            if (count > 0) node.Position = new Vector2(0, total / count);
        }
        layer.Sort((a, b) =>
        {
            int order = a.Position.y.CompareTo(b.Position.y);
            return order != 0 ? order : a.Id.CompareTo(b.Id);
        });
    }
}
