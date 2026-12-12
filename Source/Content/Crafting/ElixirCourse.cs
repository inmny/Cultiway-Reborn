using System;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>从实际投炉的各份药材取样。只有加工过的药材参与缓释，药方身份由原丹方管理。</summary>
internal readonly struct ElixirProfile
{
    internal readonly float Impurity;
    internal readonly bool Purifying, Sustained;

    internal ElixirProfile(Entity item)
    {
        if (!item.TryGetComponent(out CraftIngredients batch) || batch.Inputs == null) return;
        int units = 0;
        float impurity = 0;
        foreach (var input in batch.Inputs)
        {
            units += input.Units;
            impurity += input.Impurity * input.Units;
            if (input.Form is "Extract" or "Refined" or "Powder" or "Petals") Sustained = true;
            if (input.Form == "Refined" && input.Activity >= .5f && input.Units >= 20) Purifying = true;
        }
        Impurity = units > 0 ? Mathf.Clamp01(impurity / units) : 0;
    }
}

/// <summary>服用后只有人物持有余量。剂量到期即结算，溢出不返还，离身丹丸不会再次给药。</summary>
internal struct ElixirCourse : IComponent
{
    public string Formula;
    public float Remaining, Applied, Impurity;
    public int Portions;
    public double NextAt;
    public bool Purify;

    internal static bool Take(ActorExtend owner, Entity item, ref Elixir pill)
    {
        var profile = new ElixirProfile(item);
        if (!profile.Sustained) return owner.RestoreWakan(pill.value);
        if (owner.E.HasComponent<ElixirCourse>() || pill.value <= 0) return false;
        var course = new ElixirCourse
        {
            Formula = pill.elixir_id, Remaining = pill.value, Portions = 3,
            NextAt = SimulationTime.Now, Purify = profile.Purifying, Impurity = profile.Impurity
        };
        course.Settle(owner);
        if (course.Applied <= 0) return false;
        owner.E.AddComponent(course);
        return true;
    }

    internal void Settle(ActorExtend owner)
    {
        float amount = Remaining / Portions;
        if (owner.HasCultisys<Xian>())
        {
            float before = owner.GetCultisys<Xian>().wakan;
            owner.RestoreWakan(amount);
            Applied += Mathf.Max(0, owner.GetCultisys<Xian>().wakan - before);
        }
        Remaining = Mathf.Max(0, Remaining - amount);
        Portions--;
        NextAt += 1;
        if (Portions == 1 && Purify) CombatStatusEffects.RemoveStatus(owner.Base, StatusEffects.Poison, null, 1);
        if (Portions == 0 && Impurity >= .25f)
            VenomPouchCast.PutPoison(owner.Base, owner.Base, owner.GetPowerLevel(), Impurity);
    }
}

internal sealed class ElixirCourseSystem : QuerySystem<ActorBinder, ElixirCourse>
{
    private readonly List<Entity> due = new();

    protected override void OnUpdate()
    {
        double now = SimulationTime.Now;
        due.Clear();
        Query.ForEachEntity((ref ActorBinder _, ref ElixirCourse course, Entity entity) =>
        {
            if (course.NextAt <= now) due.Add(entity);
        });
        foreach (var entity in due)
        {
            if (entity.IsNull || !entity.TryGetComponent(out ElixirCourse course)) continue;
            var actor = entity.GetComponent<ActorBinder>().Actor;
            if (actor != null && !actor.isRekt() && actor.isAlive())
            {
                while (course.Portions > 0 && course.NextAt <= now) course.Settle(actor.GetExtend());
                if (course.Portions > 0) { entity.Set(course); continue; }
            }
            if (!entity.IsNull) entity.RemoveComponent<ElixirCourse>();
        }
        due.Clear();
    }
}
