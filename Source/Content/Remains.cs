using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.AIGC;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Semantics;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>同一次真实死亡的身体份额。准备阶段只取数，回生和交割只允许其中一种结果。</summary>
internal sealed class Remains
{
    /// <summary>原主、原地、接收方和无人接手时的当地城市。</summary>
    public long Source, Space, Receiver, City;
    /// <summary>当地脚点，未使用主图停放位置。</summary>
    public float X, Y;
    /// <summary>全躯可提炼量及原本申请的篇章。</summary>
    public int Units;
    /// <summary>整具认领必须在击杀和交付时都保持该版本有效。</summary>
    public string Claim;
    /// <summary>独占消化所需的真实主根和原始强度。未交付前只读。</summary>
    public int Element;
    /// <summary>只能从这一具原身上取得一次的灵根份额。</summary>
    public float Strength;
    /// <summary>取得处置权后才可用的故人旧术。没有人申请时不留资料。</summary>
    public Artifacts.Pledges.Memory Echo;
    /// <summary>直接吞食的请求和体内可取的精华。</summary>
    public bool Devour;
    /// <summary>精华的原始来源。</summary>
    public string Fragment;
    /// <summary>实物原主资料。</summary>
    public string Name, Species;
    /// <summary>来源人物出生时刻。</summary>
    public double Created;
    /// <summary>尚未创建实物的拆分方案，回生成功时整份作废。</summary>
    public List<Part> Parts;
    /// <summary>结算权随结果消耗，不由调用次数决定。</summary>
    private bool settled;

    /// <summary>按交付前的身体冻结材料，不持有实体和原版对象。</summary>
    internal sealed class Part
    {
        /// <summary>器形、器官、固定名称。</summary>
        public string Shape, Organ, Name;
        /// <summary>材料批次。</summary>
        public MaterialLot Lot;
        /// <summary>品阶。</summary>
        public ItemLevel Level;
        /// <summary>耐久年限。</summary>
        public float Lifetime;
        /// <summary>妖丹凝成轮次，普通材料为空。</summary>
        public int? CoreCycle;
        /// <summary>灵根组成。</summary>
        public float[] Root;
        /// <summary>主件继承的仙基。</summary>
        public XianBase? Foundation;
        /// <summary>主件继承的金丹。</summary>
        public Jindan? Core;

        /// <summary>只有实际获准的部件才创建一份实物。</summary>
        internal void Deliver(Remains body, IHasInventory target)
        {
            if (CoreCycle is { } cycle && !YaoDigestionService.CoreAvailable(body.Source, cycle)) return;
            var builder = SpecialItemUtils.StartBuild(Shape, body.Created, body.Name, Lifetime, body.Species)
                .AddTag<TagIngredient>().AddComponent(Lot).AddComponent(Level);
            if (Root != null) builder.AddComponent(new ElementRoot(Root));
            if (Foundation.HasValue) builder.AddComponent(Foundation.Value);
            if (Core.HasValue) builder.AddComponent(Core.Value);
            var item = builder.Build();
            IngredientColorService.Apply(item);
            item.AddComponent(new EntityName(Name ?? IngredientNameGenerator.GenerateDefaultName(item)));
            target.AddSpecialItem(item);
            if (CoreCycle.HasValue) YaoDigestionService.CoreDelivered(body.Source, CoreCycle.Value);
            if (Organ != null) YaoDigestionService.Harvested(body.Source, Organ);
        }
    }

    /// <summary>排除没有独立身体的载体。已有的保命阶段先处理，不靠死亡补丁把人重新拉起。</summary>
    internal static bool HasBody(ActorExtend person) => !person.HasComponent<YuanshenSoulCarrierState>() &&
        !person.HasComponent<YuanyingSoulState>() && !person.HasComponent<YuanshenTrueDeathState>() &&
        !YuanshenLifecycleService.IsBodiless(person) && !YaoNirvanaService.CapturePhase(person).HasValue;

    /// <summary>死亡前冻结属地、实物和申请。原版清除城市和凶手后仍可据此交割。</summary>
    internal static Remains Prepare(Actor actor)
    {
        if (actor?.data == null || !actor.isAlive() || actor.current_tile == null || Actors.Carriers.Contains(actor.asset)) return null;
        var owner = actor.GetExtend();
        if (!HasBody(owner)) return null;
        var worlds = ModClass.I.SubWorldManager;
        long space = 0;
        Vector3 point = actor.current_tile.posV3;
        if (worlds.IsAway(actor))
        {
            if (!worlds.Locate(actor, out var room, out point)) return null;
            space = room.InstanceId;
        }
        var attacker = actor.attackedBy;
        var killer = attacker != null && attacker.isActor() ? attacker.a : null;
        if (killer == actor || killer != null && (!killer.isAlive() ||
            !FormationSpace.Together(actor, killer, out _, out _, out _))) killer = null;
        var city = space == 0 ? attacker != null && attacker.hasCity() ? attacker.getCity() : actor.city : null;
        var parts = killer != null || city != null ? Patch.PatchActor.PrepareParts(owner) : null;
        var result = new Remains
        {
            Source = actor.id, Space = space, X = point.x, Y = point.y, Receiver = killer?.id ?? 0,
            City = city?.id ?? 0, Fragment = YaoDigestionService.MatchFragment(owner),
            Devour = YaoDigestionService.TakeRequest(actor, killer), Parts = parts
        };
        if (parts is { Count: > 0 })
        {
            result.Created = actor.data.created_time;
            result.Name = actor.getName();
            result.Species = actor.asset.id;
        }
        if (killer != null && !actor.hasHealth() && (owner.HasCultisys<Xian>() || owner.HasCultisys<Yao>()) &&
            Crafting.PlantHarvest.Kind(actor) == null)
        {
            result.Echo = Artifacts.Pledges.Prepare(owner, killer.GetExtend());
            var applicant = PracticeShares.Claimant(killer.GetExtend());
            result.Claim = applicant?.id;
            if (applicant?.Clause is { Use: Libraries.PracticeUse.Digest } &&
                owner.TryGetComponent(out ElementRoot root))
                for (int i = 0; i < 8; i++)
                    if (root[i] > result.Strength) { result.Element = i; result.Strength = root[i]; }
            result.Units = 8 + Mathf.Clamp((int)owner.GetPowerLevel(), 0, 8) * 2;
        }
        return result;
    }

    /// <summary>死亡确认后先沉积，再由修炼方式从真实库存领取。回生保护期间不动身体。</summary>
    internal void Confirm(Actor victim, ReviveAllyV4.Fallen window)
    {
        if (victim.isAlive() || victim.data?.id != Source) return;
        if (Space == 0)
        {
            var tile = World.world.GetTile(Mathf.FloorToInt(X), Mathf.FloorToInt(Y));
            if (tile != null)
            {
                Deposit(tile.tile_id, 1);
                if (Recipient() is { } killer) CultivateMethodTriggers.OnKill(killer, victim, tile.pos);
            }
        }
        if (window == null) Release();
        else
        {
            window.Body = this;
            ReviveAllyV4.Remember(window);
        }
    }

    /// <summary>现场与名册都只按确认的死亡人数和实际落点写地表。</summary>
    internal static void Deposit(int tile, int count)
    {
        if (count > 0) SpiritFlow.Deposit(tile, CultivationResources.DeathDirtyWakanYield * count, 1);
    }

    /// <summary>不允许在别的世界或替身上领取原物。</summary>
    private ActorExtend Recipient()
    {
        if (Receiver <= 0 || World.world.units.get(Receiver) is not { } actor || !actor.isAlive()) return null;
        var worlds = ModClass.I.SubWorldManager;
        if (Space == 0 ? worlds.IsAway(actor) : !worlds.Locate(actor, out var room, out _) || room.InstanceId != Space)
            return null;
        return actor.GetExtend();
    }

    /// <summary>整具优先于拆分。直接吞食排除对应部位，妖丹仍按凝成轮次复核。</summary>
    internal void Release()
    {
        if (settled) return;
        settled = true;
        OpportunityWorld.Current.EndLink(Source);
        var recipient = Recipient();
        if (recipient != null && Echo != null) Artifacts.Pledges.Capture(recipient, Echo);
        if (recipient != null && Claim != null && PracticeShares.TakeWhole(recipient, this)) return;
        YaoDigestionService.Deposit(Source, new Vector2(X, Y), Fragment, Devour ? recipient : null, Space != 0);
        if (Parts == null) return;
        IHasInventory target = recipient;
        if (target == null && City > 0 && World.world.cities.get(City) is { } city && city.isAlive())
            target = city.GetExtend();
        if (target == null) return;
        var swallowed = YaoDigestionService.Swallowed(Source);
        foreach (var part in Parts)
            if (part.Organ == null || part.Organ != swallowed) part.Deliver(this, target);
    }
}
