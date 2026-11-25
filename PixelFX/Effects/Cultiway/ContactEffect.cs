#if PIXELFX_LIBRARY
using System;
using System.Collections.Generic;
using System.Numerics;

namespace PixelFx.Cultiway;

/// <summary>只在真实结果处生长的亮点、碎片及余势。</summary>
internal sealed class ContactEffect : EffectInstance
{
    /// <summary>一次施放内的实际结果与可复用的像素图。</summary>
    private readonly EffectStart start;
    private readonly PixelImage shard, flash;
    /// <summary>当前真实世界时刻推导出的年龄。</summary>
    private float age;

    /// <summary>固定结果时刻，之后只按世界秒数推进。</summary>
    internal ContactEffect(EffectStart start, PixelImage shard, PixelImage flash)
    {
        this.start = start;
        this.shard = shard;
        this.flash = flash;
    }

    /// <inheritdoc />
    public override bool Completed => age >= Duration;

    /// <summary>接触的尾段长度由结果类别决定。</summary>
    private float Duration => start.Event.Kind switch
    {
        EffectEventKind.Released => .26f,
        EffectEventKind.Damage => .31f,
        EffectEventKind.WorldResult => .85f,
        _ => .56f
    };

    /// <inheritdoc />
    public override void Update(double time) => age = Math.Max(0, (float)(time - start.Event.Time));

    /// <inheritdoc />
    public override void Draw(List<PixelDraw> output)
    {
        float power = Math.Min(9, Math.Max(.5f, start.Event.Strength));
        float size = (float)Math.Sqrt(power) * (start.Event.Kind == EffectEventKind.Clash ? 1.1f : .76f);
        Vector3 direction = OfficialEffects.FlatDirection(start.Event.Direction);
        Vector3 across = new(-direction.Y, direction.X, 0);
        float life = PixelMotion.Clamp01(1 - age / Duration);
        if (age < .14f)
        {
            float spread = size * (1 + 3 * age);
            var tint = Rgba32.Mix(start.Tint, new Rgba32(255, 248, 211), .52f)
                .WithAlpha((byte)(255 * PixelMotion.Clamp01(1 - age / .14f)));
            output.Add(new PixelDraw(flash, start.Event.Point, across * spread, Vector3.UnitZ * spread,
                PixelPlacement.Billboard, tint, light: true));
        }

        int count = start.Event.Kind switch
        {
            EffectEventKind.Released => 4,
            EffectEventKind.Damage => 5,
            EffectEventKind.WorldResult => 11,
            _ => 8
        };
        for (int i = 0; i < count; i++)
        {
            float side = PixelMotion.Noise(start.Seed, i * 3) * 2 - 1;
            float speed = .9f + PixelMotion.Noise(start.Seed, i * 3 + 1) * 3.2f;
            float lift = .8f + PixelMotion.Noise(start.Seed, i * 3 + 2) * 2.4f;
            Vector3 velocity = (direction * speed + across * side * 2.6f) * size + Vector3.UnitZ * lift * size;
            Vector3 point = PixelMotion.Ballistic(start.Event.Point, velocity, -11f * size, age);
            point.Z = Math.Max(start.Event.Point.Z - size * .18f, point.Z);
            float piece = (.13f + .22f * PixelMotion.Noise(start.Seed + 1, i)) * size * life;
            if (piece < .025f) continue;
            output.Add(new PixelDraw(shard, point, across * piece, Vector3.UnitZ * piece, PixelPlacement.Billboard,
                start.Tint.WithAlpha((byte)(205 * life))));
        }
    }
}
#endif
