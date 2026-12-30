using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast
{
    /// <summary>等待原版人物、自创术与在场关系均恢复后再绑定弹道。</summary>
    private static List<SpellFlightArchive> restoring;

    /// <summary>世界存档的分区根节点沿用具名对象格式。</summary>
    private sealed class FlightSection
    {
        public List<SpellFlightArchive> Flights = new();
    }

    internal static void RegisterFlights()
    {
        var saves = ModClass.I.WorldSaves;
        saves.World.Register(new SaveSection<MapBox, FlightSection>("spell_flights", "在途法体", 1,
            _ => new FlightSection { Flights = Main.Active.OfType<WorldSpellCast>().Select(cast => cast.CaptureFlight()).Where(save => save != null).ToList() },
            (_, flights) => restoring = flights.Flights));
        saves.WorldCleared += () => restoring = null;
        saves.WorldRestored += ResumeMain;
    }

    /// <summary>只接管已独立出手且以配方数值推进的法体。绑定任务、外部控制器有自己的恢复责任。</summary>
    internal SpellFlightArchive CaptureFlight()
    {
        Actor owner = LocalCaster?.Person ?? caster;
        if (Ended || !firstWaveReleased || owner?.data == null || !owner.isAlive() ||
            controls is { Count: > 0 } || externalSource != null ||
            order.WorldScope != null || PowerLevel.HasValue || prepaidItem ||
            EffectScale != 1f || SpellV4Catalog.RecipeFor(ability) == null || OnEffectPaid != null) return null;
        foreach (var part in runner.Parts)
            if (RequiresBody(part) || !SpellProjectileOptions.CanPierce(part.Recipe) || part.Recipe.GuardsOpening ||
                part.Step.Shape is IWorldSpellResolvedAim || part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still)
                return null;
        var save = new SpellFlightArchive { Owner = owner.id, Action = Id, Ability = ability, Resource = FundingResource, PaidPower = fundedPower, Extra = support, Offerings = offerings?.ToArray(), NaturalBodies = naturalBodies,
            Capacity = capacity ?? ResolveCapacity(), Interrupted = interruptedWaves };
        if (reflectionCount > 0)
        {
            if (runner.Parts.Count != 1) return null;
            save.Reflections = reflectionCount;
            save.ReflectedSize = runner.Parts[0].Recipe.Size;
        }
        if (Sources != null && !Sources.Capture(save)) return null;
        if (save.Source == null && runner.Parts.Any(part => part.Recipe.Source != null && !part.Released)) return null;
        if (LocalCaster is { Active: false } source)
        {
            if (source.DepartedEnemies == null) return null;
            save.Departed = new SpellFlightArchive.Origin
            {
                Foot = source.Foot, Friendly = source.Friendly, FacingRight = source.FacingRight,
                Height = source.Height, Power = source.Power, Enemies = new(source.DepartedEnemies)
            };
        }
        bool valid = true;
        long Identity(long id)
        {
            if (Local == null || id == 0) return id;
            if (id < 0) return -id;
            var actor = Local.Find(id)?.Person;
            if (actor?.data != null) return actor.id;
            valid = false;
            return 0;
        }
        return runner.CaptureFlight(save, Identity) && valid ? save : null;
    }

    private static void ResumeMain()
    {
        var flights = restoring;
        restoring = null;
        if (flights == null) return;
        foreach (var save in flights)
        {
            var actor = World.world.units.get(save.Owner);
            if (actor?.data == null || !actor.isAlive() || ModClass.I.SubWorldManager.IsAway(actor)) continue;
            var cast = Resume(save, actor, null, null, null);
            if (cast == null) continue;
            var input = new PixelWorldCastInput(actor, cast.order.Position);
            Start(save.Ability, input, _ => cast, ownsCaster: false, allowDistant: true);
        }
    }

    /// <summary>从原调度进度接回，先重建目标引用，再恢复正在飞行的姿态与特效。</summary>
    internal static WorldSpellCast Resume(SpellFlightArchive save, Actor actor, SubWorldCombat scene,
        Transform root, SpellFieldIndex fields)
    {
        WorldSpellCast cast = null;
        try
        {
            var recipe = SpellV4Catalog.RecipeFor(save.Ability);
            if (recipe == null || save.Parts.Count == 0 || save.Next > SpellRunner.MaxParts || save.Next < save.Parts.Count ||
                save.Parts.Any(p => p.Index < 0 || p.Index >= save.Next || p.Slot < 0 || !(p.Duration > 0f)) ||
                save.Parts.Select(p => p.Index).Distinct().Count() != save.Parts.Count)
                throw new InvalidOperationException("配方或原阵位不可用");
            var first = save.Parts[0];
            long Resolve(long id) => scene == null || id == 0 ? id : scene.FindPerson(id)?.Id ?? -id;
            if (scene == null)
            {
                var target = first.Target > 0 ? World.world.units.get(first.Target) : null;
                if (save.Reflections > 0)
                {
                    if (save.Reflections > 2 || save.Parts.Count != 1 || first.Shape != SpellV4Content.Fireball.Shape.GetType().FullName)
                        throw new InvalidOperationException("反射记录与原弹道不符");
                    recipe = ReflectedFlight(SpellV4Content.Fireball.Shape, recipe.Contact, first.Duration, save.ReflectedSize);
                }
                var order = new ActiveAbilityTarget(target, first.Aim.XY, attackKingdom: save.Reflections > 0 ? actor.kingdom : null);
                cast = new WorldSpellCast(save.Ability, actor, order, save.Reflections, null) { detached = true, Id = save.Action };
            }
            else
            {
                var body = scene.FindPerson(save.Owner);
                if (save.Departed is { } source)
                {
                    var owner = World.world.units.get(save.Owner);
                    if (owner?.data == null || !owner.isAlive()) throw new InvalidOperationException("无法恢复离场来源");
                    // 只供弹道读数，不注册来客、占位或分配新任务。
                    body = new SubWorldCombat.Fighter(-save.Owner, source.Foot, source.Friendly, owner.getMaxHealth())
                    {
                        Person = owner, Active = false, Power = source.Power, FacingRight = source.FacingRight,
                        Height = source.Height, ScaleCapacity = save.Capacity, DepartedEnemies = source.Enemies
                    };
                }
                if (body == null) throw new InvalidOperationException("原施法者已离场");
                cast = new WorldSpellCast(save.Ability, null, default, 0, null)
                {
                    Local = scene, LocalCaster = body, Id = save.Action, Fields = fields, Models = new(),
                    originalAim = new CastAim(first.Origin, first.Aim, first.CastAxis.XY, Resolve(first.Target)),
                    readyGuards = new()
                };
                cast.brush = cast.Own(new WorldSpellBrush(root, new Rect(0, 0, scene.Grid.Width, scene.Grid.Height)) { Cast = cast });
            }
            cast.FundingResource = save.Resource;
            cast.fundedPower = save.PaidPower;
            if(save.Extra is {} support)
            {
                if (support.Payer!=save.Owner || support.Depth is <2 or >4 || support.Form<0 || support.Form>(int)WayGift.Insight ||
                    string.IsNullOrEmpty(support.First) || string.IsNullOrEmpty(support.Second) ||
                    support.First==support.Second) throw new InvalidOperationException("附加供力的来源无效");
                cast.support=support;
            }
            cast.naturalBodies = save.NaturalBodies;
            if (save.Offerings != null) cast.offerings = new HashSet<string>(save.Offerings);
            cast.firstWaveReleased = true;
            cast.interruptedWaves = save.Interrupted;
            cast.capacity = save.Capacity;
            cast.elapsed = save.Time;
            recipe = cast.runner.ResumeFlight(save, recipe, Resolve);
            if (save.Source != null)
            {
                cast.Sources = new SpellSourceRuntime(cast);
                cast.Sources.Restore(save.Source, recipe);
            }
            if (scene != null)
            {
                cast.ResumeArt();
                cast.Enroll(scene.Casts, scene.Time - save.Time);
            }
            return cast;
        }
        catch (Exception error)
        {
            cast?.Cancel();
            ModClass.I.WorldSaves.LastReport.Skip("在途法体", save.Ability, error.Message);
            return null;
        }
    }

    private void ResumeArt()
    {
        foreach (var part in runner.Parts)
            if (part.Started && part.Step.Shape is ISpellPartArt art) art.Bind(this, part);
    }
}
