using Cultiway.Content.Combat;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.Components;

internal sealed partial class JournalInspection
{
    private Actor arenaActor;
    private Image held;
    private Sprite actorSprite;
    private RectTransform arena;
    private readonly List<(Image Body, Image Life, Image Shield, Image Shadow)> figures = new();
    private readonly List<string> receipts = new();
    private (int Lost, int Added, int Blocked, int Follow, int Shield, int Status, int Cleared, int Tiles, int Gained, int Spent, int Moved, int Objects, int MissingTarget, int UnavailableSlot) displayed;
    private SubWorldCombat shownScene;

    /// <summary>地块、人物和前景必须共用原始画布的宽高比和同一原点。</summary>
    private void PlaceArena()
    {
        float width = stage.rect.width;
        float top = 55;
        if (journal.Volume.HasValue)
        {
            bool large = journal.Volume is UiVolume.Rehearsal or UiVolume.Catalog;
            width = large ? 282 : 234;
            top = large ? 33 : 34;
        }
        Place(picture.rectTransform, (stage.rect.width - width) / 2, top, width, width / 1.2f);
    }

    /// <summary>只在换人时解析原版整身图。人物、血条与法术共用同一取景框。</summary>
    private void BindArena()
    {
        spell.SetPaper(journal.Volume.HasValue && !showGround);
        var frame = picture.rectTransform;
        arena = Block(stage, "Duel", frame.anchoredPosition.x - frame.rect.width * .5f, -frame.anchoredPosition.y - frame.rect.height * .5f, frame.rect.width, frame.rect.height, Color.clear).rectTransform;
        arena.SetSiblingIndex(frame.GetSiblingIndex());
        arena.gameObject.AddComponent<RectMask2D>();
        var ground = new GameObject("Ground", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        ground.transform.SetParent(arena, false);
        ground.raycastTarget = false;
        ground.texture = spell.Ground;
        Place(ground.rectTransform, 0, 0, frame.rect.width, frame.rect.height);
        var human = AssetManager.actor_library.get("human");
        var animation = DynamicActorSpriteCreatorUI.getContainerForUI(human, true, human.texture_asset);
        var sample = animation.walking.frames[0];
        actorSprite = DynamicActorSpriteCreatorUI.getUnitSpriteForUI(human, sample, animation, true, ActorSex.Male,
            human.getDefaultPhenotypeAsset().phenotype_index, 1, WildKingdomsManager.neutral.getColor(), 11L, 2);
        AddFigures();
    }

    private void AddFigures()
    {
        for (int i = figures.Count; i < spell.Scene.Fighters.Count; i++)
        {
            var actor = spell.Scene.Fighters[i];
            var shadow = Art(arena, "Foot", 0, 0, 1, 1, UiResources.Shadow);
            shadow.transform.SetSiblingIndex(i + 1);
            var body = Block(arena, "Fighter", 0, 0, 20, 20, Color.white);
            body.preserveAspect = true;
            body.rectTransform.pivot = new Vector2(.5f, 0f);
            body.sprite = actor.Id == 1 && arenaActor != null ? ActorPortraitStage.Frame(arenaActor) ?? actorSprite : actorSprite;
            if (actor == spell.Scene.Structure)
            {
                bool plant = (Core.Skills.Spells.RecipeComposer.AvailableEvents(spell.Recipe) & Core.Skills.Spells.SpellEventKind.Grown) != 0;
                var asset = AssetManager.buildings.list.FirstOrDefault(entry => plant ? entry.flora_type == FloraType.Tree : entry.id.Contains("house_human"));
                if (asset != null)
                {
                    asset.checkSpritesAreLoaded();
                    var buildingSprite = asset.building_sprites.animation_data.FirstOrDefault()?.main?.FirstOrDefault();
                    if (buildingSprite != null)
                    {
                        var color = AssetManager.kingdom_colors_library.get("navy");
                        body.sprite = asset.atlas_asset == null ? buildingSprite :
                            DynamicSprites.getRecoloredBuilding(buildingSprite, color, asset.atlas_asset);
                    }
                }
            }
            if (actor.Id == 1) spell.UseFigure(body.sprite);
            var track = Block(arena, "Health", 0, 0, 24, 3, Style.Dusk);
            var life = Block(track.transform, "Remaining", 1, 1, 22, 1, actor.Friendly ? Style.Jade : new Color32(242, 123, 90, 255));
            var shield = Block(track.transform, "Absorb", 1, -1, 22, 1, new Color32(117, 211, 248, 255));
            life.rectTransform.pivot = shield.rectTransform.pivot = new Vector2(0f, .5f);
            life.rectTransform.anchoredPosition = new Vector2(1f, -1.5f);
            shield.rectTransform.anchoredPosition = new Vector2(1f, .5f);
            figures.Add((body, life, shield, shadow));
        }
        if (held == null && spell.Weapon is { } weapon)
        {
            var asset = arenaActor?.getWeaponAsset();
            if (asset == null || asset.group_id != weapon.Group)
                asset = AssetManager.items.list.FirstOrDefault(item => item.group_id == weapon.Group);
            if (asset != null)
            {
                held = Block(arena, "Held", 0, 0, 24, 24, Color.white);
                held.sprite = ItemRendering.getItemMainSpriteFrame(asset);
                held.preserveAspect = true;
                held.enabled = held.sprite != null;
            }
        }
        shownScene = null;
    }

    private void RefreshArena()
    {
        SubWorldCombat scene = spell.Scene;
        if (onShelf) UpdateSequence();
        if (figures.Count < scene.Fighters.Count) AddFigures();
        float pixels = arena.rect.width / spell.View.width;
        for (int i = 0; i < figures.Count; i++)
        {
            var (body, life, shield, shadow) = figures[i];
            bool present = i < scene.Fighters.Count && scene.Fighters[i].Active;
            if (body.gameObject.activeSelf != present)
            {
                shadow.gameObject.SetActive(present);
                body.gameObject.SetActive(present);
                life.transform.parent.gameObject.SetActive(present);
            }
            if (!present) continue;
            var actor = scene.Fighters[i];
            if (actor.Principal != null)
            {
                var species = AssetManager.actor_library.get(actor.Species);
                var animation = DynamicActorSpriteCreatorUI.getContainerForUI(species, true, species.texture_asset);
                var frames = actor.Foot != actor.PreviousFoot ? animation?.walking?.frames : animation?.idle?.frames;
                body.sprite = frames is { Length: > 0 } ? frames[(int)(scene.Time * 8) % frames.Length] : species.getSpriteIcon();
            }
            var point = ((Vector2)actor.Foot - spell.View.min) * pixels;
            point.y -= arena.rect.height;
            shadow.rectTransform.anchoredPosition = point;
            shadow.rectTransform.sizeDelta = new Vector2(1.65f, .44f) * pixels;
            point.y += actor.Foot.z * pixels * .83f;
            float age = (float)scene.Time;
            var pose = Pose(actor, age);
            float size = pixels * (scene.Structure == actor ? 2.1f : 1.64f);
            body.rectTransform.anchoredPosition = point;
            body.rectTransform.sizeDelta = new Vector2(size, size);
            // 原版整身图朝左。镜像和前倾绕同一个脚点，血条与场景物件独立显示。
            float mirror = actor.FacingRight ? -1f : 1f;
            body.rectTransform.localScale = new Vector3(mirror * pose.Scale.x, pose.Scale.y, 1f);
            body.rectTransform.localRotation = Quaternion.Euler(0, 0, actor.Alive ? mirror * pose.Lean : 90);
            body.color = age - actor.LastHit < .13f ? new Color32(255, 115, 95, 255) :
                age - actor.LastHeal < .2f ? Style.Jade : actor.Has("poison", age) ? new Color32(175, 235, 108, 255) :
                actor.Has("slow", age) ? new Color32(135, 213, 255, 255) : Color.white;
            ((RectTransform)life.transform.parent).anchoredPosition = point + new Vector2(0, size + 3);
            life.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 22f * actor.Health / actor.Maximum);
            shield.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 22f * Mathf.Clamp01(actor.Shield / 35f));
        }
        if (held != null && held.enabled)
        {
            var hand = Project(spell.Weapon.Hand);
            var tip = Project(spell.Weapon.Tip);
            var line = tip - hand;
            float angle = Mathf.Atan2(line.y, line.x) * Mathf.Rad2Deg;
            Vector2 centre = Vector2.Lerp(hand, tip, .42f);
            angle += EquippedWeaponVisualService.ResolveSpriteAngle(held.sprite);
            // 招式结束后留下的是最后一帧挂点。人物转身时绕脚点镜像整件持物。
            bool mirror = spell.Weapon.MirrorRestWeapon;
            if (mirror) centre.x = 2f * Project(scene.Fighters[0].Foot).x - centre.x;
            held.rectTransform.anchoredPosition = centre;
            held.rectTransform.sizeDelta = Vector2.one * Mathf.Max(16, line.magnitude * 1.4f);
            held.rectTransform.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
            held.rectTransform.localRotation = Quaternion.Euler(0, 0, mirror ? -angle : angle);
        }
        Vector2 Project(Vector3 p) => ((Vector2)p - spell.View.min) * pixels + Vector2.up * (p.z * pixels * .83f - arena.rect.height);
        var actual = (scene.HealthLost, scene.HealthRestored, scene.Intercepts, scene.FollowUps,
            Mathf.RoundToInt(scene.Absorbed), scene.Applications, scene.Purged, scene.Changes,
            Mathf.RoundToInt(scene.Recovered), Mathf.RoundToInt(scene.Drained), scene.Moves, scene.ObjectChanges, scene.MissingTarget, scene.UnavailableSlot);
        if (scene.MissingDryGround && scene.Released == 0)
        {
            note.text = T("VeinBlocked");
            return;
        }
        if (shownScene == scene && displayed == actual) return;
        shownScene = scene;
        displayed = actual;
        receipts.Clear();
        Show("Damage", displayed.Lost);
        Show("Restored", displayed.Added);
        Show("Intercepted", displayed.Blocked);
        Show("Guarded", displayed.Shield);
        Show("Followed", displayed.Follow);
        Show("Applied", displayed.Status);
        Show("Purged", displayed.Cleared);
        Show("Terrain", displayed.Tiles);
        Show("Recovered", displayed.Gained);
        Show("Drained", displayed.Spent);
        Show("Moved", displayed.Moved);
        Show("ChangedObject", displayed.Objects);
        if (displayed.Follow == 0 && displayed.MissingTarget != 0) receipts.Add(T("MissingTarget"));
        else if (displayed.Follow == 0 && displayed.UnavailableSlot != 0) receipts.Add(T("UnavailableSlot"));
        note.text = receipts.Count == 0 ? T(spell.PersonalShield ? "Shield" : spell.Blocked ? "Obstructed" : "Rehearsal") : string.Join(" · ", receipts);
        void Show(string label, int amount)
        {
            if (amount > 0) receipts.Add(string.Format(T(label), amount));
        }
    }

    private ActorActionPose Pose(SubWorldCombat.Fighter actor, float age)
    {
        var recipe = spell.Recipe;
        if (actor.Principal != null)
            return actor.Pose(age, actor.Motion, actor.MotionDuration, age - (float)actor.MotionStart, false);
        bool hurt = age - actor.LastHit < .25;
        if (!hurt && actor.Id != 1) return new ActorActionPose(0, 1, 1);
        return actor.Pose(age, spell.Weapon?.Motion ?? recipe?.ActorAction ?? ActorActionId.Cast,
            spell.Weapon?.Preparation ?? spell.Artifact?.Preparation ?? recipe?.Preparation ?? 0f, age, false);
    }

    private void ClearArena()
    {
        if (arena != null)
        {
            arena.gameObject.SetActive(false);
            Destroy(arena.gameObject);
        }
        held = null;
        shownScene = null;
        actorSprite = null;
        arenaActor = null;
        figures.Clear();
    }
}
