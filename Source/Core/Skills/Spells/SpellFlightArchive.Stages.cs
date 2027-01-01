using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

public sealed partial class SpellRunner
{
    /// <summary>只在存档时沿可达的原配方回查。临时分裂体、外来回调和合击另带的落点不猜测。</summary>
    private static bool SaveStage(SpellFlightArchive save,SpellRecipe root,SpellInstance part,
        Func<long,long> identity,bool retired)
    {
        var record=part.CaptureMember(identity);
        if (!TryStageTrail(root,part,out record.Trail)) return false;
        record.Retired=retired;
        save.Parts.Add(record);
        return true;
    }

    /// <summary>从原谱寻到正在起作用的一段，借来的法体也沿它自己的原谱追溯。</summary>
    internal static bool TryStageTrail(SpellRecipe root, SpellInstance part, out int[] trail)
    {
        trail = null;
        if (part.Depth == 0) return true;
        if (root == null) return false;
        if (part.Depth>MaxChainDepth || part.Recipe.Gathering!=null || part.Recipe.Source!=null ||
            part.Recipe.Companions!=null || part.Recipe.KeepsCastDamageOrigin) return false;
        var path=new int[part.Depth];
        if (!Search(root,0)) return false;
        trail = path;
        return true;

        bool Search(SpellRecipe recipe,int depth)
        {
            if(depth==path.Length)
            {
                var copy=part.Recipe;
                // 分配只改变规模和供力，不能用同型的另一招冒充原本的运动与作用。
                return recipe.Shape==copy.Shape && recipe.Trajectory==copy.Trajectory &&
                    recipe.Requirement==copy.Requirement && recipe.Count==copy.Count &&
                    recipe.Concentration==copy.Concentration && recipe.Effects.SequenceEqual(copy.Effects) &&
                    recipe.ContactEvents.SequenceEqual(copy.ContactEvents);
            }
            for(int j=0;j<recipe.Effects.Count;j++)
            {
                var rule=recipe.Effects[j];
                if(rule.Continuation is not { } child || rule.GatherMinimum>0 || child.Companions!=null)continue;
                path[depth]=j;
                if(Search(child,depth+1))return true;
            }
            return false;
        }
    }

    /// <summary>复用同一套路径校验，不能按形体类型猜是哪一式。</summary>
    internal static SpellRecipe AtTrail(SpellRecipe root, int[] trail)
    {
        if (trail == null) return root;
        if(trail.Length is 0 or >MaxChainDepth)throw new InvalidOperationException("在途后招深度无效");
        foreach(int index in trail)
        {
            if((uint)index>=(uint)root.Effects.Count || root.Effects[index].Continuation is not { } next ||
                next.Companions!=null || next.Source!=null || root.Effects[index].GatherMinimum>0)
                throw new InvalidOperationException("在途后招已无法沿原谱恢复");
            root=next;
        }
        return root;
    }

    /// <summary>后招单独按自己原来的份额取形。不会再次触发出手、支付、依托和主术的境界加成。</summary>
    private SpellRecipe ResolveStage(SpellFlightArchive.Member row,SpellRecipe root)
    {
        if(row.Trail==null)return root;
        root = AtTrail(root, row.Trail);
        var result=root.PreparedTraits==null ? RecipeComposer.Compose(root) : root.Copy();
        result.FollowPermission=row.Permission;
        result.PaymentResource=row.Resource;
        return !result.Allocated && World is ISpellScaleSource scale ? scale.Allocate(result,row.Trail.Length) : result;
    }

    /// <summary>只有已登记且仍能定位原触点的等待才可续接。过期的前招只保留这一份快照。</summary>
    private bool SaveDelays(SpellFlightArchive save,SpellRecipe root,Func<long,long> identity)
    {
        if(delayed.Count>MaxParts)return false;
        var saved=new HashSet<int>(save.Parts.Select(x=>x.Index));
        foreach(var ticket in delayed)
        {
            var part=ticket.Context.Part;
            var hit=ticket.Context.Result;
            if (hit.Subject is not (SpellSubject.Actor or SpellSubject.Position) || hit.Tiles!=null ||
                hit.Ground!=null || hit.GuardHeld!=null || part.PreviousRoute!=null ||
                part.Station!=null || !part.Released || ticket.At<current) return false;
            var effects=part.Recipe.Effects;
            int index=0;
            while(index<effects.Count && effects[index].OnDue!=ticket.Apply)index++;
            if(index==effects.Count || effects[index].GatherMinimum>0)return false;
            if(saved.Add(part.Step.Index) && !SaveStage(save,root,part,identity,true))return false;
            (save.Delayed??=new()).Add(new SpellFlightArchive.Waiting
            {
                Due=ticket.At,Rule=index,Event=new SpellFlightArchive.Receipt
                {
                    Member=part.Step.Index,Kind=hit.Kind,Subject=hit.Subject,Position=hit.Point,
                    Target=identity(hit.Target),Amount=hit.Amount,Direction=(Vector3)hit.Direction,
                    From=hit.From,Foot=(Vector3?)hit.RecipientFoot,Velocity=hit.AppliedVelocity
                }
            });
        }
        return true;
    }

    /// <summary>世界与画布都已接回后，才让还在等拍的原规则重现提醒。无需保存瞬时笔画。</summary>
    internal void RestoreWarnings()
    {
        foreach (var ticket in delayed)
        {
            foreach (var rule in ticket.Context.Part.Recipe.Effects)
            {
                if (rule.OnDue != ticket.Apply) continue;
                rule.ResumeWarning?.Invoke(ticket.Context, ticket.At - current);
                break;
            }
        }
    }

    /// <summary>只重排尚未到期的一段，已经受理的次数从原存档另行恢复，不能重新过一次命中门槛。</summary>
    private void ResumeDelays(SpellFlightArchive save,Dictionary<int,SpellInstance> retired,Func<long,long> resolve)
    {
        if(save.Delayed.Count>MaxParts)throw new InvalidOperationException("等拍数超出施放容量");
        foreach(var ticket in save.Delayed)
        {
            var item=ticket.Event;
            if(item==null || !float.IsFinite(ticket.Due) || ticket.Due<save.Time || ticket.Due>save.Time+8.01f ||
                item.Subject is not (SpellSubject.Actor or SpellSubject.Position))
                throw new InvalidOperationException("接续时点或触点无效");
            var part = FindReceiver(item.Member, retired);
            var rules=part.Recipe.Effects;
            if((uint)ticket.Rule>=(uint)rules.Count || rules[ticket.Rule].OnDue is not { } start ||
                (rules[ticket.Rule].Events&item.Kind)==0)
                throw new InvalidOperationException("原谱未登记该等拍动作");
            var hit=new SpellEvent(item.Kind,item.Position,resolve(item.Target),item.Amount,item.Direction.XY,
                item.Subject,item.From,recipientFoot:item.Foot?.XY,appliedVelocity:item.Velocity);
            delayed.Add((ticket.Due,new SpellEffectContext(this,part,hit),start));
        }
    }
}
