using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SpellV4Catalog
{
    /// <summary>一次编排可以持续布置的最长时间，限制在场效果和人物占用。</summary>
    private const int MaximumWindow = 2600;

    /// <summary>足够的起手时间留给预警和读招。</summary>
    internal static int TempoLimit(float windup) => Mathf.Min(150, Mathf.FloorToInt(windup * 1000f - 43f));

    /// <summary>按共用的起手比例和下限选出初次领悟的快慢。</summary>
    internal static SpellV4Cadence OpeningTempo(float windup, int limit) =>
        new() { Layout = SpellV4Layout.Tempo, Extent = Mathf.Clamp(Mathf.RoundToInt(windup * 310f), 20, limit) };

    /// <summary>一次领悟让已有的起手词条再缩短一拍。</summary>
    internal static SpellV4Cadence ImproveTempo(SpellV4Cadence cadence, int limit)
    {
        cadence.Extent = Math.Min(limit, cadence.Extent + 32);
        return cadence;
    }

    /// <summary>从扇面中段向两侧交错排开；人物投射物和四代术式共用。</summary>
    internal static int SpreadAngle(int index, int count, int extent)
    {
        int middle = (count - 1) / 2;
        int rank = middle + (index % 2 == 0 ? -index / 2 : (index + 1) / 2);
        return Mathf.RoundToInt((2f * rank / (count - 1) - 1f) * extent);
    }

    /// <summary>全目录从实际目标、移动和作用方式得到新编排可用的布局。</summary>
    internal static IEnumerable<SpellV4Cadence> ArrangementOptions(string basis)
    {
        if (!bases.TryGetValue(basis, out var entry)) yield break;
        var (definition, recipe) = entry;
        if (definition.PayOnEffect || recipe.SingleActivation) yield break;
        if (recipe.Shape is IWorldSpellBody)
        {
            if (recipe.Shape is IWorldSpellRoute { ContinuesFromArrival: true } &&
                MinimumBeat(recipe, SpellV4Layout.Route) <= MaximumWindow)
            {
                var route = OpeningCadence(basis, SpellV4Layout.Route);
                yield return route;
                route.Extent = -route.Extent;
                yield return route;
            }
            yield break;
        }

        if (ExtentLimit(basis, SpellV4Layout.Tempo) >= 20)
            yield return OpeningCadence(basis, SpellV4Layout.Tempo);
        bool flight = GroupFor(definition, recipe) is GroupMode.NativeFlight or GroupMode.RoutedFlight;
        if (flight) yield return OpeningCadence(basis, SpellV4Layout.Ring);
        if (recipe.Count != 1 && recipe.Source == null) yield break;
        if (recipe.SharesEffect) yield return OpeningCadence(basis, SpellV4Layout.Pulse);
        if (!AllowsSlots(definition) || definition.Range < 2.2f) yield break;

        if (UsesSlot(recipe))
        {
            yield return OpeningCadence(basis, SpellV4Layout.Line);
            yield return OpeningCadence(basis, SpellV4Layout.Column);
            yield return OpeningCadence(basis, SpellV4Layout.BentLine);
            if (recipe.Shape is IWorldSpellGroundBurst)
            {
                yield return OpeningCadence(basis, SpellV4Layout.GroundEven);
                yield return OpeningCadence(basis, SpellV4Layout.GroundScatter);
                yield return OpeningCadence(basis, SpellV4Layout.GroundHits);
            }
        }
        else if (Launches(recipe))
        {
            yield return OpeningCadence(basis, SpellV4Layout.Column);
            yield return OpeningCadence(basis, SpellV4Layout.Fan);
            if (!flight && recipe.Shape is not (IWorldSpellLaunch or IWorldSpellContacts))
                yield return OpeningCadence(basis, SpellV4Layout.Ring);
        }
    }

    /// <summary>新词条在原术适合的起始时间附近挑选具体节拍。</summary>
    internal static SpellV4Cadence VaryCadence(string basis, SpellV4Cadence cadence, System.Random random)
    {
        if (cadence.Layout == SpellV4Layout.Tempo) return cadence;
        cadence.Interval = Math.Min(MaximumWindow, cadence.Interval + random.Next(0, 106));
        cadence.Duration = Mathf.Clamp(cadence.Duration + random.Next(-120, 241), cadence.Interval, MaximumWindow);
        cadence.Together = CanFireTogether(cadence) && random.Next(cadence.Layout == SpellV4Layout.Ring ? 2 : 4) == 0;
        return cadence;
    }

    /// <summary>在同一阵形上分别尝试延长、加快和扩宽。已经达到边界的方向不产生新成品。</summary>
    internal static IEnumerable<SpellV4Cadence> ImproveCadence(SpellV4Design design)
    {
        SpellV4Cadence? original = design.Cadence ?? ReadLegacyCadence(design);
        if (original is not { } cadence) yield break;
        string basis = design.Basis;
        int limit = ExtentLimit(basis, cadence.Layout);
        var improved = cadence;
        if (cadence.Layout == SpellV4Layout.Tempo)
        {
            improved = ImproveTempo(cadence, limit);
            if (improved.Extent > cadence.Extent) yield return improved;
            yield break;
        }

        if (cadence.Layout == SpellV4Layout.Ring)
        {
            improved.Together = !cadence.Together;
            yield return improved;
            improved = cadence;
        }
        if (cadence.Duration < MaximumWindow)
        {
            improved.Duration = Mathf.Min(MaximumWindow, cadence.Duration + Math.Max(cadence.Interval, 460));
            if (improved.Count > cadence.Count && HasDistinctPositions(improved)) yield return improved;
        }
        improved = cadence;
        improved.Interval = Math.Max(MinimumBeat(bases[basis].Recipe, cadence.Layout), cadence.Interval * 3 / 4);
        if (improved.Interval < cadence.Interval && HasDistinctPositions(improved) &&
            (!improved.Together || improved.Count > cadence.Count)) yield return improved;

        improved = cadence;
        improved.Extent = Math.Sign(cadence.Extent) * Math.Min(limit, Math.Abs(cadence.Extent) + 4);
        if (improved.Extent != cadence.Extent && HasDistinctPositions(improved)) yield return improved;
    }

    /// <summary>旧成品继续用原阵位，只在有人推演时识别它原来的打法。</summary>
    private static SpellV4Cadence? ReadLegacyCadence(SpellV4Design design)
    {
        if (design.Arrangement is not { } old) return null;
        SpellSlot[] slots = old.Slots;
        SpellV4Layout layout = old.Mode switch
        {
            SpellArrangementMode.Tempo => SpellV4Layout.Tempo,
            SpellArrangementMode.Route => SpellV4Layout.Route,
            SpellArrangementMode.Pulse => SpellV4Layout.Pulse,
            _ when slots.All(slot => slot.Side == 0 && slot.Turn == 0) => SpellV4Layout.Column,
            _ when slots.All(slot => slot.Side == 0 && slot.Forward == 0) => SpellV4Layout.Fan,
            _ when slots.All(slot => slot.Turn == 0) => SpellV4Layout.Line,
            _ => SpellV4Layout.BentLine,
        };
        var cadence = OpeningCadence(design.Basis, layout);
        if (layout == SpellV4Layout.Tempo)
        {
            cadence.Extent = -old.Preparation;
            return cadence;
        }
        cadence.Together = slots[^1].Delay == 0;
        int sampledBeat = slots.Zip(slots.Skip(1), (first, next) => next.Delay - first.Delay)
            .Where(gap => gap > 0).DefaultIfEmpty(cadence.Interval).Min();
        cadence.Interval = Math.Max(MinimumBeat(bases[design.Basis].Recipe, layout), sampledBeat);
        cadence.Duration = cadence.Interval * (slots.Length - 1);
        cadence.Extent = layout switch
        {
            SpellV4Layout.Route => slots[0].Side,
            SpellV4Layout.Fan => slots.Max(slot => Math.Abs(slot.Turn)),
            SpellV4Layout.Column => slots.Max(slot => Math.Abs(slot.Forward)),
            SpellV4Layout.Line or SpellV4Layout.BentLine => slots.Max(slot => Math.Abs(slot.Side)),
            _ => 0,
        };
        return cadence;
    }

    /// <summary>生成新领悟的起始节拍，预留进一步加速的空间。</summary>
    private static SpellV4Cadence OpeningCadence(string basis, SpellV4Layout layout)
    {
        var (definition, recipe) = bases[basis];
        int limit = ExtentLimit(basis, layout);
        if (layout == SpellV4Layout.Tempo)
            return OpeningTempo(recipe.Windup, limit);

        int beat = Mathf.Min(MaximumWindow, MinimumBeat(recipe, layout) + 90);
        int extent = layout switch
        {
            SpellV4Layout.Route => 3,
            SpellV4Layout.Fan => 13,
            SpellV4Layout.Ring => 11,
            SpellV4Layout.Pulse or SpellV4Layout.GroundHits => 0,
            _ => Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(definition.Range * .55f, definition.Radius * 2.8f)), 4, limit),
        };
        if (recipe.Contact.Barrier > 0f && layout is SpellV4Layout.Line or SpellV4Layout.BentLine)
        {
            var frame = new SpellFrame(Vector3.zero, Vector2.right, recipe.Size, 0f, 0f, 0);
            extent = Mathf.Clamp(Mathf.RoundToInt(recipe.Shape.Measure(frame).Half.x * 5f), extent, limit);
        }
        return new SpellV4Cadence { Layout = layout, Interval = beat, Extent = extent,
            Duration = Mathf.Clamp(500 + beat / 2, beat, MaximumWindow) };
    }

    /// <summary>人物要来得及再次发力，分段移动还要等前一段真正收束。</summary>
    private static int MinimumBeat(SpellRecipe recipe, SpellV4Layout layout) => layout == SpellV4Layout.Route
        ? Mathf.CeilToInt((recipe.Windup + recipe.Duration + recipe.AfterTravel + .09f) * 1000f)
        : layout == SpellV4Layout.Ring ? SpellRingFormation.MinimumBeat :
            Mathf.Max(layout == SpellV4Layout.Pulse ? 340 : 240, Mathf.CeilToInt((recipe.Windup - (recipe.Source?.LockAhead ?? 0f)) * 1000f) + 40);

    /// <summary>横向、纵向和朝向受原术的距离与阵位精度约束。</summary>
    private static int ExtentLimit(string basis, SpellV4Layout layout)
    {
        var (definition, recipe) = bases[basis];
        return layout switch
        {
            SpellV4Layout.Tempo => TempoLimit(recipe.Windup),
            SpellV4Layout.Pulse or SpellV4Layout.GroundHits => 0,
            SpellV4Layout.Fan => 25,
            SpellV4Layout.Ring => 24,
            SpellV4Layout.Route => 4,
            SpellV4Layout.Column => Mathf.Clamp(Mathf.FloorToInt(definition.Range * 2f) + 3, 4, 24),
            _ => Mathf.Clamp(Mathf.FloorToInt(definition.Range * 2.8f) + 3, 4, 24),
        };
    }

    /// <summary>只有独立落地之术能在施法者出手后自行展开。</summary>
    private static bool IsIndependent(SpellRecipe recipe, SpellV4Layout layout) =>
        (layout is SpellV4Layout.Fan or SpellV4Layout.Line or SpellV4Layout.Column or SpellV4Layout.BentLine or
            SpellV4Layout.GroundEven or SpellV4Layout.GroundScatter or SpellV4Layout.GroundHits) &&
        UsesSlot(recipe) && !Launches(recipe);

    /// <summary>阵位按整角或四分之一格存放，空间太密时两份会落在同一点。</summary>
    private static bool HasDistinctPositions(SpellV4Cadence cadence) => cadence.Mode != SpellArrangementMode.Spread ||
        cadence.GroundPattern == SpellGroundPattern.HitSites || cadence.Count <= Math.Abs(cadence.Extent) * 2 + 1;

    /// <summary>演武在当前术式的副本上试排，已有编排仅调整齐发开关，原术与存档不受影响。</summary>
    internal static CompiledSpellV4 PreviewCadence(string id, bool together)
    {
        var design = SpellV4Creations.DesignOf(id)?.CopyForEdit() ?? new SpellV4Design { Basis = id };
        if (design.IsKnight || design.Swarm != null || design.Arrangement != null) return null;
        var cadence = design.Cadence ?? ArrangementOptions(design.Basis).FirstOrDefault(CanFireTogether);
        if (!CanFireTogether(cadence)) return null;
        design.Rules = 3;
        cadence.Together = together;
        design.Cadence = cadence;
        return SpellV4Creations.TryCompile(design);
    }

    private static bool CanFireTogether(SpellV4Cadence cadence) =>
        cadence.Mode is SpellArrangementMode.Spread or SpellArrangementMode.Ring;

    internal static bool ConflictsWithRing(string affix) => IsOpening(affix) || affix == "sky_fall";

    /// <summary>先验证保存参数与实际原术，再从零拍开始排出时间和位置。</summary>
    private static SpellRecipe ApplyCadence(string basis, SpellRecipe recipe, SpellV4Cadence cadence)
    {
        if (!ArrangementOptions(basis).Any(option => option.Layout == cadence.Layout) ||
            InvalidParameters(cadence, ExtentLimit(basis, cadence.Layout)))
            throw new InvalidDataException("节拍或阵形超出原术允许的范围");

        if (cadence.Layout == SpellV4Layout.Tempo)
        {
            recipe.Windup -= cadence.Extent * .001f;
            return recipe;
        }

        var slots = new SpellSlot[cadence.Count];
        for (int i = 0; i < slots.Length; i++)
        {
            int delay = SpellReleaseCadence.SlotDelay(i, cadence.Together, cadence.Interval);
            if (cadence.Layout == SpellV4Layout.Route)
            {
                float progress = (i + 1f) / slots.Length;
                slots[i] = new SpellSlot(Mathf.RoundToInt(progress * 1000f),
                    Mathf.RoundToInt(Mathf.Sin(progress * Mathf.PI) * cadence.Extent), 0, delay);
                continue;
            }
            if (cadence.GroundPattern != SpellGroundPattern.Native)
            {
                Vector2 offsetInCircle = GroundBurstV4.NativeOffset(cadence.GroundPattern, i, slots.Length) * cadence.Extent;
                slots[i] = new SpellSlot(Mathf.RoundToInt(offsetInCircle.x), Mathf.RoundToInt(offsetInCircle.y), 0, delay);
                continue;
            }
            // 纵列从近到远，其余空间阵形从中心向两翼展开。
            int middle = (slots.Length - 1) / 2;
            int rank = cadence.Layout == SpellV4Layout.Column ? i : middle + (i % 2 == 0 ? -i / 2 : (i + 1) / 2);
            int offset = Mathf.RoundToInt((2f * rank / (slots.Length - 1) - 1f) * cadence.Extent);
            slots[i] = cadence.Layout switch
            {
                SpellV4Layout.Fan => new SpellSlot(0, 0, SpreadAngle(i, slots.Length, cadence.Extent), delay),
                SpellV4Layout.Line => new SpellSlot(0, offset, 0, delay),
                SpellV4Layout.Column => new SpellSlot(offset, 0, 0, delay),
                SpellV4Layout.BentLine => new SpellSlot(2 - Mathf.RoundToInt(4f * Math.Abs(offset) / cadence.Extent),
                    offset, Mathf.RoundToInt(12f * offset / cadence.Extent), delay),
                _ => new SpellSlot(0, 0, 0, delay),
            };
        }
        recipe.Count = slots.Length;
        recipe.Interval = cadence.Interval * .001f;
        recipe.Arrangement = new SpellArrangement { Mode = cadence.Mode, Slots = slots,
            Independent = IsIndependent(bases[basis].Recipe, cadence.Layout), EvenShares = cadence.Layout == SpellV4Layout.Pulse,
            GroundPattern = cadence.GroundPattern, RingRadius = cadence.Layout == SpellV4Layout.Ring ? cadence.Extent * .25f : 0f };
        if (cadence.Layout == SpellV4Layout.Ring)
        {
            var (definition, original) = bases[basis];
            recipe.Arrangement.ExpandVolleys(original);
            recipe.Count = recipe.Arrangement.Slots.Length;
            if (original.Count > 1) recipe.Interval = original.Interval;
            FormProjectiles(definition, original, recipe);
        }
        return recipe;

        bool InvalidParameters(SpellV4Cadence value, int limit)
        {
            if (value.Layout == SpellV4Layout.Tempo)
                return value.Extent < 20 || value.Extent > limit || value.Interval != 0 || value.Duration != 0 || value.Together;
            return value.Interval < MinimumBeat(recipe, value.Layout) || value.Duration < value.Interval ||
                value.Duration > MaximumWindow || value.Layout == SpellV4Layout.Ring && value.Count * recipe.Count > SpellSwarm.MaxParts || value.Extent < (value.Layout == SpellV4Layout.Route ? -limit : 0) ||
                value.Extent > limit || value.Together && !CanFireTogether(value) || !HasDistinctPositions(value);
        }
    }
}
