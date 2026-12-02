using System;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>在原版准备图片之后更新整身帧、比例和真实持物，不接触角色的逻辑位置。</summary>
internal static class ActorActionDisplay
{
    private static float[] itemAngles = Array.Empty<float>();
    internal static bool HasItemAngles { get; private set; }

    /// <summary>供本轮身体和装备共用，跟随原版可见列表的顺序。</summary>
    internal static void Begin(int count, bool moving)
    {
        HasItemAngles = false;
        if (!moving) return;
        if (itemAngles.Length < count) Array.Resize(ref itemAngles, Mathf.NextPowerOfTwo(count));
        Array.Clear(itemAngles, 0, count);
    }

    /// <summary>取得这个角色实际持物的额外摆角。</summary>
    internal static float ItemAngle(int index) => HasItemAngles ? itemAngles[index] : 0f;

    /// <summary>以原版脚点为支点，使用原版图集和同帧的持物点。</summary>
    internal static void Apply(Actor actor, ActorRenderData data, int index, ActorAction action, double now,
        ActorReactionPose? reaction)
    {
        Sprite raw = data.main_sprites[index];
        Sprite original = data.main_sprite_colored[index];
        if (original == null || actor.isEgg() || actor.asset.has_avatar_prefab) return;
        ActorActionPose pose = action?.Pose(now) ?? new ActorActionPose(0f, 1f, 1f);
        Vector3 baseScale = data.scales[index];
        bool facingRight = action != null && actor.asset.can_flip && Mathf.Abs(action.Direction.x) > .12f
            ? action.Direction.x > 0f : actor.flip;
        float sign = facingRight ? 1f : -1f;
        Vector3 angles = data.rotations[index];
        if (action?.Clip.FollowsAim == true && actor.asset.can_flip)
        {
            // 原版转到一半会把整张人物图侧成一条线。已定向的招式直接使用转身的终点。
            data.flip_x_states[index] = facingRight;
            angles.y = facingRight ? 180f : 0f;
        }
        else if (facingRight != actor.flip && actor.asset.can_flip)
        {
            data.flip_x_states[index] = facingRight;
            baseScale.x = -baseScale.x;
            data.item_scale[index].x = -data.item_scale[index].x;
        }

        AnimationFrameData frame = actor.getAnimationFrameData();
        Sprite next = SelectFrame(actor, pose.Frame);
        if (next != null && next != raw && actor.animation_container.dict_frame_data.TryGetValue(next.name, out var selected))
        {
            Sprite colored = next;
            if (actor.hasColoredSprite())
                colored = actor.cached_sprite_head == null && actor.has_rendered_sprite_head ? null :
                    DynamicSpriteCreator.getSpriteUnit(selected, next, actor, actor.kingdom?.getColor(),
                        actor.data.phenotype_index, actor.data.phenotype_shade, actor.asset.texture_atlas);
            if (colored != null)
            {
                data.main_sprites[index] = next;
                data.main_sprite_colored[index] = colored;
                frame = selected;
            }
        }

        Vector3 root = data.positions[index];
        Vector2 weightDirection = action?.Clip.FollowsAim == true && action.Direction.sqrMagnitude > 0f
            ? action.Direction.normalized : new Vector2(sign, 0f);
        root += (Vector3)weightDirection * (pose.Reach * original.bounds.size.y * Mathf.Abs(baseScale.y));
        Vector3 scale = new(baseScale.x * pose.Scale.x, baseScale.y * pose.Scale.y, baseScale.z);
        angles.z = (action?.Source == ActorActionSource.NativeAttack ? 0f : angles.z) - pose.Lean * weightDirection.x;
        if (reaction.HasValue)
        {
            angles.z += reaction.Value.Rotation;
            scale.x *= reaction.Value.Scale.x;
            scale.y *= reaction.Value.Scale.y;
        }
        data.positions[index] = root;
        data.scales[index] = scale;
        data.rotations[index] = angles;
        if (!data.has_item[index]) return;

        Vector2 grip = frame?.pos_item ?? Vector2.zero;
        Vector3 offset = Quaternion.Euler(angles) * new Vector3(grip.x * scale.x, grip.y * scale.y);
        data.item_pos[index] = new Vector3(root.x + offset.x, root.y + offset.y, grip.y * scale.y - .01f);
        if (action != null && pose.ItemAngle != 0f)
        {
            itemAngles[index] = -pose.ItemAngle * sign;
            HasItemAngles = true;
        }
    }

    /// <summary>选择该体型已经拥有的整身帧。专用外观继续使用自己提供的图片。</summary>
    private static Sprite SelectFrame(Actor actor, ActorActionFrame frame)
    {
        if (frame == ActorActionFrame.Current || actor.asset.has_override_sprite || actor.animation_container == null)
            return null;
        ActorAnimation animation = frame == ActorActionFrame.Step && actor.animation_container.has_walking
            ? actor.animation_container.walking : actor.animation_container.idle;
        Sprite[] frames = animation?.frames;
        return frames?.Length > 0 ? frames[frame == ActorActionFrame.Step && frames.Length > 1 ? 1 : 0] : null;
    }
}
