using System.Collections.Generic;
using Cultiway.Core.Combat;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellFieldIndex
{
    /// <summary>实体屏障仍由原弹道系统承力。护域只保护脚点的移动和回气，不再次抵消伤害。</summary>
    private sealed class Shelter(WorldSpellCast cast, Actor person, float radius)
    {
        internal readonly WorldSpellCast Source = cast;
        internal readonly Actor Bearer = person;
        internal readonly long Who = person.id;
        internal readonly float Reach = radius;
        internal Vector2Int Block;
        internal Vector2 At;
        internal double Last;
        internal float Left;
    }

    /// <summary>按本场八格小区登记。只随护持者越界移动，不为所有人物分配索引。</summary>
    private readonly Dictionary<Vector2Int, List<Shelter>> screens = new();

    private static Vector2Int Block(Vector2 point) =>
        new(Mathf.FloorToInt(point.x / BlockSize), Mathf.FloorToInt(point.y / BlockSize));

    /// <summary>实物释放时才登记，断供立刻撤下。随身范围有上限，原地留下的实体护面仍按原方向挡弹。</summary>
    internal void Guard(WorldSpellCast cast, Actor actor, float scale)
    {
        var front = new Shelter(cast, actor, Mathf.Min(4, 1.65f + scale));
        bool placed = false;
        void Remove()
        {
            if (!placed || !screens.TryGetValue(front.Block, out var group)) return;
            group.Remove(front);
            if (group.Count == 0) screens.Remove(front.Block);
            placed = false;
        }
        void Move()
        {
            front.At = cast.LocalCaster?.Foot ?? SpatialActorPose.Foot(actor);
            var block = Block(front.At);
            if (placed && front.Block == block) return;
            Remove();
            front.Block = block;
            if (!screens.TryGetValue(block, out var group)) screens.Add(block, group = new());
            group.Add(front);
            placed = true;
        }
        var keep = cast.Sustain;
        bool opened = false;
        cast.OnReleased += _ => { opened = true; Move(); };
        cast.Sustain = age =>
        {
            if (keep?.Invoke(age) == false)
            {
                if (opened && actor.data?.id == front.Who) Domains.Lesson(actor, false);
                Remove();
                return false;
            }
            if (opened) Move();
            return true;
        };
        cast.OnEnded += Remove;
    }

    /// <summary>只选覆盖脚点且仍同场的最强一处，防止一人因重叠护域重复免疫。</summary>
    private Shelter Cover(Actor actor, Vector2 at)
    {
        if (screens.Count == 0 || actor?.data == null) return null;
        var key = Block(at);
        Shelter best = null;
        float margin = 0;
        for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                if (!screens.TryGetValue(key + new Vector2Int(x, y), out var group)) continue;
                foreach (var node in group)
                {
                    var owner = node.Bearer;
                    if (node.Source.Ended || owner.data?.id != node.Who || !owner.isAlive() ||
                        CombatControl.BlocksCast(owner) || (node.Source.Local == null ?
                        ModClass.I.SubWorldManager.IsAway(owner) : node.Source.Local.FindPerson(owner.id) != node.Source.LocalCaster)) continue;
                    float gap = node.Reach - Vector2.Distance(at, node.At);
                    if (gap <= margin) continue;
                    if (node.Source.Local is { } scene ? scene.FindPerson(actor.id) is not { Alive: true } body ||
                        !body.Allied(node.Source.LocalCaster) : owner.kingdom != actor.kingdom) continue;
                    best = node;
                    margin = gap;
                }
            }
        return best;
    }

    /// <summary>控制只在实际入域时比较。每半秒的承压由所有受护者共用，超额者沿原入口受控。</summary>
    internal bool Hold(WorldSpellCast attack, long target, Vector2 at)
    {
        if (screens.Count == 0) return false;
        var actor = attack.ContactPerson(target);
        var node = Cover(actor, at);
        if (node == null) return false;
        double now = attack.Now;
        if (node.Last == 0 || now - node.Last >= .5)
        {
            node.Left = node.Reach;
            node.Last = now;
        }
        float need = Mathf.Max(.5f, attack.EffectScale);
        if (need > node.Left || !Vigor.Spend(node.Bearer.GetExtend(), need)) return false;
        node.Left -= need;
        Domains.Lesson(node.Bearer, true);
        VigorArt.Show(actor, Vigor.Use.Screen, .53f, Mathf.Sign(attack.OrderedPoint.x - at.x));
        return true;
    }

    /// <summary>友方回气与敌方压制只比较当前覆盖，不按重叠数连乘。</summary>
    internal static float Recovery(Actor actor)
    {
        var local = ModClass.I.SubWorldManager.Locate(actor, out var space, out var foot);
        var index = local ? space.Combat?.Scene?.Casts.Fields : Main;
        if (index == null || index.blocks.Count == 0) return 1;
        Vector2 point = local ? (Vector2)foot : actor.current_position;
        if (!index.blocks.TryGetValue(Block(point), out var cells)) return 1;
        bool restore = false, press = false;
        foreach (var cell in cells)
        {
            if (!cell.Active || !cell.Field.HasCellAt(point)) continue;
            float cost = cell.CostFor(actor);
            if (cost < 0) restore = true;
            if (cost > 0) press = true;
        }
        if (press && index.Cover(actor, point) != null) press = false;
        return 1 + (restore ? .25f : 0) - (press ? .25f : 0);
    }
}
