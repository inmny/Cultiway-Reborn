using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Utils.Extension;
using Cultiway.Content.Visuals;
using System.Collections.Generic;
using PixelFx;
using System;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>查看页只布置参演者、下达命令并控制局部时钟，交锋由各自的四代施放推进。</summary>
internal sealed class SpellRehearsal : IDisposable
{
    private readonly SpellRecipe recipe;
    private float techniqueCost;
    internal SpellRecipe Recipe => recipe;
    /// <summary>本次演武主招的确认事件和最近一次真正出手的后招。</summary>
    internal SpellEventKind Events { get; private set; }
    /// <summary>采集器观察这一小段发生的事件，正常演武继续使用累计值。</summary>
    internal SpellEventKind FrameEvents { get; private set; }
    internal string LastFollow { get; private set; }
    internal SpellEventKind LastTrigger { get; private set; }

    /// <summary>复用战斗的实伤资格。试挡吸尽伤害时不能点亮实伤。</summary>
    private void ObserveResult(SpellEvent result)
    {
        if (result.Kind == SpellEventKind.Damage && !SpellDamageGate.IsDamage(result)) return;
        Events |= result.Kind;
        FrameEvents |= result.Kind;
    }

    private void ObservePrimary()
    {
        primary.OnPrincipalEvent = ObserveResult;
        primary.OnFollowRelease = (id, trigger) =>
        {
            LastFollow = id;
            LastTrigger = trigger;
        };
    }
    internal KnightDuel Weapon { get; private set; }

    internal static SpellRehearsal TryTechnique(KnightTechniqueAsset technique, string group, CompiledSpellV4 variant = null)
    {
        var motion = variant?.Knight?.Motion ?? technique.ActiveUse?.ConstructionFor(group);
        if (motion?.Body == null || motion.Body.WeaponForm == null && technique.ActiveUse.Flight == null || PixelWorldBatch.SupportedShader() == null) return null;
        var plan = AbilityCompiler.Published(motion);
        var session = new SpellRehearsal(variant?.Recipe);
        try
        {
            session.techniqueCost = variant?.Knight.Cost ?? technique.VigorCost;
            session.Weapon = new KnightDuel(technique, group, plan, session.viewport.transform, variant?.Design.Cadence);
            if (session.Restart(false)) return session;
        }
        catch
        {
            session.Dispose();
            throw;
        }
        session.Dispose();
        return null;
    }
    internal ArtifactBattle Artifact { get; private set; }

    internal static SpellRehearsal TryArtifact(ArtifactAppearance appearance, ArtifactAbilityInstance instance,
        Actor owner, SpellDamageFrequency frequency)
    {
        if (PixelWorldBatch.SupportedShader() == null) return null;
        var session = new SpellRehearsal(ArtifactBattle.Follow(owner, frequency));
        try
        {
            session.Artifact = new ArtifactBattle(session.viewport.transform, appearance, instance);
            if (session.Artifact.Ready && session.Restart(false))
            {
                session.Snapshot(owner);
                return session;
            }
        }
        catch
        {
            session.Dispose();
            throw;
        }
        session.Dispose();
        return null;
    }

    private readonly PixelPreviewViewport viewport;
    private WorldSpellCast primary, counter, terrain;
    private SubWorldCombat.Fighter counterpart;
    private double finishedAt;
    private TalismanVfxManager.Activation paper;
    /// <summary>封存纸张的显隐独立于所封法术的寿命。</summary>
    private PixelWorldCanvas paperShadow;
    private float inscriptionScale = 1f;
    private readonly List<PixelDraw> foreground = new();
    internal void UseFigure(Sprite sprite)
    {
        models.Actor = sprite;
    }
    private readonly LocalSpellModels models = new();
    private Action<SubWorldCombat.Fighter> configure;
    /// <summary>取景和实际演武沿用同一次人物快照。</summary>
    private float capacity = 1f;
    /// <summary>只有从本人所学进入的演武使用这次试算。重播沿用同一份快照。</summary>
    internal float ManualFactor { get; set; } = 1f;

    /// <summary>只复制数值，后续重播不再读取或持有原人物的装备和组件。</summary>
    internal void Snapshot(Actor actor, float? paidPower = null)
    {
        if (actor?.data == null || actor.isRekt()) return;
        if (UsesArtifact(recipe)) models.Snapshot(actor);
        var owner = actor.GetExtend();
        models.StrikeTier = paidPower.HasValue ? 0 : WorldSpellCast.StrikeTier(owner);
        int maximum = Mathf.Max(1, actor.getMaxHealth());
        float power = owner.GetPowerLevel();
        capacity = paidPower.HasValue ? BattleSpellScale.SealedCapacity(paidPower.Value) : BattleSpellScale.Capacity(owner) * ManualFactor;
        float[] armor = (float[])owner.s_armor.Clone();
        float[] mastery = new float[ElementIndex.Count];
        for (int i = 0; i < mastery.Length; i++) mastery[i] = actor.stats[WorldboxGame.BaseStats.MasterStats[i]];
        if (Weapon != null) Weapon.Strength = Mathf.Max(1f, actor.stats[strings.S.damage]);
        configure = fighter =>
        {
            float ratio = (float)fighter.Health / fighter.Maximum;
            fighter.Maximum = maximum;
            fighter.Health = Mathf.Max(1, Mathf.RoundToInt(maximum * ratio));
            fighter.Power = paidPower ?? power;
            fighter.ScaleCapacity = capacity;
            Array.Copy(armor, fighter.Armor, armor.Length);
            fighter.MasteryMultiplier = element => CombatDamageEffects.ResolveMasteryMultiplier(null, mastery, element);
        };
        configure(Scene.Fighters[0]);
        if (Artifact?.Protects == true) Scene.Fighters[1].Power = Scene.Fighters[0].Power;
    }
    private static bool UsesArtifact(SpellRecipe current)
    {
        if (current == null) return false;
        if (current.Source?.Kind == SpellSourceKind.Artifact) return true;
        foreach (var effect in current.Effects)
            if (UsesArtifact(effect.Continuation)) return true;
        return false;
    }

    internal void Seal(TalismanVfxManager.Activation activation, float scale = 1f)
    {
        inscriptionScale = scale;
        paper = activation;
        if (paper != null) Restart(false);
    }
    private Rect sceneView;
    private Vector2 strikeCentre;
    internal Rect? ComparisonView { get; set; }
    internal Rect View
    {
        get
        {
            if (ComparisonView.HasValue) return ComparisonView.Value;
            if (models.StrikeTier == 0 || recipe is not { CloseStrike: true } || Weapon != null || Artifact != null)
                return sceneView;
            float reach = WorldSpellCast.StrikeExtent(recipe.ActorAction.Value, models.StrikeTier, recipe.Concentration.x).Reach;
            float width = Mathf.Max(sceneView.width, (reach + recipe.Range * .5f + 1f) * 2.4f);
            var span = new Vector2(width, width / 1.2f);
            return new Rect(strikeCentre + Vector2.up * .65f - span * .5f, span);
        }
    }
    internal SubWorldCombat Scene { get; private set; }
    /// <summary>改变普通地表的画法，重新提交当前画面，保留施法进度和所有回执。</summary>
    internal void SetPaper(bool paper)
    {
        if (viewport.Paper == paper) return;
        viewport.Paper = paper;
        viewport.Draw(View, foreground, Scene);
    }
    internal bool Painted => viewport.Painted;
    internal RenderTexture Ground => viewport.Ground;
    internal RenderTexture Image => viewport.Image;
    internal bool CanBlock => Artifact?.CanBlock ?? Weapon == null && (recipe.Contact.Stop & (SpellEventKind.Obstacle | SpellEventKind.Blocked)) != 0;
    internal bool Blocked { get; private set; }
    internal bool Finished => finishedAt >= 0 && Scene.Time >= finishedAt + .65;
    internal bool PersonalShield { get; private set; }

    internal static SpellRehearsal TryCreate(SpellRecipe recipe)
    {
        if (recipe == null || PixelWorldBatch.SupportedShader() == null) return null;
        var session = new SpellRehearsal(recipe);
        try
        {
            if (session.Restart(false)) return session;
        }
        catch
        {
            session.Dispose();
            throw;
        }
        session.Dispose();
        return null;
    }

    private SpellRehearsal(SpellRecipe recipe)
    {
        this.recipe = recipe;
        viewport = PixelPreviewViewport.Create();
    }

    /// <summary>从固定地面坐标重建一场。水帘本身也是一次独立施放。</summary>
    internal bool Restart(bool blocked, bool shield = false)
    {
        if (disposed) return false;
        End();
        viewport.ResetPaint();
        models.Begin();
        paper?.Reset();
        LastTrigger = Events = SpellEventKind.None;
        LastFollow = null;
        finishedAt = -1;
        Blocked = blocked && CanBlock;
        PersonalShield = shield;
        Scene = new SubWorldCombat(64, 10000f);
        if (Artifact != null)
        {
            sceneView = Artifact.Start(Scene, shield);
            Scene.Casts.Enroll(() => Artifact.Step(Scene, Report), () => Artifact.Finished);
            var holder = Scene.Fighters[0];
            configure?.Invoke(holder);
            var foe = Scene.Fighters[1];
            if (Artifact.Protects) foe.Power = holder.Power;
            FaceEachOther(foe);
            if (recipe != null) primary = WorldSpellCast.ExternalLocal(Scene, viewport.transform, recipe, models);
            if (Blocked || Artifact.Protects)
            {
                var point = Blocked ? foe.Foot - Vector3.right * 2 : holder.Foot;
                counter = WorldSpellCast.StartLocal(Scene, foe, viewport.transform,
                    Blocked ? IceScreenV4.Recipe : SpellV4Content.Fireball,
                    new CastAim(foe.Foot, point, Vector2.left, Blocked ? 0 : holder.Id), "counter", Scene.Casts.Fields);
                if (counter == null) return false;
            }
            return true;
        }
        if (Weapon != null)
        {
            sceneView = Weapon.Start(Scene, shield);
            Scene.Fighters[0].Weapon = Weapon;
            Scene.Fighters[0].WeaponResult = Report;
            FaceEachOther(Scene.Fighters[1]);
            if (Scene.Fighters[0].Resource < techniqueCost) return false;
            Scene.Fighters[0].Resource -= techniqueCost;
            PrepareLinks(recipe, Scene, Scene.Fighters[1].Foot);
            configure?.Invoke(Scene.Fighters[0]);
            if (recipe != null)
            {
                primary = WorldSpellCast.ExternalLocal(Scene, viewport.transform, recipe, models);
                ObservePrimary();
            }
            return true;
        }
        Vector3 target = new(34.5f, 32.5f, 0);
        var band = SpellActorActions.StraightReach(recipe, capacity);
        var planned = Vector3.Scale(recipe.Size, SpellScale.Plan(recipe, capacity).Body);
        float distance = band.Max > 0f ? Mathf.Min(7f, Mathf.Lerp(band.Min, band.Max, .8f)) : 1.2f;
        Vector3 start = target - Vector3.right * (distance + recipe.Shape.ContactOffset(planned));
        bool passage = SummonAndPortalV4.NeedsPassage(recipe);
        if (passage) start = target - Vector3.right * 7f;
        bool protects = recipe.Contact.Barrier > 0f || recipe.WornProtection || recipe.ConstructedBarrier > 0f;
        bool friendly = WorldSpellCast.FriendlyTarget(recipe);
        bool fromFoot = recipe.Origin == (OriginRule)SpellOrigins.AtSource;
        if (fromFoot && recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still && !protects)
        {
            float openingReach = recipe.Shape.Measure(new SpellFrame(target, Vector2.right, planned, 0, 1, 0)).Half.x;
            start = target - Vector3.right * Mathf.Min(distance, Mathf.Max(recipe.Shape is IStrikeReach ? band.Min : 1.1f, openingReach * .76f));
        }
        if (recipe.CloseStrike && recipe.StrikesBehind) start = target + Vector3.right * (target.x - start.x);
        if (recipe.TerrainOperation is { } operation)
            TileOperationV4.Get(operation).Prepare(Scene, Scene.Site(target));
        var caster = Scene.Add(start, true);
        configure?.Invoke(caster);
        var requirement = RecipientChange.For(recipe);
        var events = RecipeComposer.AvailableEvents(recipe);
        bool building = (events & (SpellEventKind.ObjectContact | SpellEventKind.Repaired | SpellEventKind.Grown)) != 0;
        if (recipe.NeedsWall)
        {
            Scene.Structure = Scene.Add(target, false, "building");
            Scene.Materials[Scene.Site(target)] = SpellV4Decorations.Metal;
        }
        if (recipe.Shape is IWorldSpellResolvedAim) friendly = true;
        if (recipe.Shape is IWaterRoute route) route.PrepareWater(Scene, start, target);
        if (protects) friendly = false;
        var victim = Scene.Add(target, friendly, building ? "building" : "human");
        if (passage)
        {
            var traveller = Scene.Add(start + Vector3.right * .4f, true);
            traveller.Velocity = Vector3.right * 1.15f;
        }
        if (recipe.NeedsWall) victim.Move(target - Vector3.right * .62f);
        if (building)
        {
            Scene.Structure = victim;
            victim.Health /= 2;
            if ((events & SpellEventKind.Extinguished) != 0) victim.Apply("burn", 0, double.PositiveInfinity);
        }
        if (recipe.NeedsMotion || (events & SpellEventKind.Braked) != 0)
        {
            var moving = fromFoot ? caster : victim;
            moving.Velocity = Vector3.right * .65f;
        }
        if (recipe.NeedsHeight)
        {
            target.z = .68f;
            victim.Move(target);
        }
        if (recipe.Shape is ISpellEntryContacts)
        {
            victim.Move(target + Vector3.right * 1.3f);
            victim.Velocity = Vector3.left * 2f;
        }
        if ((events & SpellEventKind.Healed) != 0 && (recipe.SelfTarget || (events & SpellEventKind.Damage) != 0))
            caster.Health /= 2;
        if ((events & SpellEventKind.StatusCleared) != 0 && requirement == null)
            foreach (string status in new[] { "poison", "concealed", "haste", "weakness", "boost" })
                victim.Apply(status, 0, double.PositiveInfinity);
        if ((events & SpellEventKind.Extinguished) != 0 && recipe.TerrainOperation == null)
            Scene.Burning.Add(Scene.Site(target));
        requirement?.Prepare(victim);
        if (friendly) victim.Health /= 2;

        if (recipe.Shape is IWorldSpellResolvedAim) victim.Health = 0;
        if (recipe.SelfTarget && (events & SpellEventKind.Braked) != 0) caster.Velocity = Vector3.right * .65f;
        if ((events & SpellEventKind.Arrived) != 0 && (events & SpellEventKind.Healed) != 0) victim.Health = victim.Maximum / 2;
        if (shield) victim.Shield = 35f;
        // 向心牵引需要在核心之外观察位移，正中心的目标没有可拉动的距离。
        if ((events & SpellEventKind.Pulled) != 0 && (events & SpellEventKind.Ground) != 0 &&
            recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still && !fromFoot)
        {
            float radius = recipe.Shape.Measure(new SpellFrame(target, Vector2.right, planned, 0, 1, 0)).Half.x;
            if (radius > .5f) victim.Move(target + Vector3.up * Mathf.Min(radius * .6f, 1.65f));
        }
        if (recipe.Shape is GroundAreaV4.AreaShape { Ring: true })
        {
            var volume = recipe.Shape.Measure(new SpellFrame(target, Vector2.right, planned, 0, 0, 0));
            victim.Move(target + Vector3.up * (volume.Half.x * .76f));
        }
        if (recipe.Count > 1 || recipe.Penetrations > 0 || HasSecondaryTargets(recipe) || (events & SpellEventKind.Split) != 0)
        {
            var offset = recipe.Penetrations > 0 ? Vector3.left * 1.8f : Vector3.up * 1.75f;
            if (recipe.Shape is ISplitFlight fork) offset = Vector3.up * fork.SideOffset(distance, planned);
            var other = Scene.Add(target + offset, friendly);
            requirement?.Prepare(other);
            if (friendly) other.Health /= 2;
        }
        Vector2 normal = new(.8f, -.6f);
        Vector3 centre = (start + target) * .5f;
        if (!SpellActorActions.AimAtFoot(recipe, start, capacity, ref target)) return false;
        var aim = recipe.WornProtection || recipe.SelfTarget && recipe.Shape is not ISpellTravel ? new CastAim(start, start, Vector2.right, caster.Id) :
            protects ? new CastAim(start, centre, normal) : new CastAim(start, target, Vector2.right, victim.Id);
        if (SpellStation.Mobile(recipe.Source?.Kind))
        {
            // 角色间距和载体高度只改变布景，真实射程仍由出手时复查。
            var mount = Vector3.MoveTowards(aim.Target, start + new Vector3(.85f, -1.4f), recipe.Source.Reach * .85f);
            if (recipe.Source.Reach < .5f) mount.z += 1.8f;
            Scene.Station = Scene.Add(mount, caster.Friendly);
            Scene.Station.Principal = caster;
            Scene.Station.FacingRight = true;
        }
        FaceEachOther(victim);
        var fields = Scene.Casts.Fields;
        PrepareLinks(recipe, Scene, target);
        if (recipe.Source?.Kind == SpellSourceKind.Borrow)
        {
            foreach (var basis in SpellV4Catalog.Recipes)
            {
                if (basis.Recipe.Shape is not GroundAreaV4.AreaShape area || !area.Provides(recipe.Material)) continue;
                Vector3 centreOfField = target - Vector3.right * 1.1f;
                terrain = WorldSpellCast.StartLocal(Scene, caster, viewport.transform, basis.Recipe,
                    new CastAim(start, centreOfField, Vector2.right), basis.Definition.Id, fields);
                if (terrain == null) return false;
                while (Scene.Released == 0 && Scene.Time < 1.5)
                {
                    Scene.Clock.Accumulate(Scene.Clock.Profile.fixed_step, true);
                    Scene.Clock.CompleteTick();
                    Scene.Flush();
                    Scene.Casts.AdvanceTo(Scene.Time);
                }
                break;
            }
        }
        primary = WorldSpellCast.StartLocal(Scene, caster, viewport.transform, recipe, aim, "primary", fields, paper != null, models);
        if (primary == null) return false;
        ObservePrimary();
        primary.LocalEffectScale = inscriptionScale;
        bool needsBarrier = recipe.Contact.Query == SpellEventKind.Obstacle &&
            (events & SpellEventKind.Blocked) != 0;
        if (protects || Blocked || needsBarrier || recipe.GuardsOpening)
        {
            bool falling = (recipe.Contact.Query & SpellEventKind.Actor) == 0;
            bool attacks = protects || recipe.GuardsOpening;
            var reply = attacks ? new CastAim(target, start, Vector2.left, caster.Id) :
                new CastAim(target, falling ? target : target - Vector3.right * 1.25f, -normal);
            counter = WorldSpellCast.StartLocal(Scene, victim, viewport.transform,
                attacks ? Incoming(recipe) : SpellV4Content.WaterVeil, reply, "counter", fields);
            if (counter == null) return false;
        }
        Vector3 size = Vector3.Scale(planned, recipe.Growth);
        var sample = new SpellFrame(target, Vector2.right, size, 0, 1, 0);
        float reach = recipe.Shape.Measure(sample).Reach;
        float height = Mathf.Max(recipe.Source?.Height ?? 0f, recipe.Origin(aim.InWorld(primary), target).z + size.z * 3f);
        float width = Mathf.Max(14f, (reach + 5f) * 2f, height * 1.5f + 5f);
        if (recipe.Count > 1) width = Mathf.Max(width, 18f);
        Vector2 span = new(width, width / 1.2f);
        strikeCentre = centre;
        sceneView = new Rect((Vector2)centre + Vector2.up * Mathf.Max(height * .29f, width * .20f) - span * .5f, span);
        return true;
    }

    private static SpellRecipe Incoming(SpellRecipe defense)
    {
        if (defense.ConstructedBarrier <= 0f && !defense.GuardsOpening) return SpellV4Content.Fireball;
        var shot = SpellV4Content.Fireball.Copy();
        shot.Origin = SpellOrigins.AboveSource(.62f);
        shot.Trajectory = SpellTrajectories.LevelToAim(.42f);
        shot.Windup = defense.Reflects || defense.GuardsOpening ? .06f : .27f;
        return shot;
    }

    private static void PrepareLinks(SpellRecipe current, SubWorldCombat scene, Vector2 point)
    {
        if (current == null) return;
        if (current.Source?.Kind == SpellSourceKind.Borrow && current.Material is { } material)
        {
            for (int offset = -2; offset <= 2; offset++)
            {
                var at = point + new Vector2(offset, .85f);
                if (scene.Contains(at)) scene.Materials[scene.Site(at)] = material;
            }
        }
        foreach (var effect in current.Effects)
        {
            if (effect == SpellMaterialEffects.Conduct) scene.Channel(point, point + Vector2.right * 2, false);
            if (effect.Continuation != null) PrepareLinks(effect.Continuation, scene, point);
        }
    }

    private static bool HasSecondaryTargets(SpellRecipe recipe)
    {
        foreach (var effect in recipe.Effects)
            if (effect.Events == SpellEventKind.Damage && effect.Emits == SpellEventKind.None && effect.Continuation == null) return true;
        return false;
    }

    internal void Advance(float delta)
    {
        FrameEvents = SpellEventKind.None;
        if (Scene == null || Scene.Closed || primary == null && Weapon == null && Artifact == null) return;
        var clock = Scene.Clock;
        clock.Accumulate(delta, true);
        int budget = clock.Profile.max_ticks_per_frame;
        while (clock.HasPendingTick && budget-- > 0)
        {
            clock.CompleteTick();
            Scene.Flush();
            Scene.Casts.AdvanceTo(Scene.Time);
            if (Artifact?.Finished == true || Weapon?.Finished == true) primary?.FinishExternal();
            bool ticking = false;
            foreach (var actor in Scene.Fighters)
            {
                if (actor.Alive && actor.Velocity != Vector3.zero && !Scene.FrozenAt(actor))
                {
                    float speed = actor.Has("slow", Scene.Time) ? .74f : 1f;
                    var next = actor.Foot + actor.Velocity * (clock.Profile.fixed_step * speed);
                    if (!Scene.Wall(Vector2Int.FloorToInt(next))) actor.Move(next);
                }
                ticking |= WorldSpellCast.TickEffects(Scene, actor);
            }
            UpdateFacing();
            if (finishedAt < 0 && !ticking && !Scene.Casts.HasOwners && !Scene.Pending && !Scene.Casts.Active.Exists(static cast => cast is not WorldSpellCast) && (Artifact == null || Artifact.Finished) && (Weapon == null || Weapon.Finished) && (primary == null || primary.Settled) && (counter == null || counter.Settled) && (terrain == null || terrain.Settled))
                finishedAt = Scene.Time;
        }
        foreground.Clear();
        if (paper != null)
        {
            paperShadow ??= PixelWorldCanvas.ShadowPlane(viewport.transform, new Rect(0, 0, Scene.Grid.Width, Scene.Grid.Height));
            paperShadow.Clear();
            float window = Mathf.Min(recipe.Preparation, TalismanVfxManager.PreparationWindow);
            float remaining = recipe.Preparation - (float)Scene.Time;
            if (primary.HasReleased || remaining <= window && window > 0)
                paper.Sample(Scene.Fighters[0].Foot, window > 0 ? 1 - remaining / window : 1,
                    primary.HasReleased, Scene.Time, foreground, paperShadow);
            paperShadow.PublishShadows();
        }
        if (terrain != null) foreground.AddRange(terrain.Models.Draws);
        if (counter != null) foreground.AddRange(counter.Models.Draws);
        if (primary != null) foreground.AddRange(primary.Models.Draws);
        if (Artifact != null)
        {
            Artifact.Draw(Scene);
            foreground.AddRange(Artifact.Model.Draws);
        }
        viewport.Draw(View, foreground, Scene);
    }

    private void FaceEachOther(SubWorldCombat.Fighter target)
    {
        counterpart = target;
        Scene.Fighters[0].FacingRight = true;
        UpdateFacing();
    }

    /// <summary>按同一拍的动作和脚点转身。受术者也可能是友方，交错时保留上一拍的朝向。</summary>
    private void UpdateFacing()
    {
        var caster = Scene.Fighters[0];
        if (caster.Alive)
        {
            Vector2 aim = Weapon?.ActionDirection ?? (Vector2)(counterpart.Foot - caster.Foot);
            if (Weapon == null && recipe is { CloseStrike: true }) aim = recipe.StrikeDirection(aim);
            caster.FacingRight = ActorActionDisplay.ResolveFacing(aim, caster.FacingRight);
        }
        for (int i = 1; i < Scene.Fighters.Count; i++)
        {
            var actor = Scene.Fighters[i];
            if (actor == Scene.Structure || actor.Principal != null || !actor.Alive) continue;
            actor.FacingRight = ActorActionDisplay.ResolveFacing(caster.Foot - actor.Foot, actor.FacingRight);
        }
    }



    private void Report(SpellEvent result)
    {
        ObserveResult(result);
        if (result.Kind != SpellEventKind.None) primary?.SubmitExternal(result);
    }

    private void End()
    {
        Artifact?.ResetShots();
        Weapon?.Dispose();
        Scene?.Close();
        counterpart = null;
        primary?.Cancel();
        counter?.Cancel();
        terrain?.Cancel();
        primary = counter = terrain = null;
    }

    private bool disposed;
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        End();
        paperShadow?.Dispose();
        Artifact?.Dispose();
        viewport.Release();
    }
}
