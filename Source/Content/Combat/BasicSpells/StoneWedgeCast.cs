using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从指定建筑外侧顶出一块短石楔，接触建筑占地边缘时只结算一次。</summary>
internal sealed partial class StoneWedgeCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.StoneWedge", "element_root/earth",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#c9a57c")
        {
            DistinctTiles = true, Sequential = true, Power = true, Release = RiseAt, Effect = HitAt,
            GroundContact = true,
            VisualScale = true, VisualGrowth = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
            Create = (input, target, _, look, _) => CreateWithAppearance(input, target, look),
        },
    };

    /// <summary>基础法术和实录使用的正式编号。</summary>
    internal const string AbilityId = "basic.stone_wedge";

    /// <summary>一次施放的灵力费用和点选距离。</summary>
    internal const float Cost = 6f, Range = 5f;

    /// <summary>石楔开始顶出、抵达建筑以及两种收势的世界秒数。</summary>
    internal const float RiseAt = .11f, HitAt = .25f, HitRecovery = .31f, EmptyRecovery = .23f;

    /// <summary>巨相命中后留出岩脊逐层回落的时间。</summary>
    internal const float GrandHitRecovery = .62f;

    /// <summary>石楔前沿实际接触的离地高度。</summary>
    internal const float ContactHeight = .41f;

    /// <summary>一次实际接触交给原版结算的基础伤害。</summary>
    internal const float Damage = 24f;

    /// <summary>正式点选和支付时已经锁定的建筑资料、边缘及相邻地面。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Site site;
    /// <summary>巨相只改变楔体演出，实际碰撞仍取锁定的墙边。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>本次绘制的脚点和画层。</summary>
    private Vector2 root;
    private StoneWedgeDrawing drawing;

    /// <summary>本次顶出的进度、收势开始时间和确认的扣血。</summary>
    private float time, raised, resolvedAt = -1f;
    private int healthLost;

    /// <summary>保留受理当下的选点资料及锁定结果。</summary>
    /// <param name="order">正式点选。</param>
    /// <param name="site">核对过的建筑边缘和地面。</param>
    /// <param name="appearance">岩体的外观倍率和生长时间。</param>
    private StoneWedgeCast(ActiveAbilityTarget order, Site site, SpellAppearance appearance)
    {
        this.order = order;
        this.site = site;
        this.appearance = appearance;
    }

    /// <summary>在支付前确认点击格确实属于敌方建筑，且建筑外侧有可起楔的实地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="order">点地入口交付的瞄准和地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order) => TryLock(source, order, out _);

    /// <summary>启动时固定唯一一座建筑和实际边缘，供准备期和结算使用。</summary>
    /// <param name="input">正式施放交付的来源。</param>
    /// <param name="order">点地入口交付的原始请求。</param>
    internal static StoneWedgeCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        CreateWithAppearance(input, order, default);

    /// <summary>词条同样先经过原术锁边，再创建对应外观。</summary>
    /// <param name="input">正式施放交付的来源。</param>
    /// <param name="order">点地入口交付的原始请求。</param>
    /// <param name="look">本阵位的外观。</param>
    private static StoneWedgeCast CreateWithAppearance(PixelWorldCastInput input, ActiveAbilityTarget order,
        SpellAppearance look) =>
        TryLock(input.Source, order, out Site site) ? new StoneWedgeCast(order, site, look) : null;

    /// <summary>保留根部位置，并记录已经锁定的那一面。</summary>
    /// <param name="input">正式施放的来源与选点。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        root = site.Root;
        drawing = Own(new StoneWedgeDrawing(Root, unchecked((int)Id), appearance));
        Report("石楔锁边", site.Contact, 0f, site.Forward, site.Id, kind: EffectEventKind.Preparing);
    }

    /// <summary>先用实时世界检查原锁点，再推进石楔。进入收势后只更新画面。</summary>
    /// <param name="elapsed">支付并开始施放后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (resolvedAt < 0f)
        {
            if (TryObstruction(Source.current_position, out Vector2 stop, out Vector2 footing))
                Miss("石楔隔墙", stop, footing, EffectEventKind.Clash);
            else if (!ReferenceEquals(site.Cell.building, site.Building) || site.Building.id != site.Id ||
                     !CanStrike(Source.kingdom, site.Building))
                Miss("石楔目标失效", root, root, EffectEventKind.WorldResult);
            else if (time >= HitAt)
            {
                if (raised == 0f) Release();
                raised = 1f;
                Strike();
            }
            else if (time >= RiseAt)
            {
                if (raised == 0f) Release();
                raised = Mathf.Lerp(.04f, 1f, Mathf.Pow(Mathf.InverseLerp(RiseAt, HitAt, time), 1.6f));
            }
        }

        float after = time - resolvedAt;
        float recovery = healthLost > 0
            ? appearance.Target > 1f ? GrandHitRecovery : HitRecovery
            : EmptyRecovery;
        if (resolvedAt >= 0f && after >= recovery)
        {
            Report("石楔回收", root, time, site.Forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        if (CanRoot(TileAt(Map, root), order.WorldScope))
            drawing.Draw(root, site.Forward, site.Contact, time, raised, resolvedAt < 0f ? -1f : after, healthLost > 0);
        else
            drawing.Clear();
    }

    /// <summary>标记岩面开始从相邻实地抬起的实机时点。</summary>
    private void Release() => Report("石楔顶出", root, time, site.Forward, site.Id, kind: EffectEventKind.Released);

    /// <summary>打一笔原版普通建筑伤害，从实际血量差确认结果。</summary>
    private void Strike()
    {
        Building building = site.Building;
        int before = building.getHealth();
        resolvedAt = time;
        Report("石楔接触", site.Contact, time, site.Forward, site.Id, kind: EffectEventKind.Contact,
            height: ContactHeight);
        ReportResult(SpellResultKind.GroundContact, root, site.Forward);
        building.getHit(Mathf.Max(1f, Damage * order.RuntimeData.ResolveEffectScale()),
            pAttackType: AttackType.Other, pAttacker: Source);
        healthLost = before - building.getHealth();
        if (healthLost > 0)
        {
            Report("石楔建筑受伤", site.Contact, time, site.Forward, site.Id, healthLost,
                kind: EffectEventKind.Damage, height: ContactHeight);
            ReportResult(SpellResultKind.Damage, site.Contact, site.Forward, site.Id, healthLost, height: ContactHeight);
        }
        else
            Report("石楔空收", root, time, site.Forward, site.Id, kind: EffectEventKind.Recovering);
    }

    /// <summary>记下真正的挡点或失效位置，并把余势收在仍可立楔的实地。</summary>
    /// <param name="reason">实录中的失效原因。</param>
    /// <param name="point">实际挡面或原起楔点。</param>
    /// <param name="footing">可以收势的实际地面。</param>
    /// <param name="kind">实录的事件类别。</param>
    private void Miss(string reason, Vector2 point, Vector2 footing, EffectEventKind kind)
    {
        if (raised > 0f && CanRoot(TileAt(Map, root), order.WorldScope)) footing = root;
        if (root != footing) raised = 0f;
        root = footing;
        resolvedAt = time;
        Report(reason, point, time, site.Forward, site.Id, kind: kind);
        Report("石楔空收", root, time, site.Forward, site.Id, kind: EffectEventKind.Recovering);
    }
}
