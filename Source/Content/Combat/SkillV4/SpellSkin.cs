using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>这种形体自行把精确的边界交给公共笔法，无需再从外接体推一次。</summary>
internal interface IInkBody { }

/// <summary>复合材质可以指定起手色。只影响载体的聚力与离手光，不参与元素计算。</summary>
internal interface IOpeningInk
{
    /// <summary>由配方的第一股力量决定。</summary>
    Pigment OpeningColor { get; }
}

/// <summary>材质选择色阶与动态。主体、地表、身法、接触都读取该份选择。</summary>
internal readonly struct SpellSkin(Pigment color, InkPattern texture, InkPattern scatter, InkPattern strike = null, InkPattern trace = null)
{
    /// <summary>不改变实际元素和接续条件。</summary>
    internal readonly Pigment Color = color;
    /// <summary>附着在形体上的运动纹理。</summary>
    internal readonly InkPattern Texture = texture;
    /// <summary>材质受到冲击时的运动。</summary>
    internal readonly InkPattern Scatter = scatter;

    /// <summary>确认命中时的材质动作，未单独指定时沿用原有散开方式。</summary>
    internal readonly InkPattern Strike = strike ?? scatter;
    /// <summary>短时地面痕迹。没有地面沉积的材质可以留空。</summary>
    internal readonly InkPattern Trace = trace;

    /// <summary>按触地时的地表选画法。水面受热冒汽，导电时保留电色。</summary>
    /// <param name="material">实际来物材质。</param>
    /// <param name="wet">触点是否有水。</param>
    internal static (InkPattern Pattern, Pigment Color) Ground(string material, bool wet)
    {
        var skin = For(material);
        if (!wet) return (skin.Trace, skin.Color);
        if (material == Fire) return (InkPatterns.Steam, For(Ice).Color);
        return (InkPatterns.Ripples, material == Lightning ? skin.Color : For(Water).Color);
    }

    /// <summary>起手和离手使用同一色阶，单一材质沿用法体本色。</summary>
    internal static Pigment Opening(SpellRecipe recipe) =>
        recipe.Shape is IOpeningInk opening ? opening.OpeningColor : For(recipe.Material).Color;

    /// <summary>沿用施法源已有的色阶，只有物性不同的组合需要另外指定笔法。</summary>
    internal static SpellSkin For(string material)
    {
        var pigment = SpellSourceRuntime.Palette(material).Pigment;
        return material switch
        {
            Ice => new(pigment, InkPatterns.Cleavage, InkPatterns.Shatter, InkPatterns.Splinters, InkPatterns.Rime),
            Water => new(pigment, InkPatterns.Current, InkPatterns.Splash, trace: InkPatterns.Ripples),
            Wood => new(pigment, InkPatterns.Foliage, InkPatterns.Leaves),
            Poison => new(pigment, InkPatterns.Bubbles, InkPatterns.Splash, trace: InkPatterns.Ripples),
            Earth => new(pigment, InkPatterns.Grit, InkPatterns.Shatter, InkPatterns.Crushed, InkPatterns.Fracture),
            Wind => new(pigment, InkPatterns.Current, InkPatterns.Gust),
            Metal => new(pigment, InkPatterns.Cleavage, InkPatterns.Sparks, trace: InkPatterns.Fracture),
            Lightning => new(Pigment.Arc, InkPatterns.Charge, InkPatterns.Sparks, InkPatterns.Forks, InkPatterns.Fracture),
            Fire => new(Pigment.Flame, InkPatterns.Cinders, InkPatterns.Sparks, InkPatterns.Flare, InkPatterns.Coals),
            Yin or Chaos => new(pigment, InkPatterns.Bubbles, InkPatterns.Gust),
            _ => new(pigment, InkPatterns.Charge, InkPatterns.Pulse)
        };
    }
}

/// <summary>冰晶、水流与灵力共用实际护面。相同挡面不重复建图、订阅或处理伤害。</summary>
internal abstract class InkScreen(InkPattern pattern, Pigment color, float tail)
    : SpellShape, ISpellShadowArt, IInkBody
{
    /// <summary>地面中点、半宽、全高和半厚均取这次屏障的真实形体。</summary>
    private InkPose Surface(in SpellFrame frame, float rise, int seed,FieldPulse impact=null)
    {
        var volume = Measure(frame);
        Vector2 bottom = InkPose.Project(volume.Centre - Vector3.forward * volume.Half.z);
        return new(bottom, frame.Side * volume.Half.x,
            Vector2.up * (2 * WorldSpellBrush.HeightProjection * volume.Half.z * rise),
            frame.Age, 0, volume.Half.y, seed + frame.Seed, ground:volume.Centre.y,
            working:impact?.Fired==true ? Mathf.Clamp01(1-(frame.Age-impact.Age)*3.8f):0,
            section:impact?.Fired==true?(Vector2)impact.Contact-bottom:default,tension:frame.Tension);
    }

    /// <summary>同一挡面从抬起、扛住第一击到破散，始终沿用装卷时登记的表面。</summary>
    internal void Dress(SpellRecipe recipe, InkPattern draw, Pigment dye)
    {
        InkPattern surface = InkPatterns.Standing(draw);
        recipe.Illustration = (frame, brush, preparing) =>
        {
            Paint(frame, brush, preparing, surface, dye);
            return true;
        };
        recipe.Withdrawal = (frame, brush) =>
        {
            if (brush is WorldSpellBrush world) Withdraw(world, frame, surface, dye);
        };
    }

    /// <summary>画帛、冰、水和风等挡面共享落脚线、实际高度与撞击位置。</summary>
    internal void Paint(in SpellFrame frame,ISpellBrush brush,bool preparing,InkPattern draw,Pigment dye)
    {
        if (brush is not WorldSpellBrush world) return;
        if (preparing)
        {
            if (frame.Progress>0)
                world.Paint(draw, Surface(frame, Brushwork.Wind(frame.Progress,frame.Tension) * frame.Progress, world.Seed), dye);
            return;
        }
        var pose=Surface(frame,1,world.Seed,world.Cast.ReadPulse(frame.Seed));
        if (world.Paint(draw,pose,dye,pose.Scale+.45f) && Config.shadows_active)
            world.Shade.Shadow(frame.Position,pose.X.magnitude,pose.Scale,.52f,frame.Side);
    }

    /// <inheritdoc />
    public override void DrawPreparation(in SpellFrame frame,ISpellBrush brush)=>Paint(frame,brush,true,pattern,color);
    /// <inheritdoc />
    public override void Draw(in SpellFrame frame,ISpellBrush brush)=>Paint(frame,brush,false,pattern,color);

    /// <summary>只在真实挡点产生压力波，击破和自然消退均由阵位结束触发。</summary>
    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if (result.Kind != SpellEventKind.Intercepted || brush is not WorldSpellBrush world) return;
        var pose = new InkPose(InkPose.Project(result.Point), result.DirectionOr(frame.Forward), frame.Side,
            0, 0, Mathf.Min(3, frame.DetailScale), frame.Seed + world.Seed, ground:result.Point.y);
        world.After(InkPatterns.Pulse, pose, color, .23f);
    }

    /// <summary>只存最后一次确认的投影，不保留原始屏障和人物。</summary>
    internal void Withdraw(WorldSpellBrush world, in SpellFrame frame) => Withdraw(world, frame, pattern, color);

    private void Withdraw(WorldSpellBrush world, in SpellFrame frame, InkPattern draw, Pigment dye)
    {
        var pose = Surface(frame, 1, world.Seed, world.Cast.ReadPulse(frame.Seed));
        world.After(draw, pose, dye, tail, pose.Scale + .45f);
    }
}

/// <summary>沿轴飞行的法体共同处理起手、影子和真实接触。分裂后每片独立读自己的当前体积。</summary>
internal abstract class InkProjectile(InkPattern pattern, SpellSkin skin) : SpellShape, IInkBody, ISpellShadowArt
{
    /// <summary>从实际施放出口聚起，飞行前不预画一整条轨迹。</summary>
    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world)
            world.Paint(InkPatterns.Gather, new(InkPose.Project(frame.Position), frame.Forward, frame.Side,
                frame.Age, frame.Progress, frame.DetailScale, world.Seed + frame.Seed), skin.Color);
    }

    /// <summary>从长短半轴取样。锥体由尖端向后延展，棱片以中心为原点。</summary>
    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is not WorldSpellBrush world) return;
        var volume = Measure(frame);
        Vector2 x = volume.Forward * volume.Half.y, y = frame.Side * volume.Half.x;
        Vector2 at = InkPose.Project(volume.Centre);
        var pose = new InkPose(at, x, y, frame.Age, 1, frame.DetailScale, world.Seed + frame.Seed);
        if (!world.Paint(pattern, pose, skin.Color)) return;
        world.Paint(skin.Texture, pose, skin.Color, decoration: true);
        if (Config.shadows_active)
            world.Shade.Shadow(volume.Centre, volume.Half.y, volume.Half.x, .68f, volume.Forward);
    }

    /// <summary>破开和消散按实际事件区分，落空不播放命中闪光。</summary>
    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if (brush is not WorldSpellBrush world ||
            result.Kind is not (SpellEventKind.Split or SpellEventKind.Arrived or SpellEventKind.Ground)) return;
        var pose = new InkPose(InkPose.Project(result.Point), result.DirectionOr(frame.Forward), frame.Side,
            0, 0, Mathf.Clamp(Measure(frame).Half.y, .4f, 1.25f), world.Seed + frame.Seed);
        world.After(skin.Scatter, pose, skin.Color, .26f);
    }
}
