using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells.Fireball;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.Combat;

internal sealed partial class CombatGroundHazards
{
    private readonly Dictionary<(long Group, long Source), BurningTrail> trails = new();
    private readonly List<(long Group, long Source)> retiredTrails = new();

    /// <summary>只熄灭这一格当下实际存在的余火，返回是否发生相遇。</summary>
    internal static bool Quench(MapBox map, Vector2Int cell)
    {
        if (active == null || map != World.world) return false;
        bool changed = false;
        foreach (Area area in active.areas) changed |= area.Quench(cell);
        foreach (BurningTrail trail in active.trails.Values) changed |= trail.Quench(cell);
        return changed;
    }

    /// <summary>将本次确认的落区并入同一施法的余火带。</summary>
    private void StartTrail(CombatGroundHazard request)
    {
        var key = (request.FireGroup, request.Source);
        if (!trails.TryGetValue(key, out BurningTrail trail))
            trails.Add(key, trail = new BurningTrail(transform, request));
        trail.Add(request);
    }

    private void AdvanceTrails()
    {
        foreach (var pair in trails)
            if (!pair.Value.Advance()) retiredTrails.Add(pair.Key);
        foreach (var group in retiredTrails)
        {
            trails[group].Dispose();
            trails.Remove(group);
        }
        retiredTrails.Clear();
    }

    /// <summary>同阵每格保留最强来源及最晚熄灭时间，所有格子共用一拍结算。</summary>
    private sealed class BurningTrail : IDisposable
    {
        private readonly CombatGroundHazard first;
        private readonly PixelWorldBatch fire;
        private readonly Dictionary<Vector2Int, Ember> cells = new();
        private readonly List<Vector2Int> expired = new();
        private double next;
        private double drawn = double.NegativeInfinity, pulseAt = double.NegativeInfinity;
        private Vector2 minimum, maximum;

        internal BurningTrail(Transform root, CombatGroundHazard first)
        {
            this.first = first;
            minimum = maximum = first.Centre;
            next = first.Map.getCurWorldTime() + first.Affix.First;
            if (PixelWorldBatch.SupportedShader() is { } shader)
                fire = new PixelWorldBatch(root, shader, "余火带 · 显卡地面", RenderSortingLayerNames.Objects_4, -102);
        }

        internal void Add(CombatGroundHazard request)
        {
            double now = request.Map.getCurWorldTime();
            double expiry = now + request.Affix.Duration;
            int count = 0;
            for (int row = Mathf.FloorToInt(request.Centre.y - request.Radius); row <= request.Centre.y + request.Radius; row++)
            for (int column = Mathf.FloorToInt(request.Centre.x - request.Radius); column <= request.Centre.x + request.Radius; column++)
            {
                var cell = new Vector2Int(column, row);
                Vector2 point = (Vector2)cell + Vector2.one * .5f;
                if (request.Shape.DistanceSquared(point - request.Centre) > request.Radius * request.Radius ||
                    !Permitted(request, column, row)) continue;
                if (!cells.TryGetValue(cell, out Ember old) || old.Until <= now ||
                    !Permitted(old.Request, column, row))
                    cells[cell] = new Ember(request, expiry);
                else
                    cells[cell] = new Ember(Strength(request) > Strength(old.Request) ? request : old.Request,
                        Math.Max(expiry, old.Until));
                var tile = request.Map.GetTileSimple(column, row);
                if (tile.Type.burnable) CombatScorches.Mark(tile, 2);
                minimum = Vector2.Min(minimum, point);
                maximum = Vector2.Max(maximum, point);
                count++;
            }
            if (count > 0) Report(request, EffectEventKind.Active, "余火带延展", request.Centre, count);
        }

        internal bool Quench(Vector2Int cell) =>
            cells.TryGetValue(cell, out Ember ember) && cells.Remove(cell) && ember.Until > first.Map.getCurWorldTime();

        internal bool Advance()
        {
            if (first.Map != World.world || cells.Count == 0) return false;
            double now = first.Map.getCurWorldTime();
            if (now < next && now - drawn < 1d / 24d) return true;
            foreach (var pair in cells)
                if (pair.Value.Until <= now || pair.Value.Request.Scope?.IsValid() == false ||
                    !Permitted(pair.Value.Request, pair.Key.x, pair.Key.y)) expired.Add(pair.Key);
            foreach (Vector2Int cell in expired) cells.Remove(cell);
            expired.Clear();
            if (cells.Count == 0) return false;
            if (now >= next)
            {
                next += (Math.Floor((now - next) / first.Affix.Interval) + 1d) * first.Affix.Interval;
                pulseAt = now;
                Pulse();
            }
            Draw(now);
            drawn = now;
            return true;
        }

        /// <summary>从该角色此刻站着的格子选出唯一一份火伤。</summary>
        private void Pulse()
        {
            Vector2 centre = (minimum + maximum) * .5f;
            foreach (Actor actor in CombatTargeting.CandidateChunks(centre, (maximum - centre).magnitude + 1f))
            {
                if (!actor.isAlive() || actor.position_height > .28f || actor.isFlying()) continue;
                Vector2 point = actor.current_position;
                if (!cells.TryGetValue(Vector2Int.FloorToInt(point), out Ember ember)) continue;
                CombatGroundHazard request = ember.Request;
                if (!new CombatTargeting.CastEnemies(request.Source, request.Kingdom, request.NamedTarget).Matches(actor))
                    continue;
                var damage = request.Damage;
                damage.DamageOrigin = DamageOrigin.Reaction;
                long target = actor.id;
                CombatDamageEffects.QueueContact(damage, target, point, request.Strength * request.Affix.DamageRatio,
                    result =>
                    {
                        if (result.HealthLost > 0)
                            Report(request, EffectEventKind.Damage, "余火带受击", point, result.HealthLost, target);
                    });
            }
        }

        /// <summary>地面光带和火簇只覆盖仍然存在余火的格子。</summary>
        private void Draw(double now)
        {
            if (fire == null) return;
            Camera camera = first.Map.camera;
            Vector2 view = camera.transform.position;
            Vector2 half = camera.orthographicSize * new Vector2(camera.aspect, 1f);
            Vector2 low = Vector2Int.FloorToInt(view - half);
            Vector2 high = Vector2Int.CeilToInt(view + half);
            fire.Begin(new Rect(low, high - low), 8f);
            float beat = (float)(now - pulseAt);
            foreach (var pair in cells)
            {
                Vector2 point = (Vector2)pair.Key + Vector2.one * .5f;
                float fade = Mathf.Clamp01((float)(pair.Value.Until - now) / .7f);
                float wave = .5f + .5f * Mathf.Sin((float)now * 8f + point.x * 4.1f + point.y * 3.7f);
                fire.Ember(fire.Pixel(point), fade, wave, beat);
            }
            fire.Publish();
        }

        private static float Strength(CombatGroundHazard request) => request.Damage.Damage * request.Strength;

        private static void Report(CombatGroundHazard request, EffectEventKind kind, string label, Vector2 point,
            float amount, long target = 0)
        {
            if (request.Map != World.world) return;
            var value = new EffectEvent(kind, request.Map.getCurWorldTime(), new Point(point.x, point.y, 0f),
                new Point(request.Direction.x, request.Direction.y, 0f), amount, -1, 0, request.Source, target, label);
            PixelFxExport.Note(request.Definition, request.CastId, in value);
        }

        public void Dispose() => fire?.Dispose();

        private readonly struct Ember(CombatGroundHazard request, double until)
        {
            internal readonly CombatGroundHazard Request = request;
            internal readonly double Until = until;
        }
    }
}
