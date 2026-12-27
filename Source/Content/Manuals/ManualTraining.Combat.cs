using System;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal static partial class ManualTraining
{
    /// <summary>只接受本人已经启用的功法。封存投影没有个人余额。</summary>
    internal static bool TryFlow(ActorExtend owner, out ManualNotes notes, out ManualFlow flow)
    {
        notes = null;
        flow = default;
        if (owner == null || !owner.TryGetComponent(out ActorCultibookState state) ||
            state.Notes?.Current == null || state.MainCultibook?.Pattern == null ||
            !owner.HasCultisys<Xian>() || state.Notes.Active != state.MainCultibookId) return false;
        notes = state.Notes;
        flow = new ManualFlow(owner, state.MainCultibook, state);
        return true;
    }

    /// <summary>选距、地图和洞天共享同一份境界范围。</summary>
    internal static float Reach(ActorExtend owner) =>
        TryFlow(owner,out _,out var flow) && flow.Has(Discipline.Reach) ? 1.12f : 1;

    /// <summary>来自原有最终伤害和释放链。重复反应不再提供蓄能。</summary>
    internal static void Observe(ActorExtend owner, CoreFormationEffectTrigger trigger,
        CoreFormationEffectEvent evt, FinalDamageStage? stage)
    {
        if (evt.IsReaction || trigger == CoreFormationEffectTrigger.Tick ||
            !owner.TryGetComponent(out ActorCultibookState state) || state.MainCultibook?.Pattern == null ||
            !owner.HasCultisys<Xian>()) return;
        if (trigger == CoreFormationEffectTrigger.FinalDamageIncoming)
        {
            if (stage != FinalDamageStage.Shield || evt.Damage <= 0 || !TryFlow(owner,out var notes,out var flow)) return;
            float limit = evt.Damage * .35f;
            float paid = flow.CanGuard
                ? PracticeShares.Protect(owner, limit) : 0;
            evt.Damage -= paid;
            if (!flow.Has(Discipline.Guard)) return;
            float shield = Math.Min(notes.Energy * 3, limit - paid);
            notes.Energy -= shield / 3;
            evt.Damage -= shield;
            return;
        }
        if (trigger == CoreFormationEffectTrigger.SkillCastCompleted)
        {
            Progress(owner,PracticeEvent.Cast,.12f);
            return;
        }
        if (trigger is not (CoreFormationEffectTrigger.DamageTaken or CoreFormationEffectTrigger.DamageDealt)) return;
        bool hit = trigger == CoreFormationEffectTrigger.DamageDealt;
        float ratio = evt.Damage / Math.Max(1,owner.Base.getMaxHealth());
        Progress(owner,hit ? PracticeEvent.Strike : PracticeEvent.Hurt, Math.Min(.5f,ratio * 1.5f));
        if (!TryFlow(owner,out var pool,out var effects)) return;
        if (hit && effects.Has(Discipline.Mend) && owner.Base.isAlive())
        {
            var unit = owner.Base;
            int gain = Math.Min(unit.getMaxHealth()-unit.getHealth(), (int)Math.Min(pool.Energy,evt.Damage*.1f));
            if (gain > 0)
            {
                unit.setHealth(unit.getHealth()+gain);
                pool.Energy -= gain;
            }
        }
    }

    /// <summary>只包围主招的同步受理。局部世界通过实际身份核对，配方副本离开后无需访问本作用域。</summary>
    internal sealed class Invocation : IDisposable
    {
        [ThreadStatic] private static Invocation current;
        private readonly Invocation prior;
        private readonly Actor actor;
        private readonly ManualNotes pool;
        private readonly ManualFlow flow;
        private bool assigned;
        private float used;

        private Invocation(Actor actor, ManualNotes pool, ManualFlow flow)
        {
            this.actor = actor;
            this.pool = pool;
            this.flow = flow;
            prior = current;
            current = this;
        }

        internal static Invocation Prepare(ActorExtend owner, BasicSpellDefinition spell, SpellRecipe recipe)
        {
            if (recipe == null || spell.Role != BasicSpellRole.Attack || spell.PayOnEffect ||
                !TryFlow(owner,out var notes,out var flow) || notes.Energy < 2 ||
                !(flow.Has(Discipline.Condense) || flow.Has(Discipline.Divide))) return null;
            return new Invocation(owner.Base,notes,flow);
        }

        internal void Commit() => pool.Energy = Math.Max(0,pool.Energy-used);
        public void Dispose() => current = prior;

        /// <summary>只在正式入口复制单份可编排法体。原生多目标、载体、近身轨迹与后招保留原调度。</summary>
        internal static SpellRecipe Apply(Actor actor, string key, SpellRecipe recipe, ref float capacity)
        {
            var ticket = current;
            if (ticket == null || actor != ticket.actor || ticket.assigned ||
                !SpellV4Catalog.TryGet(key,out var spell)) return recipe;
            ticket.assigned = true;
            return Shape(ticket.flow, ticket.pool.Energy, spell, recipe, ref capacity, out ticket.used);
        }

        /// <summary>演武和正式施放共用同一份可分配的法体，预览不领取或扣除资源。</summary>
        internal static SpellRecipe Project(Actor actor, BasicSpellDefinition spell, SpellRecipe recipe,
            out float factor, out float spent)
        {
            factor = 1;
            spent = 0;
            if (actor?.data == null || actor.isRekt() || recipe == null ||
                spell.Role != BasicSpellRole.Attack || spell.PayOnEffect ||
                !TryFlow(actor.GetExtend(), out var notes, out var flow) || notes.Energy < 2) return recipe;
            return Shape(flow, notes.Energy, spell, recipe, ref factor, out spent);
        }

        private static SpellRecipe Shape(ManualFlow flow, float energy, BasicSpellDefinition spell,
            SpellRecipe recipe, ref float capacity, out float spent)
        {
            spent = 0;
            if (recipe.CloseStrike || recipe.Shape is IStrikeReach || recipe.Companions != null ||
                recipe.Source != null) return recipe;
            if (flow.Has(Discipline.Divide) && recipe.Count == 1 && recipe.Arrangement == null &&
                recipe.Swarm == null && recipe.Opening.Seconds <= 0 &&
                SpellV4Catalog.GroupFor(spell,recipe) is SpellV4Catalog.GroupMode.NativeFlight or SpellV4Catalog.GroupMode.RoutedFlight)
            {
                int n = Math.Min(2 + flow.Levels / 2,1 + (int)(energy / 2));
                var slots = new SpellSlot[n];
                for(int i=0;i<n;i++)
                    slots[i]=new SpellSlot(0,0,SpellV4Catalog.SpreadAngle(i,n,14),i*45);
                recipe = recipe.Copy();
                recipe.Count=n;
                recipe.Interval=.045f;
                recipe.Arrangement=new SpellArrangement { Mode=SpellArrangementMode.Spread, Slots=slots, EvenShares=true };
                spent=2*(n-1);
            }
            else if (flow.Has(Discipline.Condense))
            {
                spent=Math.Min(6,energy);
                capacity*=1 + spent*.085f;
            }
            return recipe;
        }
    }
}
