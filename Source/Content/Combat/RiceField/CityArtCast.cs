using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Systems;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Patch;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.RiceField;

/// <summary>原版城域样板。每处地面接触由同一份位置和时间驱动绘制与伤害。</summary>
public sealed class CityArtCast : MonoBehaviour
{
    private const int Width = 384, Height = 260;
    private const float Density = 4f;
    /// <summary>含起势、全城接触和余势的实际世界秒数。</summary>
    public const float Duration = 5.7f;

    private static readonly List<CityArtCast> Active = new();
    private static bool registered;
    private readonly List<RiceArtFact> facts = new();
    private readonly HashSet<long> struck = new();
    /// <summary>本次已真实改动的地块，交叠处沿用先前落点。</summary>
    private readonly HashSet<WorldTile> affectedGround = new();
    private CityArtBeat[] beats;
    /// <summary>各段落点的实际地面结果，供后续余势选用对应画法。</summary>
    private bool[] landContacts;
    private Actor source;
    private MapBox world;
    private Vector2 center;
    private RiceArtCanvas floor, front;
    private double started;
    private float previous = -1f;
    private bool swords;

    /// <summary>原版地图上已经确认的落点和真实扣血。</summary>
    public IReadOnlyList<RiceArtFact> Facts => facts;
    /// <summary>是否自然结束。</summary>
    public bool Finished { get; private set; }

    /// <summary>在真实地图上启动一次城域样板。</summary>
    /// <param name="actor">施术人物。</param><param name="center">当前选中的城区中心。</param>
    /// <param name="swords">使用剑雨或地脉。</param>
    public static CityArtCast StartCast(Actor actor, Vector2 center, bool swords)
    {
        if (actor == null || !actor.isAlive() || !MapBox.isRenderGameplay() ||
            (actor.current_position - center).sqrMagnitude > 48f * 48f ||
            Active.Any(cast => cast.source == actor)) return null;
        if (!registered)
        {
            PatchMapBox.RegisterActionOnClearWorld(() =>
            {
                foreach (CityArtCast cast in Active.ToArray()) cast.Cancel();
            });
            registered = true;
        }

        var node = new GameObject("Cultiway.CityArt");
        node.transform.SetParent(World.world.transform, false);
        var result = node.AddComponent<CityArtCast>();
        result.source = actor;
        result.world = World.world;
        result.center = center;
        result.swords = swords;
        result.beats = (swords ? CityArtBeat.SwordRain() : CityArtBeat.EarthFront()).ToArray();
        result.landContacts = new bool[result.beats.Length];
        result.floor = new RiceArtCanvas(node.transform, "City Ground", RenderSortingLayerNames.Objects_4, -100, Width, Height, Density);
        result.front = new RiceArtCanvas(node.transform, "City Silhouettes", RenderSortingLayerNames.EffectsTop_5, 1, Width, Height, Density);
        result.floor.Place(center + Vector2.up * 7f, false);
        result.front.Place(center + Vector2.up * 7f, false);
        result.started = result.world.getCurWorldTime();
        actor.stopMovement();
        actor.lookTowardsPosition(center);
        Active.Add(result);
        return result;
    }

    /// <summary>随世界时间推进接触。绘制扫过各段当前状态。</summary>
    private void LateUpdate()
    {
        if (World.world != world || source == null || !source.isAlive())
        {
            Cancel();
            return;
        }

        float time = (float)(world.getCurWorldTime() - started);
        if (time == previous) return;
        if (time >= Duration)
        {
            Finished = true;
            Cancel();
            return;
        }

        for (int i = 0; i < beats.Length; i++)
            if (previous < beats[i].At && time >= beats[i].At)
                landContacts[i] = Contact(beats[i], time);

        floor.Clear();
        front.Clear();
        Vector2 Offset(Vector2 map) => new(Width * .5f + map.x * Density, Height * .5f + (7f - map.y) * Density);
        RiceArtDrawing.CityFocus(floor, front, Offset(source.current_position - center), time, swords);
        for (int i = 0; i < beats.Length; i++)
        {
            CityArtBeat beat = beats[i];
            Vector2 point = Offset(beat.Offset);
            if (swords) RiceArtDrawing.CityBlade(floor, front, point, beat, time, landContacts[i]);
            else if (time < beat.At || landContacts[i]) RiceArtDrawing.CityRidge(floor, front, point, beat, time);
        }

        floor.Publish();
        front.Publish();
        previous = time;
    }

    /// <summary>按实际落点结算人物，再把同一次触地交给原版地图。</summary>
    private bool Contact(CityArtBeat beat, float time)
    {
        Vector2 point = center + beat.Offset;
        string phase = swords ? "巨剑着地" : "岩层抬起";
        Fact(phase, point, time, 0, 0, 0f);
        foreach (Actor target in world.units.getSimpleList().ToArray())
        {
            if (struck.Contains(target.id) || (target.current_position - point).sqrMagnitude > beat.Radius * beat.Radius ||
                target.position_height > 1f || !SkillTargetRelationResolver.IsHostile(source, target)) continue;
            struck.Add(target.id);
            var hit = CombatDamageEffects.PrepareDamage(source, 64f,
                swords ? ElementComposition.Static.Iron : ElementComposition.Static.Earth, attackType: AttackType.Other);
            hit.TargetID = target.id;
            hit.ContactPoint = new Vector3(point.x, point.y, 0f);
            var outcome = GetHitEventSystem.Resolve(hit);
            Fact("受击", target.current_position, time, target.id, outcome.HealthLost, outcome.ShieldAbsorbed);
        }

        return CityArtTerrain.Apply(world, point, beat.Radius, swords, affectedGround);
    }

    /// <summary>将效果出现的位置和实际伤害一起留在实录中。</summary>
    private void Fact(string phase, Vector2 point, float time, long target, int health, float shield)
    {
        double now = world.getCurWorldTime();
        facts.Add(new RiceArtFact(phase, time, now, target, point, health, shield));
        var value = new EffectEvent(target == 0 ? EffectEventKind.Marker : EffectEventKind.Contact, now,
            new System.Numerics.Vector3(point.x, point.y, 0), System.Numerics.Vector3.UnitX,
            health, -1, facts.Count, source.id, target, phase);
        PixelFxExport.Note(swords ? "city.sky-blades" : "city.earth-ridge", source.id, in value);
    }

    /// <summary>恢复原版场景并归还当前效果画布。</summary>
    public void Cancel()
    {
        Active.Remove(this);
        enabled = false;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        Active.Remove(this);
        floor?.Dispose();
        front?.Dispose();
    }
}

/// <summary>城域中一处实际落剑或岩层抬起的资料。</summary>
internal readonly struct CityArtBeat
{
    internal readonly Vector2 Offset;
    internal readonly float At, Radius, Size;
    internal readonly int Seed;

    private CityArtBeat(float x, float y, float at, float radius, float size, int seed)
    {
        Offset = new Vector2(x, y);
        At = at;
        Radius = radius;
        Size = size;
        Seed = seed;
    }

    /// <summary>四排巨剑从西向东越过三片城区。</summary>
    internal static IEnumerable<CityArtBeat> SwordRain()
    {
        for (int row = 0; row < 3; row++)
            for (int rank = 0; rank < 4; rank++)
            {
                int seed = row * 4 + rank;
                bool main = row == 1;
                yield return new CityArtBeat(-25f + 15f * rank + (row - 1) * 2f, 11f - row * 11f,
                    1.65f + rank * .39f + row * .12f, main ? 4.5f : 3.5f, main ? 60f : 43f, seed);
            }
    }

    /// <summary>主裂隙贯穿横街，两道支脉从中段分向城北和城南。</summary>
    internal static IEnumerable<CityArtBeat> EarthFront()
    {
        for (int n = 0; n < 9; n++)
            yield return new CityArtBeat(-28f + 6.4f * n, Mathf.Sin(n * 1.2f) * 1.9f,
                1.34f + .22f * n, 4.2f, n % 3 == 0 ? 47f : 32f, n);
        for (int side = -1; side <= 1; side += 2)
            for (int n = 0; n < 5; n++)
                yield return new CityArtBeat(-14f + 8.2f * n, side * (5f + n * 2f),
                    1.91f + .29f * n, 3.6f, n % 2 == 0 ? 41f : 31f, side * 5 + 25 + n);
    }
}
