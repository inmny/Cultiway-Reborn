using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.Status;

/// <summary>把贴身毒斑和短亮交给毒矢使用的地图画层。</summary>
internal static class PoisonStatusDrawing
{
    /// <summary>每份状态在共用网格中保留自己的像素格。</summary>
    private const int Size = 48;
    /// <summary>同一人物的多层中毒已经在状态画面系统合并。</summary>
    private static readonly Dictionary<long, PixelWorldCanvas> Canvases = new();
    /// <summary>本帧实际画过的人物。</summary>
    private static readonly HashSet<long> Visible = new();
    /// <summary>在遍历之后离开画层的人物。</summary>
    private static readonly List<long> Removed = new();

    /// <summary>绘制常驻毒斑，首次命中或实际扣血时在身旁鼓起两点毒滴。</summary>
    internal static void Draw(long actorId, Vector3 foot, float width, float height, Color tint, float age, double now,
        float release, float pulse, Vector2 direction, Vector3 contactOffset)
    {
        if (width <= .001f || height <= .001f) return;
        if (!Canvases.TryGetValue(actorId, out var canvas))
        {
            canvas = new PixelWorldCanvas(PixelWorldCast.WorldEffectRoot(World.world), "中毒",
                RenderSortingLayerNames.EffectsTop_5, PixelWorldSharedLayers.ActorOverlayOrder, Size, Size, Size);
            Canvases.Add(actorId, canvas);
        }
        Visible.Add(actorId);
        canvas.Place(new Vector2(foot.x, foot.y + foot.z + height * .46f), false);
        canvas.SetWorldScale(width, height);
        canvas.Clear();
        canvas.SpellInk(PixelSpellInk.PoisonStains, new Rect(4f, 4f, 40f, 40f),
            new Vector4(Size, actorId & 1023, (float)(now % 720d), tint.a), tint);

        float time = Mathf.Min(age, pulse);
        if (release < 0f && time < StatusMotion.SettleTime)
        {
            float progress = Mathf.Clamp01(time / StatusMotion.SettleTime);
            float side = direction.x > 0f ? -1f : 1f;
            Vector2 contact = new(.5f + contactOffset.x / width, .96f - (contactOffset.y + contactOffset.z) / height);
            for (int i = 0; i < 2; i++)
            {
                Vector2 spot = new(.5f + side * (.18f + i * .18f), .45f - progress * .28f);
                if (age < StatusMotion.SettleTime && direction != Vector2.zero)
                    spot = Vector2.Lerp(contact, spot, progress);
                float radius = Size * (.096f - i * .025f);
                Vector2 point = spot * Size;
                Rect bounds = new(point - Vector2.one * (radius + 1f), Vector2.one * (2f * radius + 2f));
                canvas.SpellInk(PixelSpellInk.VenomDrop, bounds, new Vector4(side, 0f, radius, progress),
                    new Vector4(Size, 0f), new Vector4(point.x, Size - point.y, .88f * (1f - progress), 1f));
            }
        }
        canvas.Publish();
    }

    /// <summary>退场、出镜或换世界时，把不再出现的画稿从共享层移除。</summary>
    internal static void FinishFrame()
    {
        foreach (var entry in Canvases)
            if (!Visible.Contains(entry.Key)) Removed.Add(entry.Key);
        foreach (long id in Removed)
        {
            Canvases[id].Dispose();
            Canvases.Remove(id);
        }
        Removed.Clear();
        Visible.Clear();
    }
}
