using Cultiway.Content.Components;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Core.SubWorlds;

internal sealed partial class SubWorldManager
{
    /// <summary>原生动物觉醒时，只补建一次身份，保留其正在行走的本地实体与活动。</summary>
    internal bool Awaken(SubWorldRuntime space, Entity local, float exposure)
    {
        var resident = local.GetComponent<SubWorldActor>();
        if (!space.Animals.ContainsKey(resident.LocalId)) return false;
        var actor = resident.SourceActorId > 0 ? World.world.units.get(resident.SourceActorId) : CreateResident(space, local, true);
        if (actor == null) return false;
        var owner = actor.GetExtend();
        if (owner.HasCultisys<Yao>()) return false;
        ref var potential = ref owner.GetOrAddComponent<YaoAwakeningPotential>();
        potential.TotalScore = System.Math.Max(potential.TotalScore, exposure);
        bool awakened = YaoAwakeningService.TryAwaken(owner);
        actor.setStatsDirty();
        actor.updateStats();
        return awakened;
    }

    /// <summary>同地亲代将血脉交给真正的子代。</summary>
    internal bool Offspring(SubWorldRuntime space, int tile, SubWorldActor mother, SubWorldActor father)
    {
        var local = space.AddActor(mother.ActorAssetId, space.GetTileCenter(tile), new SubWorldVisual(), new SubWorldMovement(2, tile));
        if (mother.SourceActorId > 0 && father.SourceActorId > 0)
        {
            var first = World.world.units.get(mother.SourceActorId);
            var second = World.world.units.get(father.SourceActorId);
            var child = CreateResident(space, local, false);
            if (child == null)
            {
                space.RemoveActor(local);
                return false;
            }
            YaoInheritanceService.ResolveBirth(child, first, second);
        }
        var dam = space.Animals[mother.LocalId];
        var sire = space.Animals[father.LocalId];
        dam.RememberOrigin(space.InstanceId, mother.LocalId);
        sire.RememberOrigin(space.InstanceId, father.LocalId);
        space.Animals.Add(local.GetComponent<SubWorldActor>().LocalId, new SubWorldAnimalActivity
        {
            Home = tile, AgeMonths = 0, Mother = dam.BirthId, Father = sire.BirthId,
            MotherWorld = dam.Origin, FatherWorld = sire.Origin
        });
        return true;
    }

    /// <summary>原版负责身份和保存。出生当次就从主世界批次摘下，之后只有本地时钟驱动行动。</summary>
    private Actor CreateResident(SubWorldRuntime space, Entity local, bool adult)
    {
        var tile = FindGround(space.Anchor.X, space.Anchor.Y);
        if (tile == null) return null;
        var actor = World.world.units.createNewUnit(local.GetComponent<SubWorldActor>().ActorAssetId, tile, pAdultAge: adult);
        if (actor == null) return null;
        if (actor.batch == null) World.world.units.checkContainer();
        local.GetComponent<SubWorldActor>().SourceActorId = actor.id;
        Suspend(space, actor, local, tile.x, tile.y);
        return actor;
    }

    /// <summary>人物死亡后退还原版的死亡与掉落处理，移除当地的移动、工作和视图。</summary>
    internal void ReleaseFallen(long id, bool landed = false)
    {
        if (!visitors.TryGetValue(id, out var visitor)) return;
        if (visitor.Actor.data != null && visitor.Actor.isAlive() && visitor.Actor.data.health > 0) return;
        if (visitor.Actor.data != null)
        {
            // 受击会往当前批次排入死亡检查。挂起批次不会执行原版的帧末任务，
            // 在归还边界将同一个检查交给已恢复运行的批次，保留涅槃与击杀回调。
            var actor = visitor.Actor;
            var animation = visitor.Local.IsNull ? null : visitor.Local.GetComponent<SubWorldMovement>().Animation;
            if (animation != null && actor.isAlive() && !landed) return;
            parked.c_check_deaths.Remove(actor);
            parked.c_check_deaths.checkAddRemove();
            if (landed && animation != null && actor.isAlive())
            {
                // 先在原身份和空间仍有效时确认战果，再撤回。主图入口不能收到第二次坠毁。
                if (animation.LandingEffect is { } effect)
                    Content.SubWorlds.SubWorldContent.Impact(visitor.Runtime, actor,
                        visitor.Local.GetComponent<Components.Position>().value, effect, 5);
                if (animation.Vertical && TryProject(actor, out var point))
                {
                    for (int n = 0; n < 24; n++)
                    {
                        float angle = n * 2.4f;
                        float speed = 1.5f + n % 5;
                        var velocity = new UnityEngine.Vector3(UnityEngine.Mathf.Cos(angle) * speed,
                            UnityEngine.Mathf.Sin(angle) * speed, 2 + n % 4);
                        Visuals.SpatialVisualEffects.Particle(point, velocity, new UnityEngine.Color(1f, .57f, .19f),
                            .12f + n % 3 * .045f, .48f, gravity: 10f);
                    }
                }
                actor.checkDeath();
            }
            Return(visitor, null);
            if (actor.isAlive() && !actor.hasHealth()) actor.batch.c_check_deaths.Add(actor);
        }
        else
        {
            visitor.Runtime.RemoveActor(visitor.Local);
            visitors.Remove(id);
        }
    }
}
