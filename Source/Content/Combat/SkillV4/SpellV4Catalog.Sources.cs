using System.IO;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SpellV4Catalog
{
    /// <summary>稳定编号只登记来源，不登记可以搭配的法术。</summary>
    private static readonly Dictionary<string, SpellSourceKind> sources = new()
    {
        [SpellProjectileOptions.Remote] = SpellSourceKind.Cloud,
        ["array_release"] = SpellSourceKind.Array,
        ["gate_release"] = SpellSourceKind.Gate,
        ["vein_release"] = SpellSourceKind.Vein,
        ["core_release"] = SpellSourceKind.Core,
        ["avatar_release"] = SpellSourceKind.Avatar,
        ["artifact_release"] = SpellSourceKind.Artifact,
        ["imprint_release"] = SpellSourceKind.Imprint,
        ["companion_release"] = SpellSourceKind.Companion,
        ["device_release"] = SpellSourceKind.Device,
        ["dharma_release"] = SpellSourceKind.Dharma,
        ["borrow_release"] = SpellSourceKind.Borrow,
    };

    /// <summary>进阶替换原词条，基础式的存档编号保持不变。</summary>
    internal static string ExpandedSource(string id) => id + "_deep";
    /// <summary>进阶仍用原有词条保存格式。只有寄印和借势有第三阶。</summary>
    private static string SourceKey(string id)
    {
        if (id == null) return null;
        if (sources.ContainsKey(id)) return id;
        if (id.EndsWith("_deep", System.StringComparison.Ordinal) && sources.ContainsKey(id.Substring(0, id.Length - 5)))
            return id.Substring(0, id.Length - 5);
        return id is "imprint_release_master" or "borrow_release_master" ? id.Substring(0, id.Length - 7) : null;
    }

    /// <summary>在游戏线程冻结需授权的来源，后台推演只读取当时可用的类别。</summary>
    internal static string[] CaptureStations(Actor owner)
    {
        var found = new List<string>();
        foreach (var pair in sources)
            if (SpellStation.Mobile(pair.Value) && SpellStation.Bind(owner, pair.Value) != null ||
                pair.Value == SpellSourceKind.Artifact && SpellSourceRuntime.CanBorrow(owner)) found.Add(pair.Key);
        return found.ToArray();
    }

    internal static bool RequiresStation(string id) => SourceKey(id) is { } key &&
        (SpellStation.Mobile(sources[key]) || sources[key] == SpellSourceKind.Artifact);

    internal static bool IsExpanded(string id) => SourceKey(id) is { } key && key != id;
    internal static bool IsSource(string id) => SourceKey(id) != null;
    internal static bool HasThird(SpellSourceKind kind) => kind is SpellSourceKind.Imprint or SpellSourceKind.Borrow;

    /// <summary>只从已掌握的上一阶继续推演，不能直接抽到三阶。</summary>
    internal static string UpgradeSource(string id, int level)
    {
        string key = SourceKey(id);
        if (level < 4 || key == null) return null;
        if (id == key) return ExpandedSource(key);
        return level >= 5 && HasThird(sources[key]) && id == ExpandedSource(key) ? key + "_master" : null;
    }

    /// <summary>只有能放在落点正上方的出口才承接天然落击。贴地术保留接地之后的原运动。</summary>
    private static bool Supports(SpellSourceKind kind, SpellDelivery delivery, string material) => delivery switch
    {
        SpellDelivery.None => false,
        _ when SpellStation.Mobile(kind) => delivery is SpellDelivery.Flight or SpellDelivery.Directed or SpellDelivery.Site,
        SpellDelivery.Drop or SpellDelivery.Overhead => kind is SpellSourceKind.Cloud or SpellSourceKind.Array or SpellSourceKind.Gate,
        _ when kind == SpellSourceKind.Borrow => SpellFieldIndex.Supports(material) || BorrowedMatter.Supports(material),
        _ => true,
    };

    /// <summary>创法和施放共用同一判定。先检查能否离身，再看真实的接触方式和运动。</summary>
    internal static SpellDelivery DeliveryFor(BasicSpellDefinition definition, SpellRecipe recipe)
    {
        if (recipe.Source != null || recipe.SingleActivation || definition.PayOnEffect ||
            recipe.Shape is IWorldSpellBody or IWorldSpellResolvedAim or IWorldSpellSelfFollow ||
            recipe.Material == null) return SpellDelivery.None;
        if (recipe.Shape is IFieldProjection projection) return projection.Delivery;
        if (recipe.Contact.Barrier > 0f) return SpellDelivery.None;
        if (recipe.Shape is ISpellOverheadStrike) return SpellDelivery.Overhead;
        if (recipe.SurfaceBound) return SpellDelivery.Surface;
        var events = RecipeComposer.AvailableEvents(recipe);
        if (definition.TargetMode == ActiveAbilityTargetMode.Self)
            return recipe.SharesEffect && (events & SpellEventKind.Healed) != 0 && UsesSlot(recipe)
                ? SpellDelivery.Site : SpellDelivery.None;
        if (recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still)
        {
            if (recipe.Shape is IWorldSpellMotion or IWorldSpellLaunch || !UsesSlot(recipe)) return SpellDelivery.None;
            return recipe.Shape is GroundAreaV4.AreaShape or IWorldSpellGroundBurst ||
                (events & (ConfirmedResults | SpellEventKind.Actor | SpellEventKind.TileContact)) != 0
                ? SpellDelivery.Site : SpellDelivery.None;
        }
        if (definition.TargetMode == ActiveAbilityTargetMode.Object)
            return recipe.Shape is IWorldSpellPlacement && (recipe.Contact.Query & SpellEventKind.Actor) != 0
                ? SpellDelivery.Recipient : SpellDelivery.None;
        if (!AllowsSlots(definition)) return SpellDelivery.None;
        if (recipe.Shape is IWorldSpellReturningProjectile) return SpellDelivery.None;
        if ((recipe.Contact.Query & SpellEventKind.Ground) != 0)
            return UsesSlot(recipe) ? SpellDelivery.Drop : SpellDelivery.Flight;
        if ((events & SpellEventKind.TileContact) != 0 || recipe.Shape is IWorldSpellOpeningProjectile)
            return SpellDelivery.Flight;
        if ((recipe.Contact.Query & SpellEventKind.Actor) != 0 &&
            (events & (SpellEventKind.Damage | SpellEventKind.StatusApplied | SpellEventKind.Split)) != 0)
            return SpellDelivery.Directed;
        return SpellDelivery.None;
    }

    /// <summary>只替换起点和需要转向的弹道，保留已选的路线、阵位、触点及后招。</summary>
    private static void ApplySource(string id, BasicSpellDefinition definition, SpellRecipe basis, SpellRecipe recipe)
    {
        bool expanded = IsExpanded(id);
        var kind = sources[SourceKey(id)];
        SpellDelivery delivery = DeliveryFor(definition, basis);
        if (!Supports(kind, delivery, basis.Material)) throw new InvalidDataException("法体无法脱离原施术者独立投送");
        float height = kind switch
        {
            SpellSourceKind.Cloud => SpellProjectileOptions.CloudHeight,
            SpellSourceKind.Array => 5.4f,
            SpellSourceKind.Gate => 4.8f,
            SpellSourceKind.Vein => .48f,
            _ => 2.6f,
        };
        if (expanded && kind is SpellSourceKind.Cloud or SpellSourceKind.Gate or SpellSourceKind.Array)
            height += 1.4f;
        recipe.Source = new SpellSource(delivery, height, kind: kind, expanded: expanded,
            adaptive: id.EndsWith("_master", System.StringComparison.Ordinal), reach: definition.Range);
        recipe.Windup += Mathf.Max(0f, .64f - basis.Windup);
        if (delivery is SpellDelivery.Site or SpellDelivery.Overhead ||
            delivery == SpellDelivery.Surface && definition.TargetMode == ActiveAbilityTargetMode.Object) return;
        if (recipe.Source.DeliversProjectile)
        {
            ContactRule contact = recipe.Contact;
            recipe.Contact = new ContactRule(contact.Query, contact.Stop | SpellEventKind.Obstacle | SpellEventKind.Blocked,
                contact.Barrier, contact.RepeatContacts, contact.Force);
        }

        OriginRule native = basis.Origin;
        recipe.Origin = (in CastAim aim, Vector3 slot) =>
        {
            if (delivery == SpellDelivery.Drop)
            {
                Vector3 top = native(aim, slot);
                top.z = Mathf.Max(top.z, height);
                return top;
            }
            float lead = delivery switch
            {
                SpellDelivery.Directed => Mathf.Min(4.5f, definition.Range * .85f),
                SpellDelivery.Surface => 2.8f,
                SpellDelivery.Recipient => .45f,
                _ => 1.45f,
            };
            Vector3 outlet = slot - (Vector3)aim.Forward * lead;
            outlet.z = delivery == SpellDelivery.Surface ? native(aim, slot).z : height;
            return outlet;
        };
        if (recipe.FlightRoute != SpellFlightRoute.Native || recipe.Trajectory != basis.Trajectory) return;
        if (basis.ElevatedTrajectory != null)
        {
            recipe.Trajectory = basis.ElevatedTrajectory;
            return;
        }
        if (basis.PursuitSpeed > 0f)
            recipe.DurationByStep = step => Mathf.Max(basis.Duration, Vector3.Distance(step.Origin, step.Aim) / basis.PursuitSpeed);
        if (delivery == SpellDelivery.Directed)
        {
            TrajectoryRule path = basis.Trajectory;
            recipe.Trajectory = (in CastStep step, float age) =>
            {
                Vector3 point = path(step, age);
                float distance = Vector2.Distance(step.Origin, step.Aim);
                float progress = Mathf.Max(Vector2.Distance(point, step.Origin) / Mathf.Max(.1f, distance),
                    age / basis.Duration);
                point.z = Mathf.Lerp(step.Origin.z, step.Aim.z + .38f, progress);
                return point;
            };
        }
        else if (delivery == SpellDelivery.Flight && basis.Shape is not (IWorldSpellContacts or IWorldSpellLaunch))
        {
            // 高空可直接下落。低位发射沿用法体原抛射弧，避免出手瞬间下切地面。
            if (kind is SpellSourceKind.Borrow or SpellSourceKind.Vein)
            {
                recipe.Trajectory = basis.Trajectory;
                return;
            }
            recipe.Trajectory = SpellTrajectories.ToAim(.72f);
            recipe.Duration = .78f;
        }
    }
}
