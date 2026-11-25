using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Systems;
using Cultiway.Core.SkillLibV3.Effects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.RiceField;

/// <summary>原版城域样板。每处地面接触由同一份位置和时间驱动绘制与伤害。</summary>
public sealed class CityArtCast : PixelWorldCast
{
    private const int Width = 384, Height = 260;
    private const float Density = 4f;
    /// <summary>使用世界时间，结束后建筑和地形由原版继续维护。</summary>
    public const float Duration = 5.7f;

    /// <summary>城市招式分别贡献波次、画法和实际改地图的算法。</summary>
    private sealed class Art(Func<IEnumerable<CityArtBeat>> beats, string contact, ElementComposition element,
        bool swordFocus, CityBeatPainter draw, Func<MapBox, Vector2, float, HashSet<WorldTile>, CityGroundResult> edit)
    {
        internal readonly Func<IEnumerable<CityArtBeat>> Beats = beats;
        internal readonly string Contact = contact;
        internal readonly ElementComposition Element = element;
        internal readonly bool SwordFocus = swordFocus;
        internal readonly CityBeatPainter Draw = draw;
        internal readonly Func<MapBox, Vector2, float, HashSet<WorldTile>, CityGroundResult> Edit = edit;
    }
    private delegate void CityBeatPainter(PixelWorldCanvas floor, PixelWorldCanvas front, Vector2 point, CityArtBeat beat,
        float time, bool land);

    private readonly Art art;
    private readonly HashSet<long> struck = new();
    private readonly HashSet<WorldTile> affectedGround = new();
    private CityArtBeat[] beats;
    private bool[] landContacts;
    private Vector2 center;
    private PixelWorldCanvas floor, front;
    private float previous = -1f;

    private CityArtCast(Art art) => this.art = art;

    /// <summary>各登记一套时点、修改方法和后续画法。</summary>
    internal static void Register()
    {
        Register("city.sky-blades", new Art(CityArtBeat.SwordRain, "巨剑着地", ElementComposition.Static.Iron, true,
            RiceArtDrawing.CityBlade, CityArtTerrain.Cut));
        Register("city.earth-ridge", new Art(CityArtBeat.EarthFront, "岩层抬起", ElementComposition.Static.Earth, false,
            (floor, front, point, beat, time, land) =>
            {
                if (time < beat.At || land) RiceArtDrawing.CityRidge(floor, front, point, beat, time);
            }, CityArtTerrain.Raise));
    }

    /// <summary>城区中心仍要在这套招式的实际施放距离内。</summary>
    private static void Register(string id, Art art) => Algorithms.Register(id, input =>
        (input.Source.current_position - input.Target).sqrMagnitude <= 48f * 48f ? new CityArtCast(art) : null);

    /// <summary>围绕选定城区布置地面和前景画布。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        center = input.Target;
        beats = art.Beats().OrderBy(beat => beat.At).ToArray();
        landContacts = new bool[beats.Length];
        floor = Own(new PixelWorldCanvas(Root, "City Ground", RenderSortingLayerNames.Objects_4, -100, Width, Height, Density));
        front = Own(new PixelWorldCanvas(Root, "City Silhouettes", RenderSortingLayerNames.EffectsTop_5, 1, Width, Height, Density));
        floor.Place(center + Vector2.up * 7f, false);
        front.Place(center + Vector2.up * 7f, false);
        Source.stopMovement();
        Source.lookTowardsPosition(center);
    }

    /// <summary>随世界时间推进接触。绘制扫过各段当前状态。</summary>
    protected override void Advance(float time)
    {
        if (time == previous) return;
        for (int i = 0; i < beats.Length; i++)
            if (previous < beats[i].At && time >= beats[i].At)
                landContacts[i] = Contact(beats[i], time);
        if (time >= Duration)
        {
            Complete();
            return;
        }

        floor.Clear();
        front.Clear();
        Vector2 Offset(Vector2 map) => new(Width * .5f + map.x * Density, Height * .5f + (7f - map.y) * Density);
        RiceArtDrawing.CityFocus(floor, front, Offset(Source.current_position - center), time, art.SwordFocus);
        for (int i = 0; i < beats.Length; i++)
        {
            CityArtBeat beat = beats[i];
            Vector2 point = Offset(beat.Offset);
            art.Draw(floor, front, point, beat, time, landContacts[i]);
        }

        floor.Publish();
        front.Publish();
        previous = time;
    }

    /// <summary>按实际落点结算人物，再把同一次触地交给原版地图。</summary>
    private bool Contact(CityArtBeat beat, float time)
    {
        Vector2 point = center + beat.Offset;
        Report(art.Contact, point, time, Vector2.right);
        foreach (Actor target in Map.units.getSimpleList().ToArray())
        {
            if (struck.Contains(target.id) || (target.current_position - point).sqrMagnitude > beat.Radius * beat.Radius ||
                target.position_height > 1f || !SkillTargetRelationResolver.IsHostile(Source, target)) continue;
            struck.Add(target.id);
            var hit = CombatDamageEffects.PrepareDamage(Source, 64f, art.Element, attackType: AttackType.Other);
            hit.TargetID = target.id;
            hit.ContactPoint = new Vector3(point.x, point.y, 0f);
            var outcome = GetHitEventSystem.Resolve(hit);
            Report("受击", target.current_position, time, Vector2.right, target.id, outcome.HealthLost, outcome.ShieldAbsorbed);
        }

        CityGroundResult result = art.Edit(Map, point, beat.Radius, affectedGround);
        if (result.Changed > 0)
            Report("地块改变", point, time, Vector2.right, kind: EffectEventKind.WorldResult, strength: result.Changed);
        return result.Land;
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
