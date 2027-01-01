using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Skills;
using Cultiway.Content.SubWorlds;
using Cultiway.Content.VillageMilitary;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.CollectiveProjects;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>同场的协同行动。发起者只决定目的，参加者按自己的动作和装备认领位置。</summary>
internal sealed partial class Concord
{
    /// <summary>全局只有正在参加的人占位。所有登记、扣费和释放均在世界线程，后台规划只给行动意向。</summary>
    private static readonly Dictionary<long, Concord> hands = new();
    private static readonly List<Concord> live = new();
    private static readonly Queue<(long Caller, long Foe, long World, bool Called)> offers = new();
    private static readonly HashSet<long> pending = new();
    private const string Rest = "cw.concord.rest", Reserve = "cw.concord.reserve";
    /// <summary>主角、对手、原队和出手时的场地。换界后原场绝不跟随。</summary>
    private readonly Actor leader, foe;
    private readonly VillageSquad squad;
    private readonly SubWorldRuntime space;
    private readonly Vector2 anchor;
    private readonly string model;
    private readonly List<Actor> team = new();
    private readonly List<Actor> waiting = new();
    private readonly Dictionary<long, long> weapons = new();
    private readonly HashSet<long> contributors = new();
    /// <summary>下次检查的当地时刻，已送达的能量和已经完成的轮次。</summary>
    private double due, expires;
    private int beat;
    /// <summary>城市工程继续持有原始地块权限、执行凭据和超时处理。</summary>
    private ActiveAbilityTarget? work;
    private Action failed;
    private int stages = 3;
    private readonly long chief, objective;
    private bool finished;
    internal int Delivered, Substitutions, Stored, Released, Hits, Guards, Shots, Charges;
    internal bool Restricted;
    internal string Result = "集合";
    internal bool Finished => finished;

    private Concord(Actor caller, Actor target, VillageSquad company, string spell)
    {
        leader = caller;
        chief = caller.id;
        objective = target?.id ?? 0;
        foe = target;
        squad = company;
        model = spell;
        ModClass.I.SubWorldManager.Locate(caller, out space, out _);
        anchor = Foot(caller);
        due = Now + .45;
        expires = Now + 8;
    }

    private double Now => space?.Clock.LocalTime ?? World.world.getCurWorldTime();
    private static long WorldOf(Actor a) => ModClass.I.SubWorldManager.TryGetVisitor(a.id, out long id, out _) ? id : 0;
    internal static bool Occupied(Actor a) => hands.Count != 0 && a?.data != null && hands.ContainsKey(a.id);
    private Vector2 Foot(Actor a) => space == null ? a.current_position :
        space.Combat.Scene.FindPerson(a.id).Foot;
    private bool Present(Actor a) => a?.data != null && a.isAlive() &&
        (space == null ? !a.isInsideSomething() && !ModClass.I.SubWorldManager.IsAway(a) :
            space.Combat?.Scene?.FindPerson(a.id) is { Alive: true } body && body.Person == a && WorldOf(a) == space.InstanceId);
    private bool Ally(Actor a) => space == null ? a.kingdom == leader.kingdom :
        space.Combat.Scene.FindPerson(a.id).Allied(space.Combat.Scene.FindPerson(leader.id));

    /// <summary>受击只发邀请，不在伤害回调里修改施法或动作集合。</summary>
    internal static void Offer(ActorExtend owner, BaseSimObject attacker, float damage)
    {
        if (damage <= 0 || attacker is not Actor target || offers.Count >= 96 || Occupied(owner.Base) ||
            !(owner.TryGetComponent(out Magic mage) && mage.level >= 4 ||
              owner.TryGetComponent(out Knight k) && k.level >= 3 && VillageMilitaryService.SquadOf(owner.Base) != null)) return;
        var actor = owner.Base;
        actor.data.get(Rest, out float after, 0);
        if (after > World.world.getCurWorldTime() || !pending.Add(actor.id)) return;
        offers.Enqueue((actor.id, target.id, WorldOf(actor),false));
    }

    /// <summary>命中后方可发出军令。散骑可以就地结阵，已经入伍者服从原来的编制。</summary>
    internal static void Signal(Actor actor,Actor enemy)
    {
        if(actor?.data==null||enemy?.data==null||!actor.isAlive()||!enemy.isAlive()||offers.Count>=96||
            Occupied(actor)||WorldOf(actor)!=WorldOf(enemy)||!pending.Add(actor.id))return;
        offers.Enqueue((actor.id,enemy.id,WorldOf(actor),true));
    }

    /// <summary>按小队和法术的真实来源挑选。没有目标、跨界、没有足够岗位时不付款。</summary>
    internal static Concord Start(Actor actor, Actor enemy, string spell) => Form(actor,enemy,spell,false);

    private static Concord Form(Actor actor,Actor enemy,string spell,bool called)
    {
        if (actor?.data == null || enemy?.data == null || actor == enemy || actor.kingdom == null ||
            !actor.isAlive() || !enemy.isAlive() || WorldOf(actor) != WorldOf(enemy) || Occupied(actor) ||
            live.Count >= 48 || CombatControl.BlocksCast(actor)) return null;
        var owner = actor.GetExtend();
        var group = VillageMilitaryService.SquadOf(actor);
        bool mage = owner.TryGetComponent(out Magic magic) && magic.level >= 4;
        if (!called && spell == null && mage && (group == null || !owner.HasCultisys<Knight>()))
            spell = LearnedSpellV4Abilities.ReadRecipes(owner, true).OrderBy(s => s, StringComparer.Ordinal)
                .Take(32).FirstOrDefault(Eligible);
        if (spell != null && MagicSpellProgressionService.CurrentTrial(owner) is { IsNull: false } trial &&
            trial.GetComponent<SkillContainer>().SkillEntityAssetID == spell) return null;
        if (spell == null ? !called && group == null || !owner.HasCultisys<Knight>() :
            !mage || !Eligible(spell) || !LearnedSpellV4Abilities.ReadRecipes(owner, true).Contains(spell)) return null;
        if (WorldOf(actor) != 0 && (!ModClass.I.SubWorldManager.Locate(actor, out var place, out _) ||
            place.Combat?.Scene?.FindPerson(actor.id) == null)) return null;
        var plan = new Concord(actor, enemy, group, spell);
        if (!plan.Present(actor) || !plan.Present(enemy) || plan.Ally(enemy) ||
            plan.space == null && actor.kingdom.isEnemy(enemy.kingdom) != true && actor.attack_target != enemy &&
            enemy.attack_target != actor || (plan.Foot(enemy) - plan.anchor).sqrMagnitude > 24 * 24) return null;
        if (!plan.Available(actor) || spell != null && !plan.ReadyToLead(owner)) return null;
        plan.Gather();
        if (plan.team.Count < 2) { plan.Close("缺少同伴"); return null; }
        if (spell != null)
        {
            var recipe = SpellV4Catalog.RecipeFor(spell);
            float exposure = Mathf.Max(1, recipe.Radius) * Mathf.Max(1, recipe.Duration) * plan.team.Count;
            plan.Restricted = exposure >= 28 || recipe.UpfrontCost * plan.team.Count >= 48;
            if (plan.Restricted) plan.stages = 5;
            if (plan.Restricted && !plan.Authorized())
            {
                actor.data.set("cw.concord.refused", spell);
                plan.Close("大范围施法未获军令");
                return null;
            }
        }
        live.Add(plan);
        return plan;

        bool Eligible(string id) => SpellV4Catalog.RecipeFor(id) is { } r && SpellPort.InScene(r) &&
            !r.CloseStrike && !WorldSpellCast.FriendlyTarget(r) && SpellV4Catalog.TryGet(id, out var definition) &&
            !definition.PayOnEffect && definition.Cost > 0 && LearnedSpellV4Abilities.AttackShape(id) != null;
    }

    private bool Authorized() => space != null || leader.current_tile?.zone?.city?.kingdom != leader.kingdom ||
        VillageMilitaryService.SquadOf(leader) != null;

    /// <summary>大范围民用工程可借附近的空闲施法者分段施力，工程仍负责地块许可与结果验收。</summary>
    internal static bool Assist(ActorExtend owner, ActiveAbilityHandle ability, ActiveAbilityTarget target, Action cancel)
    {
        if (live.Count >= 48 || !owner.TryGetComponent(out Magic mage) || mage.level < 4 ||
            ability.Source.IsNull || !LearnedSpellV4Abilities.IsMagicRecipe(ability.Source) ||
            !LearnedSpellV4Abilities.ReadRecipes(owner, true).Contains(ability.EntryId) ||
            MagicSpellProgressionService.Draft(owner, ability.Source) ||
            owner.Base.has_attack_target || ModClass.I.SubWorldManager.IsAway(owner.Base)) return false;
        var plan = new Concord(owner.Base, null, null, ability.EntryId) { work = target, stages = 5 };
        if (!plan.Available(owner.Base)) return false;
        plan.Gather();
        if (plan.team.Count < 2) { plan.Close("独立作业"); return false; }
        plan.failed = cancel;
        live.Add(plan);
        return true;
    }

    /// <summary>记录实际在场小组和少量候补。候补未就位前不占手。</summary>
    private void Gather()
    {
        Join(leader);
        foreach (var candidate in Neighbours())
        {
            if (candidate == leader || !Available(candidate)) continue;
            if (team.Count < (model == null ? 10 : 4)) Join(candidate);
            else if (waiting.Count < 4) waiting.Add(candidate);
        }
    }

    /// <summary>城市编制保持原槽位。临时施法圈只看附近分区，角色编号打破等距平手。</summary>
    private IEnumerable<Actor> Neighbours()
    {
        if (model == null && squad != null) return squad.Members.OrderBy(p => p.Value).Take(24).Select(p => World.world.units.get(p.Key));
        var actors = space == null ? CombatTargeting.CandidateChunks(anchor, 9) :
            space.Combat.Scene.Fighters.Select(b => b.Person);
        return actors.Take(128).Where(a => Present(a) && Ally(a)).Distinct()
            .OrderBy(a => (Foot(a) - anchor).sqrMagnitude).ThenBy(a => a.id).Take(32);
    }

    /// <summary>军阵借力和实际接令使用同一套编制。散骑不能临时征用别队成员。</summary>
    internal static bool Fellow(Actor actor, VillageSquad unit)
        => actor.hasWeapon() && !actor.isBaby() && actor.TryGetExtend(out var person) && person.HasCultisys<Knight>() &&
           (unit == null ? VillageMilitaryService.SquadOf(actor) == null : unit.Members.ContainsKey(actor.id));

    /// <summary>估价、集结都要排除正在忙碌或已有差事的同伴。估价时不替他安排动作。</summary>
    internal static bool Free(Actor a, bool helper)
    {
        if (Occupied(a) || a.isBaby() || CombatControl.BlocksCast(a) || PixelWorldCast.IsBusy(a) ||
            ActorActionControl.IsBusy(a.id) || !a.TryGetExtend(out var owner)) return false;
        return !helper || !ControllableUnit.isControllingUnit(a) && !CollectiveProjectService.TryGetAssignedProject(owner, out _);
    }

    private bool Available(Actor a)
    {
        if (!Present(a) || !Ally(a) || !Free(a, a != leader) ||
            (Foot(a) - anchor).sqrMagnitude > 81 || !Connected(a)) return false;
        if (a != leader && work.HasValue && (a.city != leader.city || a.has_attack_target)) return false;
        if (model == null) return Fellow(a, squad);
        var owner = a.GetExtend();
        return owner.HasCultisys<Magic>() && ConstructionResources.CanPay(owner, SkillCastResources.Mana.id, 2);
    }

    /// <summary>当地地形和障碍决定中继是否连通。</summary>
    private bool Connected(Actor a)
    {
        Vector2 from = Foot(leader), to = Foot(a);
        if (a == leader) return true;
        return space != null ? space.Combat.Scene.ClearPath(from, to) : Clear(from, to);
    }

    internal static bool Clear(Vector2 from, Vector2 to)
    {
        int steps = Mathf.CeilToInt(Vector2.Distance(from, to));
        for (int n = 1; n < steps; n++)
        {
            var p = Vector2.Lerp(from, to, n / (float)steps);
            var tile = World.world.GetTile((int)p.x, (int)p.y);
            if (tile == null || tile.Type.block || tile.building?.asset.tower == true) return false;
        }
        return true;
    }

    /// <summary>本地战斗冻结自己的移动意向，不动主图停放点。</summary>
    private void Join(Actor a)
    {
        team.Add(a);
        hands.Add(a.id, this);
        weapons[a.id] = a.getWeapon()?.data.id ?? 0;
        if (space == null) a.stopMovement();
    }

    /// <summary>法杖提前储入一个节拍的实际魔力。储备随器物走，断线时逐次消耗。</summary>
    internal static bool Prime(Actor a)
    {
        if (!MagicStaffTools.HasEquippedStaff(a) || Armament.Read(a, Reserve) != 0 ||
            !a.GetExtend().HasCultisys<Magic>()) return false;
        using var bill = ConstructionResources.TryBegin(a.GetExtend(), SkillCastResources.Mana.id, 2);
        if (bill == null) return false;
        bill.Commit();
        a.getWeapon().data.set(Reserve, 1);
        return true;
    }

    /// <summary>每拍重新检查同场、本人、器物与通路，先补人再缩减。失去召集者不得换名重放。</summary>
    private void Step()
    {
        if (!Present(leader) || leader.id != chief || Now > expires || (work.HasValue ?
            work.Value.WorldScope?.IsValid() != true : !Present(foe) || foe.id != objective || Ally(foe))) { Close("离场"); return; }
        if (Now < due) return;
        for (int i = team.Count - 1; i >= 0; i--)
        {
            var a = team[i];
            if (Present(a) && Ally(a) && !CombatControl.BlocksCast(a) &&
                (space == null || !space.Combat.Scene.FindPerson(a.id).Afflicted(space.Combat.Scene.Time)) &&
                (a == leader || !ControllableUnit.isControllingUnit(a)) &&
                weapons.TryGetValue(a.id, out long weapon) && (a.getWeapon()?.data.id ?? 0) == weapon && (Foot(a) - anchor).sqrMagnitude <= 100 &&
                Connected(a) && (model != null || (squad==null ? VillageMilitaryService.SquadOf(a)==null : squad.Members.ContainsKey(a.id))) &&
                (model == null || a == leader || beat == stages ||
                    ConstructionResources.CanPay(a.GetExtend(), SkillCastResources.Mana.id, 2))) continue;
            if (a == leader) { Close("引导中断"); return; }
            Release(a);
            team.RemoveAt(i);
            var alternate = waiting.FirstOrDefault(Available);
            if (alternate != null) { waiting.Remove(alternate); Join(alternate); Substitutions++; }
        }
        if (model != null) Channel();
        else Line();
    }

    /// <summary>助祭分段支付，最后一次实际出手仍按原法术收取主施法者费用。不能再为相同接触补一份伤害。</summary>
    private void Channel()
    {
        if (beat == stages)
        {
            if (Restricted && !Authorized())
            {
                leader.data.set("cw.concord.refused", model);
                Close("失去授权");
                return;
            }
            float scale = 1 + Mathf.Min(1.5f, Delivered / (4f * stages));
            if (Invoke(leader, model, scale))
            {
                Released++;
                failed = null;
                if (Restricted) leader.data.set("cw.concord.lastRisk", model);
                Close("合术释放");
            }
            else Close("未能释放");
            return;
        }
        int sent = 0;
        foreach (var person in team)
        {
            if (person == leader) continue;
            using var bill = ConstructionResources.TryBegin(person.GetExtend(), SkillCastResources.Mana.id, 2);
            if (bill == null) continue;
            bill.Commit();
            sent++;
            contributors.Add(person.id);
        }
        if (sent < 2 && Armament.Read(leader, Reserve) > 0)
        {
            leader.getWeapon().data.set(Reserve, 0);
            Stored++;
            sent++;
        }
        if (sent == 0) { Close("供能中断"); return; }
        Delivered += sent * 2;

        beat++;
        due = Now + .64;
        Result = "蓄势";
    }

    /// <summary>根据动作自身的目标方式选择脚点或人物，不能把定点施法误作锁敌。</summary>
    private ActiveAbilityTarget Order(ActorExtend owner, ActiveAbilityHandle handle, SkillCastRuntimeData runtime)
    {
        if (work.HasValue) return work.Value.WithRuntime(runtime);
        if (space != null)
        {
            var scene = space.Combat.Scene;
            return new ActiveAbilityTarget(new BattleOrder(scene, scene.FindPerson(owner.Base.id),
                scene.FindPerson(foe.id), ModClass.I.SubWorldManager.EffectOrigin(space.InstanceId)), runtime);
        }
        bool point = model != null && ActiveAbilityService.Execution(owner, handle).TargetMode == ActiveAbilityTargetMode.Point;
        return new ActiveAbilityTarget(point ? null : foe, SpatialActorPose.Foot(foe), runtimeData: runtime);
    }

    /// <summary>召集前先看原施法者能否独立完成本招，避免为明显不合法的目标白付费。</summary>
    private bool ReadyToLead(ActorExtend owner)
    {
        var choices = new List<ActiveAbilityHandle>();
        ActiveAbilityService.Collect(owner, choices);
        foreach (var option in choices)
            if (option.EntryId == model && ActiveAbilityService.CanUse(owner, option, Order(owner, option, default))) return true;
        return false;
    }

    /// <summary>两地均由原主动能力判断目标、冷却与资源。当地战斗接走动作和回执。</summary>
    private bool Invoke(Actor person, string id, float scale)
    {
        var owner = person.GetExtend();
        var choices = new List<ActiveAbilityHandle>();
        ActiveAbilityService.Collect(owner, choices);
        var handle = choices.FirstOrDefault(h => h.EntryId == id);
        if (string.IsNullOrEmpty(handle.EntryId)) return false;
        var runtime = work?.RuntimeData ?? default;
        runtime.EffectScale = scale;
        issuing = person;
        try
        {
            if (space != null) return space.Combat is SubWorldSimulation.Encounter encounter &&
                encounter.Combined(person, foe, handle, runtime);
            var order = Order(owner, handle, runtime);
            return ActiveAbilityService.TryUse(owner, handle, order, ActiveAbilityUseOrigin.Autonomous);
        }
        finally { issuing = null; }
    }

    private static Actor issuing;
    internal static bool Holding(Actor actor) => actor != issuing && Occupied(actor);

    /// <summary>法术已正式受理。只在首个有效结果给到场贡献者记一次经历。</summary>
    internal static void Observe(Actor actor, WorldSpellCast cast)
    {
        if (issuing != actor || !hands.TryGetValue(actor.id, out var plan) || plan.model == null) return;
        cast.OnPrimaryResult += (fact, _) =>
        {
            if (!Experience.Valid(fact) || plan.Hits != 0) return;
            plan.Hits++;
            foreach (long id in plan.contributors)
            {
                var contributor = World.world.units.get(id);
                if (plan.Present(contributor) && contributor.TryGetExtend(out var owner) && owner.HasCultisys<Magic>())
                {
                    ref var mage = ref owner.GetCultisys<Magic>();
                    mage.practice.Record(mage.level, .5f);
                }
            }
        };
    }

    /// <summary>只归还本次持有的身体。</summary>
    private void Release(Actor actor)
    {
        if (actor.data == null || !hands.TryGetValue(actor.id, out var holder) || holder != this) return;
        hands.Remove(actor.id);
    }

    /// <summary>归还所有槽位和未执行的工程，已消耗的资源不返还。</summary>
    private void Close(string result)
    {
        Result = result;
        finished = true;
        foreach (var key in weapons.Keys)
            if (hands.TryGetValue(key, out var holder) && holder == this) hands.Remove(key);
        Art?.Dispose();
        Art = null;
        var cancel = failed;
        failed = null;
        cancel?.Invoke();
    }

    /// <summary>统一提交战斗和民用邀请，每轮只处理有限发起者。</summary>
    internal static void Update()
    {
        for (int i = 0; i < 8 && offers.Count > 0; i++)
        {
            var job = offers.Dequeue();
            pending.Remove(job.Caller);
            var actor = World.world.units.get(job.Caller);
            if (actor?.data == null || WorldOf(actor) != job.World || ControllableUnit.isControllingUnit(actor)) continue;
            actor.data.set(Rest, (float)World.world.getCurWorldTime() + 12);
            Form(actor, World.world.units.get(job.Foe), null,job.Called);
        }
        for (int i = live.Count - 1; i >= 0; i--)
        {
            live[i].Step();
            if (live[i].finished) live.RemoveAt(i);
        }
    }

    /// <summary>换档释放短期约定和画布，长期工程按自身存档恢复。</summary>
    internal static void Clear()
    {
        foreach (var plan in live) { plan.failed = null; plan.Close("清场"); }
        live.Clear();
        hands.Clear();
        pending.Clear();
        offers.Clear();
        issuing = null;
    }
}
