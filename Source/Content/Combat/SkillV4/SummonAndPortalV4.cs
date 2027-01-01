using Cultiway.Core.Visuals.ActorActions;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>唤出临时友军，或在两处安全的地面之间维持一对渡门。</summary>
internal static class SummonAndPortalV4
{
    /// <summary>技能编号，以及仅用于临时精灵的单位资料编号。</summary>
    private const string SummonId = "v4.spirit_summon", PortalId = "v4.ally_portal";
    internal const string SpiritAsset = "Cultiway.SpellV4.SummonedSpirit";

    /// <summary>瞄准范围、有效寿命与渡门入门和离门的半径。</summary>
    private const float SummonRange = 9f, PortalRange = 18f, SpiritLife = 9f, PortalLife = 7f;
    private const float EntryRadius = .82f, LeaveRadius = 1.17f, ClearDistance = 3.1f;

    /// <summary>在选定地块召出友军的技能资料。</summary>
    internal static BasicSpellDefinition SummonDefinition => new(SummonId, "Cultiway.SkillV4.SpiritSummon",
        "element_root/pos", 13f, SummonRange, 0f,
        (input, aim) => WorldSpellCast.Create(SummonId, SummonRecipe, input.Source, aim, input.Target),
        ActiveAbilityTargetMode.Point)
    {
        Ready = caster => caster.kingdom != null && PixelWorldCast.Find<SummonedSpirit>(caster) == null,
        AimRule = (caster, target) => Ground(caster, Centre(target.Position), target.WorldScope, SummonId),
        AlsoCheckDefaultAim = true,
        AiWeight = static (_, _) => 0,
        Role = BasicSpellRole.Support,
    };

    /// <summary>在施术者前方和选定地块开门的技能资料。</summary>
    internal static BasicSpellDefinition PortalDefinition => new(PortalId, "Cultiway.SkillV4.AllyPortal",
        "element_root/entropy", 15f, PortalRange, EntryRadius,
        (input, aim) => WorldSpellCast.Create(PortalId, PortalRecipe, input.Source, aim, input.Target),
        ActiveAbilityTargetMode.Point)
    {
        Ready = caster => caster.kingdom != null && VoidStepCast.CanStand(caster) &&
            PixelWorldCast.Find<OpenPortal>(caster) == null,
        AimRule = (caster, target) => CanOpen(caster, Entrance(caster.current_position, target.Position),
            Centre(target.Position), target.WorldScope, PortalId),
        AlsoCheckDefaultAim = true,
        AiWeight = static (_, _) => 0,
        Role = BasicSpellRole.Support,
    };

    /// <summary>在选点处画出唤灵阵，成阵时才建立实际单位。</summary>
    internal static SpellRecipe SummonRecipe { get; } = new(new RitualShape(false))
    {
        Gesture = SpellGesture.Summon,
        SingleActivation = true,
        Origin = static (in CastAim _, Vector3 slot) => Centre(slot),
        Windup = .36f,
        Duration = .12f,
        Effects = [new(SpellEventKind.Released, Summon, SpellRepeat.OncePerPart, emits: SpellEventKind.Arrived)],
    };

    /// <summary>在两端先画门基，实际开门后让独立的门接管通行和画面。</summary>
    internal static SpellRecipe PortalRecipe { get; } = new(new RitualShape(true))
    {
        Gesture = SpellGesture.Passage,
        SingleActivation = true,
        Origin = static (in CastAim aim, Vector3 slot) => Entrance(aim.Source, slot),
        Windup = .42f,
        Duration = .12f,
        Effects = [new(SpellEventKind.Released, Open, SpellRepeat.OncePerPart)],
    };

    /// <summary>以实际脚点所在的方格中心作为站立点。</summary>
    /// <param name="point">玩家点选或实际的地图位置。</param>
    private static Vector2 Centre(Vector2 point) => new(Mathf.Floor(point.x) + .5f, Mathf.Floor(point.y) + .5f);

    /// <summary>近门落在面向远门的前方，留出一步让施术者可以自行选择进入。</summary>
    /// <param name="foot">施术者受理时的脚点。</param><param name="aim">另一端的位置。</param>
    private static Vector2 Entrance(Vector2 foot, Vector2 aim) => Centre(foot + (aim - foot).normalized * 1.8f);

    /// <summary>复用步法的地面、任务许可和实际人物体型检查，以原地站立判断单端是否可用。</summary>
    /// <param name="actor">需要站在该处的人物。</param><param name="point">实际站立点。</param>
    /// <param name="scope">施放的活动范围。</param><param name="ability">本次施放编号。</param>
    private static bool Ground(Actor actor, Vector2 point, ConstructionWorldScope scope, string ability) =>
        World.world != null && scope?.IsValid() != false &&
        VoidStepCast.RouteIsOpen(actor, World.world, point, point, scope, ability);

    /// <summary>检查两端能安全站立、相距足够，且不与已有门重叠。</summary>
    /// <param name="caster">施术者。</param><param name="entry">近端中心。</param><param name="exit">远端中心。</param>
    /// <param name="scope">施放的活动范围。</param><param name="ability">本次施放编号。</param>
    private static bool CanOpen(Actor caster, Vector2 entry, Vector2 exit, ConstructionWorldScope scope, string ability) =>
        (entry - exit).sqrMagnitude >= ClearDistance * ClearDistance &&
        (entry - caster.current_position).sqrMagnitude <= 3f * 3f &&
        Ground(caster, entry, scope, ability) && Ground(caster, exit, scope, ability) &&
        OpenPortal.EndsClear(entry, exit);

    /// <summary>成阵时再次确认站立点，成功出现才向正式施法回报。</summary>
    /// <param name="effect">本次已确认的出手。</param>
    private static void Summon(SpellEffectContext effect) =>
        Call(effect, Actors.GhostFire, effect.Part.Step.Origin, SpiritLife);

    /// <summary>短命友军消散后才开放下一次召唤。</summary>
    internal static bool Free(Actor actor) => PixelWorldCast.Find<SummonedSpirit>(actor) == null;

    /// <summary>只能给本人仍在本界的临时同伴续时、遣返或换敌。不能把临时友军变成永存生灵。</summary>
    internal enum Command { Extend, Dismiss, Pursue, Mend }
    internal static bool Order(Actor author,Command job,bool commit,Actor foe=null) =>
        PixelWorldCast.Find<SummonedSpirit>(author) is {Ended:false} unit && unit.Direct(job,commit,foe,out _);

    /// <summary>送还同伴时会立即回收实体。交割前留下最后一个有效脚点，不能事后查找同号单位。</summary>
    internal static bool OrderAt(Actor author,Command job,out Vector2 foot)
    {
        foot=default;
        return PixelWorldCast.Find<SummonedSpirit>(author) is {Ended:false} unit &&
            unit.Direct(job,true,null,out foot);
    }

    /// <summary>画形与唤灵都需要能落脚的地面，并且只能维持一位主图友军。</summary>
    internal static bool Vacant(WorldSpellCast cast, Vector2 p) => cast.Local != null ? cast.DryFoot(Centre(p), true) :
        cast.Caster?.kingdom != null && PixelWorldCast.Find<SummonedSpirit>(cast.Caster) == null &&
        Ground(cast.Caster, Centre(p), cast.Order.WorldScope, cast.WorldAbility);

    /// <summary>短命友军统一借原物种的行动与攻击，局部场只生成本场战斗身份。</summary>
    internal static bool Call(SpellEffectContext effect, ActorAsset species, Vector2 foot, float seconds, bool companion=false)
    {
        var cast = (WorldSpellCast)effect.World;
        Vector2 point = Centre(foot);
        if (!cast.Allows(point)) return false;
        long id = 0;
        if (!cast.ConfirmEffect(effect.Part, Create)) return false;
        effect.Emit(new SpellEvent(SpellEventKind.Arrived, point, id));
        return true;

        bool Create()
        {
            if (cast.Local is { } scene)
            {
                var unit = scene.Summon(point, cast.LocalCaster, species.id, seconds,
                    Mathf.Max(1, Mathf.RoundToInt(species.getStatsForOverview()[strings.S.health])));
                if (unit == null) return false;
                id = unit.Id;
                return true;
            }
            if (cast.Caster?.kingdom == null || !companion && !Free(cast.Caster) ||
                !Ground(cast.Caster, point, cast.Order.WorldScope, cast.WorldAbility)) return false;
            var input = new PixelWorldCastInput(cast.Caster, point);
            if (PixelWorldCast.Start(cast.WorldAbility, input,
                    _ => new SummonedSpirit(point, cast.Order.WorldScope, species, seconds), ownsCaster: false) is not SummonedSpirit { Ended: false } spirit)
                return false;
            id = spirit.ActorId;
            return true;
        }
    }

    /// <summary>按已展示的两个位置建立通行门，维持期间不占施术动作。</summary>
    /// <param name="effect">本次已确认的出手。</param>
    private static void Open(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        Vector2 entry = Centre(effect.Part.Step.Origin), exit = Centre(effect.Part.Step.Aim);
        if (cast.Local is { } scene)
        {
            if ((entry - exit).sqrMagnitude < ClearDistance * ClearDistance ||
                (entry - (Vector2)cast.Foot).sqrMagnitude > 9f || !cast.DryFoot(entry, true) || !cast.DryFoot(exit, true)) return;
            foreach (var other in scene.Casts.Active)
                if (other is OpenPortal gate && gate.Overlaps(cast, entry, exit)) return;
            var portal = new OpenPortal(entry, exit, null, cast);
            portal.StartHere();
            return;
        }
        if (PixelWorldCast.Find<OpenPortal>(cast.Caster) != null ||
            !CanOpen(cast.Caster, entry, exit, cast.Order.WorldScope, cast.WorldAbility)) return;
        PixelWorldCast.Start(cast.WorldAbility, new PixelWorldCastInput(cast.Caster, exit),
            _ => new OpenPortal(entry, exit, cast.Order.WorldScope), ownsCaster: false);
    }

    internal static bool NeedsPassage(SpellRecipe recipe) => recipe.Shape is RitualShape { Passage: true };

    /// <summary>为两招画各自的成形预告，同时复核真正使用的格子。</summary>
    /// <param name="portal">当前形态是否为渡门。</param>
    private sealed class RitualShape(bool portal) : SpellShape, IWorldSpellPlacement
    {
        internal bool Passage => portal;

        /// <summary>从实际阵位量出地面轮廓。</summary>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.56f, .36f, .03f), frame.Forward, true);

        /// <summary>在受理和出手时使用同一套摆放条件。</summary>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) => portal
            ? VoidStepCast.CanStand(cast.Caster) && CanOpen(cast.Caster, Centre(step.Origin),
                Centre(step.Aim), cast.Order.WorldScope, cast.WorldAbility)
            : Ground(cast.Caster, Centre(step.Origin), cast.Order.WorldScope, cast.WorldAbility);

        /// <summary>打开之前只画地纹，用相同颜色读出渡门的两个落点。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            Vector3 near = Centre(frame.Position), far = Centre(frame.Aim);
            if (brush is not WorldSpellBrush world) return;
            float progress = frame.Progress;
            float radius = EntryRadius * Mathf.Lerp(.47f, 1f, progress);
            Vector2 along = frame.Forward;
            int seed = frame.Seed;
            float age = frame.Age;
            Prepare(near, along);
            if (portal) Prepare(far, -along);

            void Prepare(Vector3 point, Vector2 axis)
            {
                var pose = new InkPose(InkPose.Project(point), axis*radius, Vector2.Perpendicular(axis)*radius,
                    age, progress, radius, seed, ground:point.y, working:progress);
                world.Paint(portal ? InkPatterns.Ripples : InkPatterns.Bloom, pose,
                    portal ? Pigment.Jade : Pigment.Spirit, 1.7f);
            }
        }

        /// <summary>出手后由已生成的单位或已开门自行提供反馈。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush) { }
    }

    /// <summary>按原物种建一份独立单位资料，避免保存临时单位及仅为它创建的族群。</summary>
    private static ActorAsset GetSpiritAsset(ActorAsset species)
    {
        var library = AssetManager.actor_library;
        string id = species == Actors.GhostFire ? SpiritAsset : SpiritAsset + "." + species.id;
        if (library.has(id)) return library.get(id);
        // 影身没有自己的亚种。原版基因还包括族群属性，只有单位属性可以写入个体。
        // 在登记新单位前备好独立数值，避免留下半份模板，原物种也不受影响。
        BaseStats traits = null;
        if (species.can_have_subspecies && species.genome_parts is { Count: > 0 })
        {
            traits = (BaseStats)species.base_stats.Clone();
            foreach (var part in species.genome_parts)
                if (AssetManager.base_stats_library.has(part.id)) traits[part.id] += part.value;
        }
        var asset = library.clone(id, species.id);
        asset.units = new HashSet<Actor>();
        asset.skip_save = true;
        if (traits != null)
        {
            asset.base_stats = traits;
            asset.genome_parts = new();
        }
        asset.can_have_subspecies = false;
        asset.create_family_at_spawn = false;
        asset.can_turn_into_zombie = false;
        asset.can_turn_into_tumor = false;
        asset.can_turn_into_mush = false;
        asset.allow_possession = false;
        return asset;
    }

    /// <summary>持有一位真正参战的短命精灵，施术者退出或接续条件失效时回收。</summary>
    /// <param name="point">召唤实际所在的地块。</param><param name="scope">施放的活动范围。</param>
    private sealed class SummonedSpirit(Vector2 point, ConstructionWorldScope scope, ActorAsset species, float seconds) : PixelWorldCast
    {
        /// <summary>以原版对象身份和地图代数识别精灵，避免读档后接管重用的对象。</summary>
        private Actor spirit;
        private ActorData identity;
        private int mapSeed;
        private float nextTargetCheck, age, extension;

        internal bool Direct(Command job,bool commit,Actor opponent,out Vector2 foot)
        {
            foot=default;
            if(!IsPresent()||!spirit.isAlive()||scope?.IsValid()==false||Source.kingdom!=spirit.kingdom)return false;
            foot=spirit.current_position;
            switch(job)
            {
                case Command.Extend:
                    if(extension>0)return false;
                    if(commit)extension=Mathf.Min(6,seconds);
                    break;
                case Command.Dismiss:
                    if(commit)Cancel();
                    break;
                case Command.Pursue:
                    if(opponent==null||!opponent.isAlive()||!SkillTargetRelationResolver.IsHostile(Source,opponent))return false;
                    if(commit){SetEnemy(opponent);nextTargetCheck=age+1.86f;}
                    break;
                case Command.Mend:
                    if(spirit.hasMaxHealth())return false;
                    if(commit && SpellOperations.Heal(spirit,26)<=0)return false;
                    break;
                default:return false;
            }
            return true;
        }

        /// <summary>向四代施放回报真正出现的单位编号。</summary>
        internal long ActorId => identity.id;

        /// <summary>已经离手的维持过程不占用新施法。</summary>
        protected override bool HoldsCaster => false;

        /// <summary>建立真实原版单位，保持精灵的攻击行为并加入施术者阵营。</summary>
        protected override void Begin(PixelWorldCastInput input)
        {
            mapSeed = MapBox.current_world_seed_id;
            WorldTile tile = Map.GetTile((int)point.x, (int)point.y);
            spirit = Map.units.createNewUnit(GetSpiritAsset(species).id, tile, pSpawnWithItems: false, pAdultAge: true);
            if (spirit == null)
            {
                Cancel();
                return;
            }

            identity = spirit.data;
            spirit.setKingdom(Source.kingdom);
            spirit.current_position = point;
            spirit.updatePos();
            FindEnemy();
            Report("唤灵出现", point, 0f, Vector2.zero, spirit.id);
        }

        /// <summary>在世界时钟上检查期限、身份和主人，定时把实际交战目标交给原版攻击。</summary>
        protected override void Advance(float elapsed)
        {
            age = elapsed;
            if (elapsed >= seconds+extension || !IsPresent() || !spirit.isAlive() ||
                scope?.IsValid() == false || Source.kingdom == null)
            {
                Complete();
                return;
            }

            if (spirit.kingdom != Source.kingdom) spirit.setKingdom(Source.kingdom);
            if (elapsed < nextTargetCheck) return;
            nextTargetCheck = elapsed + .35f;
            FindEnemy();
        }

        /// <summary>优先接战主人正在攻击的近敌，否则搜索精灵附近真正可攻击的敌人。</summary>
        private void FindEnemy()
        {
            BaseSimObject preferred = Source.attack_target;
            if (SkillTargetRelationResolver.IsHostile(Source, preferred) &&
                (preferred.current_position - spirit.current_position).sqrMagnitude <= 9f * 9f)
            {
                SetEnemy(preferred);
                return;
            }

            if (SkillTargetRelationResolver.IsHostile(Source, spirit.attack_target)) return;
            var enemies = new CombatTargeting.CastEnemies(Source.id, Source.kingdom);
            Actor nearest = null;
            float distance = float.PositiveInfinity;
            foreach (Actor enemy in CombatTargeting.EnemiesAround(spirit.current_position, 6f, enemies))
            {
                float gap = (enemy.current_position - spirit.current_position).sqrMagnitude;
                if (gap > distance || gap == distance && nearest != null && enemy.id >= nearest.id) continue;
                nearest = enemy;
                distance = gap;
            }

            if (nearest != null) SetEnemy(nearest);
            else spirit.clearAttackTarget();
        }

        /// <summary>让原版战斗识别施术者的个人仇敌，仇恨只记录在临时精灵身上。</summary>
        /// <param name="target">刚核对过的实战敌人。</param>
        private void SetEnemy(BaseSimObject target)
        {
            if (target is Actor actor && !SkillTargetRelationResolver.HasHostileRelation(spirit, actor))
                spirit.addAggro(actor);
            spirit.setAttackTarget(target);
        }

        /// <summary>确认还是原来世界中的原来那个精灵。</summary>
        private bool IsPresent() => Map == World.world && mapSeed == MapBox.current_world_seed_id &&
            identity != null && spirit.data == identity && Map.units.get(identity.id) == spirit;

        /// <summary>退场画面取精灵最后所在位置，再由原版回收同一个单位。</summary>
        protected override void OnCancel()
        {
            if (!IsPresent()) return;
            Report("唤灵消散", spirit.current_position, age, Vector2.zero, spirit.id);
            spirit.dieAndDestroy(AttackType.None);
        }
    }

    /// <summary>一对真正可通行的门，使用世界时间并随所属世界一起回收。</summary>
    /// <param name="entry">近端中心。</param><param name="exit">远端中心。</param><param name="scope">施放的活动范围。</param>
    private sealed class OpenPortal(Vector2 entry, Vector2 exit, ConstructionWorldScope scope, WorldSpellCast local = null) : PixelWorldCast
    {
        /// <summary>当前有效的所有门用来避免入口交叠。</summary>
        private static readonly List<OpenPortal> open = new();
        // 每对门自持笔画。两端依次提交，人物通行与显隐互不依赖。
        private const int Density = 12, Width = 48, Height = 56;
        private readonly InkLines frame = new() { Detail = 1 };

        /// <summary>抵达另一端的人物先退出圆环并短暂停留，才允许再次进门。</summary>
        private readonly Dictionary<long, float> arrived = new();
        private readonly List<long> ready = new();
        private readonly List<long> candidates = new();
        internal override bool CanAdvance => local == null ? base.CanAdvance :
            local.Local.Owns(local.LocalCaster) && local.LocalCaster.Alive;

        internal bool Overlaps(WorldSpellCast cast, Vector2 a, Vector2 b) => closeTime < 0 &&
            (local?.LocalCaster == cast.LocalCaster || ContainsNearby(a) || ContainsNearby(b));

        internal void StartHere()
        {
            Id = local.Local.NextCast();
            Enroll(local.Local.Casts, local.Now);
            try { Begin(default); }
            catch { Cancel(); throw; }
        }

        private PixelWorldCanvas near, far;
        private Kingdom kingdom;
        private float closeTime = -1f, lastStep = -1f;
        // 双向同拍通行时两侧都要留下进、出痕迹，不能让末一名过客抹去前一人。
        private float outward = -1f, inward = -1f;

        /// <summary>已经布下的门不占用施法动作。</summary>
        protected override bool HoldsCaster => false;

        /// <summary>不让任意新门的有效范围碰到另一对门的有效范围。</summary>
        /// <param name="entry">拟建立的近端。</param><param name="exit">拟建立的远端。</param>
        internal static bool EndsClear(Vector2 entry, Vector2 exit)
        {
            foreach (OpenPortal pair in open)
                if (pair.closeTime < 0f && (pair.ContainsNearby(entry) || pair.ContainsNearby(exit))) return false;
            return true;
        }

        /// <summary>判断新门是否会与自身任一端接壤。</summary>
        private bool ContainsNearby(Vector2 point) => InRange(point, entry, LeaveRadius * 2f) ||
            InRange(point, exit, LeaveRadius * 2f);

        /// <summary>只在实际开门时建立两个门面并开始接纳友军。</summary>
        protected override void Begin(PixelWorldCastInput input)
        {
            near = MakeCanvas(entry);
            far = MakeCanvas(exit);
            if (local != null) return;
            kingdom = Source.kingdom;
            open.Add(this);
            Report("渡门开启", entry, 0f, (exit - entry).normalized);
            Report("渡门开启", exit, 0f, (entry - exit).normalized);
        }

        /// <summary>复查两端后处理进出，再按门的实际状态更新画面。</summary>
        protected override void Advance(float elapsed)
        {
            bool valid = local == null ? Source.kingdom == kingdom && Ground(Source, entry, scope, Definition) &&
                Ground(Source, exit, scope, Definition) : local.DryFoot(entry, true) && local.DryFoot(exit, true);
            if (closeTime < 0f && (elapsed >= PortalLife || !valid))
            {
                closeTime = elapsed;
                arrived.Clear();
                if (local == null)
                {
                    Report("渡门关闭", entry, elapsed, Vector2.zero);
                    Report("渡门关闭", exit, elapsed, Vector2.zero);
                }
            }

            float size = closeTime < 0f ? Mathf.Lerp(.65f, 1f, Mathf.Clamp01(elapsed / .16f)) :
                1f - Mathf.Clamp01((elapsed - closeTime) / .24f);
            if (size <= 0f)
            {
                Complete();
                return;
            }

            if (closeTime < 0f && elapsed != lastStep)
            {
                lastStep = elapsed;
                ReleaseArrivals(elapsed);
                Pass(entry, exit, elapsed);
                Pass(exit, entry, elapsed);
            }

            float leave = 1f - Mathf.Clamp01((elapsed - outward) / .39f);
            float enter = 1f - Mathf.Clamp01((elapsed - inward) / .39f);
            DrawGate(near, entry, exit, size, elapsed, leave,enter);
            DrawGate(far, exit, entry, size, elapsed, enter,leave);
        }

        /// <summary>抵达者已远离两个门面，并经过短暂缓冲后才重新准入。</summary>
        private void ReleaseArrivals(float elapsed)
        {
            ready.Clear();
            foreach (var value in arrived)
            {
                Vector2? point = Position(value.Key);
                if (point == null || elapsed >= value.Value && !InRange(point.Value, entry, LeaveRadius) &&
                    !InRange(point.Value, exit, LeaveRadius)) ready.Add(value.Key);
            }
            foreach (long id in ready) arrived.Remove(id);
        }

        private Vector2? Position(long id)
        {
            if (local != null) return local.Local.Find(id) is { Alive: true } body ? (Vector2)body.Foot : null;
            var actor = Map.units.get(id);
            return actor?.data != null && actor.isAlive() ? actor.current_position : null;
        }

        /// <summary>先收集同一场地的候选，再复查门沿、通行与到达缓冲。仅坐标写回取决于场地。</summary>
        private void Pass(Vector2 from, Vector2 to, float elapsed)
        {
            candidates.Clear();
            if (local != null)
            {
                foreach (var person in local.LocalTargets(from, EntryRadius, true)) candidates.Add(person.Id);
            }
            else foreach (Actor actor in CombatTargeting.CandidateChunks(from, EntryRadius))
                if (actor?.data != null && InRange(actor.current_position, from, EntryRadius)) candidates.Add(actor.id);

            foreach (long id in candidates)
            {
                if (arrived.ContainsKey(id) || Position(id) is not { } point || !InRange(point, from, EntryRadius) ||
                    !Transfer(id, from, to)) continue;
                arrived[id] = elapsed + .45f;
                if(from==entry)outward=elapsed;
                else inward=elapsed;
                if (local != null) { local.Local.Moves++; continue; }
                Vector2 direction = (to - from).normalized;
                Report("渡门通行 · 离开", from, elapsed, direction, id);
                Report("渡门通行 · 抵达", to, elapsed, direction, id);
            }
        }

        private bool Transfer(long id, Vector2 from, Vector2 to)
        {
            if (local != null)
            {
                var body = local.Local.Find(id);
                if (body.Foot.z > .01f || body.Afflicted(local.Now) || body.Weapon != null ||
                    local.Local.FrozenAt(body) || !local.Local.ClearPath(body.Foot, from)) return false;
                body.Move(to);
                return Vector2.Distance(body.Foot, to) < .01f;
            }
            var actor = Map.units.get(id);
            if (!VoidStepCast.CanStand(actor) || actor.isInMagnet() || TimeStopV4.StopsActor(actor) ||
                ActorActionControl.IsBusy(actor.id) || !SkillTargetRelationResolver.IsFriendly(Source, actor, kingdom) ||
                SkillTargetRelationResolver.HasHostileRelation(actor, Source) ||
                !VoidStepCast.RouteIsOpen(actor, Map, actor.current_position, from, scope, Definition) ||
                !Ground(actor, to, scope, Definition)) return false;
            PathFinder.Instance.Cancel(actor);
            actor.stopMovement();
            actor.setPossessedMovement(false);
            actor._jump_time = 0f;
            actor.move_jump_offset = Vector2.zero;
            actor.current_position = to;
            actor.setCurrentTile(Map.GetTile((int)to.x, (int)to.y));
            actor.dirty_current_tile = true;
            actor.checkIsInLiquid();
            actor.updatePos();
            return true;
        }

        /// <summary>使用同一个实际圆形边界检查进门和离门。</summary>
        private static bool InRange(Vector2 point, Vector2 centre, float radius) =>
            (point - centre).sqrMagnitude <= radius * radius;

        /// <summary>建立只覆盖当前门面的像素画布，交给施放统一回收。</summary>
        private PixelWorldCanvas MakeCanvas(Vector2 point)
        {
            var canvas = Own(new PixelWorldCanvas(local?.Visuals.Root ?? Root, "渡门", RenderSortingLayerNames.EffectsTop_5,
                5, Width, Height, Density));
            canvas.Place(point, false);
            return canvas;
        }

        /// <summary>绘制脚下暗盘与竖起的门面，在确认有人通行时加亮两端。</summary>
        private void DrawGate(PixelWorldCanvas canvas, Vector2 at, Vector2 to, float size, float time, float enter, float leave)
        {
            frame.Clear();
            frame.Ground = at.y;
            Vector2 axis = (to-at).normalized;
            GateInk.Passage(frame, new InkPose(Vector2.zero,axis,Vector2.Perpendicular(axis),
                time, Mathf.Max(enter,leave), EntryRadius*size, 0, new(enter,leave),working:size), Pigment.Jade);
            frame.Submit(canvas, new Vector2(Width,Height)*(.5f/Density), Density);
        }

        /// <summary>关闭通行并释放登记，画布由同一个生命周期一并清理。</summary>
        protected override void OnCancel()
        {
            if (local == null) open.Remove(this);
            arrived.Clear();
            candidates.Clear();
        }
    }
}
