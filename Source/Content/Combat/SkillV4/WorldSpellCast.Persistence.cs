using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Persistence;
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
        /// <summary>同图多阵相叠，也只保留一次。无在途地面作用时不扫描人物。</summary>
        public Dictionary<long,ActorPositionSaveData> Feet;

        internal static FlightSection Capture()
        {
            var result=new FlightSection();
            foreach(var active in Main.Active)
            {
                if(active is not WorldSpellCast cast || cast.CaptureFlight() is not { } saved)continue;
                result.Flights.Add(saved);
                foreach(var part in cast.runner.Parts)
                {
                    if (!part.Released || part.Ended || !IndependentField(part)) continue;
                    var volume=part.Volume;
                    Vector2 origin=volume.Centre;
                    float reach=volume.Reach+1;
                    // 在边缘的里外各留一格，防止原版整格还原把断口里的人挪回受击侧。
                    foreach(var actor in CombatTargeting.CandidateChunks(origin,reach))
                    {
                        if(actor?.data==null || !actor.isAlive() || result.Feet?.ContainsKey(actor.id)==true ||
                           ModClass.I.SubWorldManager.IsAway(actor))continue;
                        Vector2 at=actor.current_position;
                        if((at-origin).sqrMagnitude>reach*reach)continue;
                        (result.Feet??=new()).Add(actor.id,new ActorPositionSaveData { X=at.x,Y=at.y });
                    }
                }
            }
            return result;
        }

        internal void Restore()
        {
            restoring=Flights;
            if(Feet==null||Flights is not { Count:>0 })return;
            foreach(var entry in Feet)
                ActorPositionSaveService.RememberForLoad(entry.Key,entry.Value);
        }
    }

    internal static void RegisterFlights()
    {
        var saves = ModClass.I.WorldSaves;
        saves.World.Register(new SaveSection<MapBox, FlightSection>("spell_flights", "在途法体", 1,
            _ => FlightSection.Capture(), (_, flights) => flights.Restore()));
        saves.WorldCleared += () => restoring = null;
        saves.WorldRestored += ResumeMain;
    }

    /// <summary>独立落阵、脱手波面与定点挡面都用原阵位继续。不连带保存在身上移动的护体和控制器。</summary>
    private static bool IndependentField(SpellInstance part, bool local = false) => part.Step.Shape switch
    {
        PlacedArt { Independent:true } or BeatShape { Attached:false } => true,
        GroundAreaV4.AreaShape { Independent: true } => part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still,
        InkScreen => part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still &&
            part.Recipe.Contact.Barrier > 0f && part.Barrier > 0f,
        // 主图的承力与寿命由原版构造物持有。洞天里的定点构造由法体自己承力，随所在战场恢复。
        _ => local && part.Recipe.ConstructedBarrier > 0f && part.Barrier >= 0f &&
             part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still
    };

    /// <summary>只接管已独立出手且以配方数值推进的法体。绑定任务、外部控制器有自己的恢复责任。</summary>
    internal SpellFlightArchive CaptureFlight()
    {
        Actor owner = LocalCaster?.Person ?? caster;
        if (Ended || !firstWaveReleased || owner?.data == null || !owner.isAlive() ||
            controls is { Count: > 0 } || externalSource != null ||
            order.WorldScope != null || PowerLevel.HasValue || prepaidItem ||
            EffectScale != 1f || SpellV4Catalog.RecipeFor(ability) == null || OnEffectPaid != null) return null;
        foreach (var part in runner.Parts)
            if (RequiresBody(part) || part.Recipe.GuardsOpening || !IndependentField(part, Local != null) &&
                (!SpellProjectileOptions.CanPierce(part.Recipe) ||
                part.Step.Shape is IWorldSpellResolvedAim || part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still))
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
        if (!runner.CaptureFlight(save, Identity,SpellV4Catalog.RecipeFor(ability)) || !valid) return null;
        foreach (var record in save.Parts)
        {
            if (returns != null && returns.TryGetValue(record.Index, out var loan))
            {
                if (string.IsNullOrEmpty(loan.Ability)) return null;
                record.Loan = loan;
            }
            if (groundFields != null && groundFields.TryGetValue(record.Index, out var cell) &&
                cell.Part.Step.Shape is GroundAreaV4.AreaShape ground)
                ground.Capture(cell.Part, record, Identity);
        }
        if (!valid) return null;
        // 主图时间可比战斗提交点领先一小段。只恢复提交点会让每次存读都多等一帧。
        save.ClockAge=(Local?.Time??Map.getCurWorldTime())-StartedAt;
        if(!double.IsFinite(save.ClockAge)||save.ClockAge<0)return null;
        if (pulses != null)
            foreach (var record in save.Parts)
                if (ReadPulse(record.Index) is { } state &&
                    runner.Parts.Any(member=>member.Step.Index==record.Index && IndependentField(member, Local != null)))
                {
                    record.Placed=state.Count;
                    record.Fed=state.Loss;
                    record.PaidBack=state.Delivered;
                    record.Broken=state.Mask;
                    record.Original=state.Original;
                    record.Revision=state.Revision;
                    record.Carrier=state.Carrier;
                    record.Mounts=state.Mounts;
                    record.Tools=state.Tools;
                }
        return save;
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
            var input = new PixelWorldCastInput(actor, cast.order.Position, options:save);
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
            if(!double.IsFinite(save.ClockAge)||save.ClockAge<0 || !float.IsFinite(save.Time)||save.Time<0)
                throw new InvalidOperationException("在途时钟记录无效");
            if (recipe == null || save.Parts.Count == 0 || save.Next > SpellRunner.MaxParts || save.Next < save.Parts.Count ||
                save.Parts.Any(p => p.Index < 0 || p.Index >= save.Next || p.Slot < 0 || !(p.Duration > 0f)) ||
                save.Parts.Select(p => p.Index).Distinct().Count() != save.Parts.Count)
                throw new InvalidOperationException("配方或原阵位不可用");
            var first = save.Parts[0];
            if(first.Trail==null && first.Loan==null)recipe=SpellV4Catalog.SavedShape(save.Ability,first.Shape,recipe);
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
                cast = new WorldSpellCast(save.Ability, null, default, 0, null, localCaster: body)
                {
                    Local = scene, Id = save.Action, Fields = fields, Models = new(),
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
            recipe = cast.runner.ResumeFlight(save, recipe, Resolve, cast.RestoreLoans(save, recipe));
            foreach (var part in cast.runner.Parts)
            {
                if (part.Step.Shape is GroundAreaV4.AreaShape ground)
                {
                    ground.Restore(cast, part, save.Parts.First(r => r.Index == part.Step.Index), Resolve);
                    continue;
                }
                if (part.Step.Shape is BeatShape { Attached:false } spreading)
                {
                    var saved=save.Parts.First(r=>r.Index==part.Step.Index);
                    spreading.Restore(cast,part,saved);
                    continue;
                }
                if (part.Step.Shape is InkScreen || scene != null && part.Recipe.ConstructedBarrier > 0f)
                {
                    // 剩余挡力由法体记录直接接回，不能按花费再造一面满盾。已经收到的力只恢复账目。
                    var saved = save.Parts.First(r => r.Index == part.Step.Index);
                    if (!IndependentField(part,scene!=null) || !float.IsFinite(part.Barrier) || saved.Placed < 0 ||
                        !float.IsFinite(saved.PaidBack) || saved.PaidBack < 0)
                        throw new InvalidOperationException("挡面余力或承力记录无效");
                    if (saved.Placed > 0 || saved.PaidBack > 0)
                    {
                        var shield = cast.PulseFor(part);
                        shield.Count = saved.Placed;
                        shield.Delivered = saved.PaidBack;
                    }
                    continue;
                }
                if (part.Step.Shape is not PlacedArt field) continue;
                var record=save.Parts.First(r=>r.Index==part.Step.Index);
                if (!field.Valid(record.Placed,record.Broken)) throw new InvalidOperationException("落阵记录无效");
                var status=cast.PulseFor(part);
                status.Count=record.Placed;
                status.Mask=record.Broken;
                status.Original=record.Original;
                status.Revision=record.Revision;
                status.Carrier=record.Carrier;
                status.Mounts=record.Mounts;
                status.Tools=record.Tools;
            }
            if (save.Source != null)
            {
                cast.Sources = new SpellSourceRuntime(cast);
                cast.Sources.Restore(save.Source, recipe);
            }
            if (scene != null)
            {
                cast.ResumeArt();
                cast.Enroll(scene.Casts, scene.Time - save.ClockAge);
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

    /// <summary>按来招出处取回已离手的一份。不得重新分配境界、打开依托或借镜谱重造来招。</summary>
    private Dictionary<int, SpellRecipe> RestoreLoans(SpellFlightArchive save, SpellRecipe owner)
    {
        Dictionary<int, SpellRecipe> restored = null;
        foreach (var row in save.Parts)
        {
            if (row.Loan is not { } loan) continue;
            if (Local == null || row.Trail != null || row.Retired || row.Slot != 0 || !owner.Reflects ||
                string.IsNullOrEmpty(loan.Ability) || SpellV4Catalog.RecipeFor(loan.Ability) is not { } source ||
                !SpellPort.InScene(source))
                throw new InvalidOperationException("回锋来源失效");
            var stage = SpellRunner.AtTrail(source, loan.Trail);
            if (loan.Slot < 0 || loan.Slot >= stage.Count ||
                stage.Companions != null && (stage.CastOrder == null || loan.Slot >= stage.CastOrder.Length))
                throw new InvalidOperationException("回锋所借阵位失效");
            var original = stage.MemberAt(loan.Slot);
            static bool Valid(float amount) => float.IsFinite(amount) && amount >= 0;
            if (original.SingleActivation || original.EffectCost > 0f ||
                !Valid(loan.Potency) || !Valid(loan.Stability) || !Valid(loan.Size.X) || !Valid(loan.Size.Y) || !Valid(loan.Size.Z))
                throw new InvalidOperationException("回锋力量记录无效");
            var one = Rebound(original.PreparedTraits == null ? RecipeComposer.Compose(original) : original);
            one.Size = loan.Size;
            one.Potency = loan.Potency;
            one.Stability = loan.Stability;
            (restored ??= new()).Add(row.Index, one);
            (returns ??= new()).Add(row.Index, loan);
        }
        return restored;
    }

    private void ResumeArt()
    {
        brush.Begin(elapsed);
        runner.RestoreWarnings();
        foreach (var part in runner.Parts)
            if (part.Started && part.Step.Shape is ISpellPartArt art) art.Bind(this, part);
    }
}
