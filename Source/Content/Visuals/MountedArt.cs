using System;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.CreatureCompositions.Visuals;
using Cultiway.Content.Skills;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Cultiway.Content.Visuals;

/// <summary>两界共用的骑乘画面。只重排已有身体像素，鞍具和肢体按原图像素密度落笔。</summary>
internal static class MountedArt
{
    /// <summary>同帧的身体、手腕和朝向。原装备仍由实际持物绘制器提交。</summary>
    internal readonly struct Picture(Sprite sprite, Vector2 grip, bool right)
    {
        internal readonly Sprite Sprite = sprite;
        internal readonly Vector2 Grip = grip;
        internal readonly bool Right = right;
    }

    /// <summary>同一自然帧、尺寸、支点和动作共用合成图，不以个人身份建立贴图库。</summary>
    private record struct Key(Sprite Beast, Sprite Rider, int Scale, int Lean, int Lift, int Hip,
        int Hand, int Wrist, int Leg, bool Tack, bool Rest, int Reach, bool Stand, int Baseline, int Cut, int Jab);

    /// <summary>只在主线程接触原帧和合成帧。相机本轮持有的图延后到下一帧回收。</summary>
    private static readonly Dictionary<Key, Sprite> cache = new();
    private static readonly Queue<Key> order = new();
    private static readonly Dictionary<Sprite, Color32[]> originals = new();
    private static readonly Dictionary<long, int> visible = new();
    private static readonly List<Sprite> retired = new();
    private static readonly HashSet<long> drawn = new();
    private static int frame;

    /// <summary>只有接管的原图跳过原地站姿变形。手持武器依旧使用本轮真实握点。</summary>
    internal static bool Drawn(long id) => drawn.Contains(id);

    /// <summary>在原版并行准备结束后，原位合成同屏的骑乘者与坐骑。</summary>
    internal static void Main(ActorManager manager)
    {
        drawn.Clear();
        if (RidingSystem.Pairs.Count == 0) return;
        var data = manager.render_data;
        var actors = manager.visible_units;
        visible.Clear();
        for (int i = 0; i < actors.count; i++)
            if (data.has_normal_render[i] && actors.array[i]?.data != null) visible[actors.array[i].id] = i;
        double now = World.world.getCurWorldTime();
        foreach (var pair in RidingSystem.Pairs)
        {
            if (!visible.TryGetValue(pair.Key, out int i) || !visible.TryGetValue(pair.Value, out int j)) continue;
            var rider = actors.array[i];
            var beast = actors.array[j];
            if (!RidingSystem.Read(rider, now, out var ride, out float off) ||
                ride.Companion != beast.id || !rider.isAlive() || !beast.isAlive()) continue;
            ActorActions.TryRead(rider, now, out var action);
            var pose = action?.Pose(now) ?? new ActorActionPose(0, 1, 1);
            bool right = ride.Facing(now, data.flip_x_states[i]);
            Vector2? hand = null;
            if (ActionSimulation.TryGetBodyPose(rider.id, out var motion))
            {
                var local = motion.Hand - motion.Foot;
                hand = new Vector2(local.x, local.y + local.z);
            }
            var picture = Compose(rider, beast, data.main_sprite_colored[i], data.main_sprites[i],
                data.main_sprite_colored[j], ride, now, right, pose, action?.Id == ActorActionId.Meditate, hand, off);
            if (picture.Sprite == null) continue;
            drawn.Add(rider.id);
            data.has_normal_render[j] = false;
            data.has_item[j] = false;
            data.shadows[i] = false;
            data.main_sprite_colored[i] = picture.Sprite;
            data.flip_x_states[i] = right;
            data.rotations[i] = new Vector3(0, right ? 180 : 0, 0);
            float scale = rider.actor_scale;
            data.scales[i] = new Vector3(scale, scale, 1);
            var ground = data.positions[j];
            data.positions[i] = ground;
            if (data.has_item[i])
            {
                data.item_pos[i] = new Vector3(ground.x + picture.Grip.x, ground.y + picture.Grip.y,
                    ground.z + picture.Grip.y - .01f);
                data.item_scale[i] = new Vector3(scale, scale, 1);
            }
        }
    }

    /// <summary>归还本模组拥有的临时图，不改变原版图集。</summary>
    private static void Release(Sprite sprite)
    {
        if (sprite == null) return;
        Object.Destroy(sprite.texture);
        Object.Destroy(sprite);
    }

    /// <summary>换档不沿用上一个世界的图片池、身份或身体资料。</summary>
    internal static void Clear()
    {
        foreach (var sprite in cache.Values) Release(sprite);
        foreach (var row in retired) Release(row);
        cache.Clear();
        originals.Clear();
        order.Clear();
        visible.Clear();
        retired.Clear();
        drawn.Clear();
        BackSupport.Clear();
    }

    /// <summary>只读原版完整帧，使用实际着色后的皮肤和装备。</summary>
    private static Color32[] Pixels(Sprite sprite)
    {
        if (originals.TryGetValue(sprite, out var pixels)) return pixels;
        if (originals.Count >= 512) originals.Clear();
        return originals[sprite] = CreatureAppearanceService.ReadPixels(sprite);
    }

    /// <summary>用行程取步态帧。失去动作驱动后回到自然站姿。</summary>
    internal static Sprite Stride(Actor animal, in Riding ride, double now, Sprite natural)
    {
        var animation = animal.animation_container;
        if (animation == null) return natural;
        if (ride.Back.Track != null)
        {
            int index = ride.Motion.Frame;
            return index == 0 ? animation.idle.frames[0] : animation.walking.frames[index - 1];
        }
        var frames = now - ride.LastStep < .24 && ride.Speed > 0 && animation.has_walking
            ? animation.walking?.frames : animation.idle?.frames;
        if (frames == null || frames.Length == 0) return natural;
        Sprite raw = frames[ride.StrideIndex(frames.Length)];
        if (raw == null || animal.hasColoredSprite()) return natural ?? raw;
        return CreatureAppearanceService.ComposeActorFrame(animal, raw, raw)?.Sprite ?? raw;
    }

    /// <summary>由支撑、行程、上身动作与真实持物共同选择像素位置。静止、行进、冲刺和受击均可叠加。</summary>
    internal static Picture Compose(Actor owner, Actor animal, Sprite person, Sprite raw, Sprite natural,
        in Riding ride, double now, bool right, ActorActionPose action, bool rest, Vector2? held, float off = 0)
    {
        Sprite mount = Stride(animal, ride, now, natural);
        if (person == null || mount == null || owner.actor_scale <= 0) return default;
        if (frame != Time.frameCount)
        {
            foreach (var row in retired) Release(row);
            retired.Clear();
            frame = Time.frameCount;
        }
        float pixel = owner.actor_scale / person.pixelsPerUnit;
        var seat = ride.Pose(now, SpatialActorPose.Height(owner));
        float sit = seat.Aboard * (1 - off);
        float ratio = animal.actor_scale / mount.pixelsPerUnit / pixel;
        var points = ride.Back.Track?.Frames[ride.Motion.Frame];
        int baseline = points == null ? Mathf.RoundToInt(mount.pivot.y) : (int)mount.rect.height - points[2];
        int cut = points == null ? 0 : (int)mount.rect.height - points[3];
        var back = points == null ? BackSupport.Measure(animal, mount) :
            new BackSupport.Profile(points[0], (int)mount.rect.height - points[1], ride.Back.Track.Span,
                ride.Back.Track.Depth, Mathf.Max(0, points[0] - ride.Back.Track.Span / 2));
        int high = Mathf.RoundToInt((back.Top > 0 ? (back.Top - baseline) * ratio : ride.Back.Height / pixel));
        int distance = Mathf.RoundToInt(Mathf.Max(6, ride.Back.Span / pixel) * (1 - sit));
        int hip = Mathf.RoundToInt((high + (ride.Tack > 0 ? 1 : 0)) * sit + 2 * (1 - sit) + 2 * Mathf.Sin(sit * Mathf.PI));
        int sway = Mathf.RoundToInt(Mathf.Clamp(action.Lean / 12f + action.Reach * 3f + seat.Fold * 3f + seat.Balance * 2, -3, 5));
        int bounce = Mathf.RoundToInt(Mathf.Clamp((action.Scale.y - 1f) * 4f, -1, 1));
        int lift = Mathf.Clamp(Mathf.RoundToInt(seat.Fold) - bounce, -1, 1);
        int spread = Mathf.Clamp(Mathf.RoundToInt((ride.Back.Width + ride.Back.Span * .25f) / pixel * .33f), 1, 3);
        int sign = right ? -1 : 1;
        int hand = held.HasValue ? Mathf.RoundToInt(sign * held.Value.x / pixel) : distance - 3 - sway;
        int wrist = held.HasValue ? Mathf.RoundToInt(held.Value.y / pixel) :
            hip + 2 - lift + Mathf.Clamp(Mathf.RoundToInt(action.ItemAngle / 26f), -2, 3);
        bool stand = ride.Standing && !rest && sit >= .95f;
        if (stand)
        {
            // 站姿以靴底贴背，不再叠加坐鞍厚度。
            hip = high + 2;
            if (!held.HasValue) wrist = hip + 2 - lift;
        }
        float beat = (float)(now - ride.LastAid);
        int jab = ride.Attacks + ride.Spells > 0 && beat >= 0 && beat < .36f
            ? Mathf.RoundToInt(2 * Mathf.Sin(beat * Mathf.PI / .36f)) : 0;
        var key = new Key(mount, person, Mathf.RoundToInt(100 * ratio), sway, lift, hip, hand, wrist,
            spread, ride.Tack > 0, rest, distance, stand, baseline, cut, jab);
        if (!cache.TryGetValue(key, out Sprite sprite))
        {
            sprite = Paint(owner, raw, back, key);
            if (sprite == null) return default;
            if (order.Count >= 384)
            {
                var old = order.Dequeue();
                retired.Add(cache[old]);
                cache.Remove(old);
            }
            order.Enqueue(key);
            cache.Add(key, sprite);
        }
        return new Picture(sprite, new Vector2(hand * sign * pixel, wrist * pixel), right);
    }

    /// <summary>按远腿、兽身、鞍、上身、近腿、缰绳和手的顺序合成。画布原点始终是地面支点。</summary>
    private static Sprite Paint(Actor owner, Sprite raw, BackSupport.Profile back, Key k)
    {
        Sprite beast = k.Beast, person = k.Rider;
        float scale = k.Scale / 100f;
        int bw = Mathf.RoundToInt(beast.rect.width), bh = Mathf.RoundToInt(beast.rect.height);
        int pw = Mathf.RoundToInt(person.rect.width), ph = Mathf.RoundToInt(person.rect.height);
        int mountX = back.Seat > 0 ? back.Seat : bw / 2;
        int half = Mathf.Max(14, Mathf.Max(Mathf.CeilToInt(Mathf.Max(mountX, bw - mountX) * scale) + 4, pw + 6));
        int bottom = Mathf.Max(1, Mathf.CeilToInt((k.Baseline - k.Cut) * scale) + 1);
        int rows = bottom + Mathf.Max(k.Hip + ph + 6, Mathf.CeilToInt((bh - k.Baseline) * scale) + 6);
        if (half > 256 || rows > 320 || scale <= 0) return null;
        var body = Pixels(beast);
        var clothes = Pixels(person);
        if (body.Length != bw * bh || clothes.Length != pw * ph) return null;
        int stride = half * 2;
        var canvas = new Color32[stride * rows];
        void Dot(int x, int y, Color32 color)
        {
            if (x >= -half && x < half && y >= -bottom && y < rows - bottom && color.a > 48)
                canvas[(y + bottom) * stride + x + half] = color;
        }
        void Line(int x, int y, int endX, int endY, Color32 ink)
        {
            int n = Math.Max(1, Math.Max(Math.Abs(x - endX), Math.Abs(y - endY)));
            for (int i = 0; i <= n; i++) Dot(Mathf.RoundToInt(x + (endX - x) * i / (float)n),
                Mathf.RoundToInt(y + (endY - y) * i / (float)n), ink);
        }
        int hip = k.Hip, side = k.Reach;
        Color32 edge = new(45, 30, 37, 255), leather = new(132, 69, 42, 255), brass = new(242, 185, 87, 255);
        Color32 coat = new(74, 70, 82, 255), skin = new(225, 172, 119, 255), boot = edge, trouser = coat;
        var regions = raw == null ? null : NativeBodyRegions.Get(owner, raw);
        int rw = raw == null ? 0 : (int)raw.rect.width;
        int px = Mathf.RoundToInt(person.pivot.x), py = Mathf.RoundToInt(person.pivot.y);
        int dx = raw == null ? 0 : Mathf.RoundToInt(person.pivot.x - raw.pivot.x);
        int dy = raw == null ? 0 : Mathf.RoundToInt(person.pivot.y - raw.pivot.y);
        string Part(int x, int y)
        {
            if (regions == null || x < dx || x >= dx + rw || y < dy || (y - dy) * rw >= regions.Length) return null;
            return regions[(y - dy) * rw + x - dx];
        }
        for (int i = 0; i < clothes.Length; i++)
        {
            Color32 col = clothes[i];
            if (col.a < 100) continue;
            string role = Part(i % pw, i / pw);
            if (role == "torso" || i / pw - py == 3) coat = col;
            if (role?.StartsWith("hand.") == true || i / pw - py == 5 && i % pw == px) skin = col;
            if (role?.StartsWith("leg.") == true || i / pw - py == 1) trouser = col;
            if (role?.StartsWith("foot.") == true || i / pw == py) boot = col;
        }
        int seat = back.Seat > 0 ? back.Seat : bw / 2;
        int neck = Mathf.RoundToInt((back.Neck - seat) * scale);
        int top = Mathf.RoundToInt((back.Top - k.Baseline) * scale);
        // 远侧腿从兽腹后经过。
        if (!k.Stand)
        {
            Line(side - 1, hip, side - 2, hip - 2, trouser);
            Dot(side - 2, hip - 3, boot);
        }
        int length = Mathf.RoundToInt(bw * scale), height = Mathf.RoundToInt(bh * scale);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < length; x++)
        {
            int i = Mathf.Min(bw - 1, (int)((x + .5f) / scale));
            int j = Mathf.Min(bh - 1, (int)((y + .5f) / scale));
            if (j < k.Cut) continue;
            Dot(x - Mathf.RoundToInt(seat * scale) - k.Jab, y - Mathf.RoundToInt(k.Baseline * scale), body[j * bw + i]);
        }
        if (k.Tack && !k.Stand)
        {
            Line(-2, top, 2, top, leather);
            Line(-2, top - 1, 2, top - 1, edge);
            Line(-2, top - 2, 2, top - 2, new Color32(23, 79, 83, 255));
            Line(0, top - 3, 2, top - 3, new Color32(43, 130, 125, 255));
            Dot(2, top - 3, brass);
            Line(2, top, 2, top - 2, brass);
            Line(1, top - 2, 1, top - 4, edge);
            Dot(-2, top, brass);
        }
        // 肩、头和衣物逐行前倾，保持头部原像素不拉长。
        for (int y = 0; y < ph; y++)
        for (int x = 0; x < pw; x++)
        {
            int h = y - py;
            string part = Part(x, y);
            if (h < 2 || part?.StartsWith("arm.") == true || part?.StartsWith("hand.") == true ||
                part?.StartsWith("leg.") == true || part?.StartsWith("foot.") == true) continue;
            float bend = Mathf.Clamp01((h - 2) / 4f);
            int cx = x - px + side - Mathf.RoundToInt(k.Lean * bend);
            int cy = hip + h - 2 - Mathf.RoundToInt(k.Lift * bend);
            Dot(cx, cy, clothes[y * pw + x]);
        }
        // 近侧大腿、回折的小腿和靴子遮在鞍前。
        if (k.Stand)
        {
            for (int leg = -1; leg <= 1; leg += 2)
            {
                Line(side, hip, side + leg, hip - 2, trouser);
                Line(side + leg, hip - 2, side + leg - 1, hip - 2, boot);
            }
        }
        else
        {
            int knee = side - (k.Rest ? 2 : Math.Max(1, k.Leg - k.Lean / 3));
            int sole = hip - (k.Rest ? 1 : Math.Min(4, 2 + k.Leg));
            int toe = k.Rest ? side + 1 : side + Math.Max(0, k.Lean / 3);
            Line(side + 1, hip - 1, knee, hip - 2, edge);
            Line(knee - 1, hip - 1, toe - 1, sole, edge);
            Line(side + 1, hip, knee, hip - 1, trouser);
            Line(knee, hip - 1, toe, sole, trouser);
            Line(toe, sole, toe - 1, sole, boot);
            if (k.Tack && !k.Rest && side == 0) Dot(toe, sole - 1, brass);
        }
        int shoulder = side - k.Lean / 2;
        int upper = hip + 2 - k.Lift / 2;
        int hand = k.Rest ? side - 1 : k.Hand, wrist = k.Rest ? hip + 1 : k.Wrist;
        if (k.Tack && side == 0 && !k.Rest && !k.Stand)
        {
            int jaw = Mathf.Max(-9, Mathf.Min(neck, -Mathf.RoundToInt(seat * scale * .73f)));
            Line(jaw, top - 1, shoulder - 2, hip + 1, leather);
            Dot(jaw, top - 1, brass);
        }
        Line(shoulder, upper - 1, hand, wrist - 1, edge);
        Line(shoulder, upper, hand, wrist, coat);
        Line(shoulder, upper - 1, (hand + shoulder) / 2, wrist - 1, coat);
        Dot(hand, wrist, skin);
        if (k.Rest)
        {
            Line(side - 2, hip, side + 2, hip, trouser);
            Dot(side - 1, hip + 1, skin);
            Dot(side + 1, hip + 1, skin);
        }
        var texture = new Texture2D(stride, rows, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(canvas);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, stride, rows), new Vector2(.5f, (float)bottom / rows),
            person.pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }
}
