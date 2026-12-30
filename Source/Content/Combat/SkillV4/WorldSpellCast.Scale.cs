using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast : ISpellScaleSource
{
    /// <summary>本次施放的境界投入，跟随原始施术者或封存的功力。</summary>
    private float? capacity;

    /// <summary>有明确封存功力时只读封存值。常规施法复用境界范围成长的来源。</summary>
    private float ResolveCapacity()
    {
        if (order.WorldScope != null) return 1f;
        if (PowerLevel.HasValue) return BattleSpellScale.SealedCapacity(PowerLevel.Value);
        if (LocalCaster != null) return LocalCaster.ScaleCapacity;
        return Caster == null ? 1f : BattleSpellScale.Capacity(Caster.GetExtend());
    }

    /// <summary>沿实际出口取当地洁净灵气。每份仅有一次离手，挡面则只收确认过的拦截量。</summary>
    private void ObserveScale(SpellInstance part, in SpellEvent result)
    {
        var changes = part.Recipe.Changes;
        if (result.Kind == SpellEventKind.Released && (changes & ScaleChange.Absorb) != 0 &&
            Allows(result.Point))
        {
            const float limit = 8f;
            float amount = 0f;
            if (Local != null) amount = Local.WithdrawClean(result.Point, limit);
            else if (WorldWakanService.IsInitialized && Tile(result.Point)?.data is { } data)
                amount = WorldWakanService.WithdrawClean(data.tile_id, limit);
            if (amount > 0f) part.Accumulate(amount * .25f);
        }
        if (result.Kind == SpellEventKind.Intercepted && result.Amount > 0f && !part.Ended && part.Barrier > 0f &&
            (changes & ScaleChange.Store) != 0)
            part.Accumulate(result.Amount / Mathf.Max(1f, part.Recipe.Contact.Barrier));
        if (Local == null && (result.Kind is SpellEventKind.Released or SpellEventKind.Ground or SpellEventKind.Intercepted or
            SpellEventKind.Split || result.Kind == SpellEventKind.Actor && changes != ScaleChange.None))
            Report($"V4 Scale · {part.Step.Index}", result.Point, part.Frame.Age, part.Frame.Forward,
                strength: SpellScale.Horizontal(part.Frame.Size), height: result.Point.z);
    }

    /// <summary>编排额外增加的阵位分摊增长，原生组内保留原来的节拍与份额。</summary>
    public SpellRecipe Allocate(SpellRecipe recipe, int depth)
    {
        if (recipe.Allocated) return recipe;
        float supply = capacity ??= ResolveCapacity();
        // 每段后招由它自己的付款与汇聚决定。递归子体不能再领取一份完整境界增量。
        if (depth > 0) supply = 1f;
        else if (!PowerLevel.HasValue && reflectionCount == 0 && !detached)
            recipe = ManualTraining.Invocation.Apply(PresentAuthor, ability, recipe, ref supply);
        if (depth==0 && support!=null) recipe=ArrangeSupport(recipe,ref supply);
        if (depth == 0) recipe = ArrangeNatural(recipe, supply);
        var result = Assign(recipe);
        if (recipe.Companions != null)
        {
            result.Companions = new SpellRecipe[recipe.Companions.Length];
            for (int i = 0; i < result.Companions.Length; i++) result.Companions[i] = Assign(recipe.Companions[i]);
        }
        return result;

        SpellRecipe Assign(SpellRecipe member)
        {
            var scale = SpellScale.Plan(recipe, supply, member);
            var copy = member.Copy();
            copy.Allocated = true;
            copy.Size = Vector3.Scale(member.Size, scale.Body);
            copy.Potency = member.Potency * scale.Power;
            copy.Stability = scale.Stability;
            return copy;
        }
    }
}
