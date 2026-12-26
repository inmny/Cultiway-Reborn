using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using UnityEngine;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    internal const string ClothingKey = "Cultiway.Residents.Clothes";
    /// <summary>保存原版色板主色，读档不用临时色板序号。</summary>
    internal const string DyeKey = "Cultiway.Residents.Dye";
    private sealed class Appearance
    {
        internal Sprite[] Moving, Idle;
        internal Vector2[] Hands, Resting;
        internal int Clothing;
        internal string Dye;
    }

    private static readonly Dictionary<(long Actor, uint Variant, bool Young, int Color, ActorSex Sex, int Skin, int Shade, long Id), Appearance> appearances = new();
    private static Sprite[] flameFrames;
    private static readonly List<(Vector2 Point, Sprite Frame, float Size, float Facing, double Time)> fallen = new();

    /// <summary>从种族已有的平民服饰中取样。同一人流的衣身、性别、头型和手部挂点一起缓存。</summary>
    private static Appearance Look(Actor actor, uint seed, bool young, Form form, long id)
    {
        if (actor?.data == null || !actor.isAlive() || actor.kingdom == null || actor.asset.has_override_sprite || actor.asset.is_boat) return null;
        // 衣料沿用当地现成色板，地图上的势力颜色仍由原版决定。
        var dye = ((seed >> 9) % 5) switch
        {
            1 => actor.culture?.getColor(),
            2 => actor.subspecies?.getColor(),
            3 => actor.language?.getColor(),
            _ => actor.kingdom.getColor()
        } ?? actor.kingdom.getColor();
        var key = (actor.id, seed % 12, young, dye.index_id, form?.Sex ?? actor.data.sex,
            form?.Skin ?? actor.data.phenotype_index, form?.Shade ?? actor.data.phenotype_shade, id);
        if (appearances.TryGetValue(key, out var cached)) return cached;
        var data = new ActorAvatarData();
        data.setData(actor);
        data.sex = key.Item5;
        data.phenotype_index = key.Item6;
        data.phenotype_skin_shade = key.Item7;
        data.kingdom_color = dye;
        data.is_adult = !young;
        data.is_king = data.is_warrior = data.is_egg = false;
        data.head_id = form?.Head ?? -1;
        data.actor_id = id;
        var texture = data.getTextureAsset();
        string path = null;
        int clothing = -1;
        if (!young && texture.has_advanced_textures && data.mutation_skin_asset == null)
        {
            var styles = data.sex == ActorSex.Female ? data.asset.skin_citizen_female : data.asset.skin_citizen_male;
            if (styles is { Length: > 0 })
            {
                clothing = (int)(key.Item2 % styles.Length);
                path = texture.texture_path_base + styles[clothing];
            }
        }
        var animation = DynamicActorSpriteCreatorUI.getContainerForUI(data.asset, data.is_adult, texture,
            data.mutation_skin_asset, pTexturePath: path);
        if (animation?.walking?.frames is not { Length: > 0 } frames) return null;
        var look = new Appearance { Clothing = clothing, Dye = dye.color_main };
        (look.Moving, look.Hands) = ColorFrames(frames);
        (look.Idle, look.Resting) = animation.idle?.frames is { Length: > 0 } rest ? ColorFrames(rest) : (look.Moving, look.Hands);
        if (appearances.Count >= 2048) appearances.Clear();
        return appearances[key] = look;

        (Sprite[], Vector2[]) ColorFrames(Sprite[] source)
        {
            var pictures = new Sprite[source.Length];
            var grips = new Vector2[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                pictures[i] = data.getColoredSprite(source[i], animation);
                grips[i] = animation.dict_frame_data.TryGetValue(source[i].name, out var frame) ? frame.pos_item : Vector2.zero;
            }
            return (pictures, grips);
        }
    }

    private static void Part(QuantumSpriteAsset asset, Sprite frame, Vector3 pos, float x, float y, float angle, Color color)
    {
        if (frame == null) return;
        var image = QuantumSpriteLibrary.drawQuantumSprite(asset, pos);
        image.setSprite(frame);
        image.transform.localScale = new Vector3(x, y, 1);
        image.transform.localRotation = Quaternion.Euler(0, 0, angle);
        image.setColor(ref color);
    }

    /// <summary>受击时保留命中当拍的形象和脚点。只有已经减员的人流才出现倒地帧。</summary>
    private static void Respond(Walk walk, double now, bool burn, bool died)
    {
        walk.HitAt = now;
        if (burn) walk.BurnUntil = now + 1.55;
        if (!died || walk.Tile.zone?.visible != true || !MapBox.isRenderGameplay() || fallen.Count >= 120) return;
        bool young = WorldCalendar.Year(now) - walk.Row.Year < walk.Row.Adult;
        var look = Look(walk.Model, walk.Seed, young, walk.Row.AppearanceFor(walk.Id), walk.Id);
        if (look != null) fallen.Add((walk.Position, look.Idle[0], young ? .08f : .1f, walk.Facing, now));
    }

    /// <summary>地图、动作及火场共用同一个脚点。动作仅表现附近的工作，不在绘制时领取产出。</summary>
    internal static void Draw(QuantumSpriteAsset asset)
    {
        if (World.world?.cities == null) return;
        double now = World.world.getCurWorldTime();
        if (!MapBox.isRenderGameplay()) { fallen.Clear(); return; }
        int year = WorldCalendar.Year(now);
        for (int i = fallen.Count - 1; i >= 0; i--)
        {
            var body = fallen[i];
            float age = (float)(now - body.Time);
            if (age > 1.5f) { fallen.RemoveAt(i); continue; }
            if (!MapModeVisuals.WarFogRenderer.CanSee(World.world.GetTile((int)body.Point.x, (int)body.Point.y))) continue;
            float fall = Mathf.SmoothStep(0, 1, age * 4);
            var pos = (Vector3)body.Point + new Vector3(.22f * body.Facing * fall, .1f, -.02f);
            Part(asset, body.Frame, pos, -body.Size * body.Facing, body.Size, -86 * body.Facing * fall,
                new Color(.86f, .52f, .45f, Mathf.Clamp01((1.5f - age) * 2)));
        }
        // 留出屏幕边缘的缓冲带，先复用正在显示的名额，再让新进镜的行人补进来。
        var camera = World.world.camera;
        Vector2 centre = camera.transform.position;
        float height = camera.orthographicSize;
        float width = height * camera.aspect;
        int drawn = 0;
        int frame = Time.frameCount;
        for (int pass = 0; pass < 2; pass++)
        foreach (City city in World.world.cities.list)
        {
            if (!city.isAlive() || Count(city) == 0 || city.units.Count == 0 || !city.zones.Any(z => z.visible)) continue;
            var district = Locate(city, now);
            foreach (var walk in district.Routes)
            {
                if (walk.Inside || !walk.Tile.zone.visible || walk.Row.People <= 0 ||
                    MapModeVisuals.WarFogRenderer.HiddenAt(city.kingdom, walk.Tile)) continue;
                Vector2 delta = walk.Position - centre;
                if (Mathf.Abs(delta.x) > width + 2 || Mathf.Abs(delta.y) > height + 2) continue;
                if (walk.LastDraw == frame || (walk.LastDraw >= frame - 1) != (pass == 0)) continue;
                if (Mathf.Abs(delta.x) < width * .4f && Mathf.Abs(delta.y) < height * .4f)
                    walk.ProtectedUntil = Math.Max(walk.ProtectedUntil, now + 2);
                bool young = year - walk.Row.Year < walk.Row.Adult;
                var look = Look(walk.Model, walk.Seed, young, walk.Row.AppearanceFor(walk.Id), walk.Id);
                if (look == null) continue;
                walk.LastDraw = frame;
                walk.Size = young ? .08f : .1f;
                DrawWalker(asset, walk, look, young, district.Danger, now);
                if (++drawn >= 800) return;
            }
        }
    }

    private static void DrawWalker(QuantumSpriteAsset asset, Walk walk, Appearance look, bool young, bool danger, double now)
    {
        var frames = walk.Walking ? look.Moving : look.Idle;
        int frame = (int)(now * (walk.Walking ? danger ? 12 : 7 : 3) + walk.Seed % 31) % frames.Length;
        var pos = new Vector3(walk.Position.x, walk.Position.y, -walk.Position.y * .001f);
        float size = walk.Size;
        float doorway = walk.Phase == Journey.Enter ? Mathf.Clamp01((float)(walk.RestUntil - now) / .32f) :
            Mathf.Clamp01((float)(now - walk.DoorTime) / .28f);
        // 入口处先从建筑下沿露出，再走到脚点，返回时按相反顺序进入。
        pos.y += .34f * (1 - doorway);
        size *= .68f + .32f * doorway;
        float side = walk.Facing;
        float hit = Mathf.Clamp01(1 - (float)(now - walk.HitAt) * 2.7f);
        bool burning = walk.BurnUntil > now;
        var task = young || danger || burning || hit > 0 ? Errand.Walk : walk.Task;
        bool labour = task is Errand.Tend or Errand.Mine or Errand.Build;
        float stroke = labour ? Mathf.Pow(.5f + .5f * Mathf.Sin((float)(now % 100) * 8 + walk.Seed % 17), 2f) : 0;
        var shadow = walk.Model.asset.texture_asset.shadow_sprite;
        Part(asset, shadow, pos + Vector3.down * .04f, size, size, 0, new Color(0, 0, 0, .34f * doorway));
        pos.y += Mathf.Sin(hit * Mathf.PI) * .24f - stroke * .09f;
        pos.x -= side * hit * .13f;
        Color tint = walk.HealUntil > now ? new Color(.64f, 1f, .87f) : walk.PoisonUntil > now || walk.Row.PoisonTicks > 0 ?
            new Color(.56f, 1f, .46f) : walk.SlowUntil > now ? new Color(.62f, .84f, 1f) :
            walk.Row.Wounds > 0 ? new Color(1f, .68f, .63f) : Color.white;
        tint.a = doorway;
        float tilt = side * (hit * 26 - stroke * 17 - (danger ? 8 : 0));
        Part(asset, frames[frame], pos, -side * size, size, tilt, Color.Lerp(tint, new Color(1, .16f, .08f), hit));
        if (burning)
        {
            flameFrames ??= SpriteTextureLoader.getSpriteList("effects/fx_status_burning_t");
            if (flameFrames is { Length: > 0 })
            {
                var fire = flameFrames[(int)(now * 12 + walk.Seed % 7) % flameFrames.Length];
                float height = size * Mathf.Clamp01((float)(walk.BurnUntil - now) * 3);
                Part(asset, fire, pos + new Vector3(0, size * 4, -.025f), size, height, 0, Color.white);
            }
        }
        if (task == Errand.Walk) return;
        string id = task switch { Errand.Tend => "hoe", Errand.Mine => "pickaxe", Errand.Build => "hammer",
            Errand.Read => "book", _ => "basket" };
        var tools = AssetManager.unit_hand_tools.get(id)?.gameplay_sprites;
        if (tools is not { Length: > 0 }) return;
        Vector2 hand = (walk.Walking ? look.Hands : look.Resting)[frame];
        if (hand == Vector2.zero) hand = new Vector2(-3, 4);
        Vector3 offset = Quaternion.Euler(0, 0, tilt) * new Vector3(hand.x * -side * size, hand.y * size, -.02f);
        Part(asset, tools[0], pos + offset, -side * size, size, labour ? side * (26 - 99 * stroke) : 0, Color.white);
    }
}
