using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>实物在手、正在相合、已经掌握、正位与合相。只读归属，不授予能力。</summary>
internal enum SealStage : byte { None, Held, Binding, Bound, Throne, Paired }

/// <summary>一拍冻结的显化进度。地图和人物志都只需这几个数，画稿不访问人物。</summary>
internal readonly struct AspectState(int step, int growth, SealStage seal, int joined, int rite, bool crowned, bool veiled, bool relicOnly)
{
    /// <summary>由初现到完整的十级进度。</summary>
    internal readonly byte Step = (byte)step;
    /// <summary>本阶完成百分比。</summary>
    internal readonly byte Growth = (byte)growth;
    /// <summary>持有与掌握分开。</summary>
    internal readonly SealStage Seal = seal;
    /// <summary>与所持之物相合的百分比。</summary>
    internal readonly byte Joined = (byte)joined;
    /// <summary>仪式进度。负一表示尚未开始。</summary>
    internal readonly sbyte Rite = (sbyte)rite;
    /// <summary>同阶中已有加冕资格。</summary>
    internal readonly bool Crowned = crowned;
    /// <summary>隐匿时收敛形体。</summary>
    internal readonly bool Veiled = veiled;
    /// <summary>只有实物，没有由低阶到高阶的真身。</summary>
    internal readonly bool RelicOnly = relicOnly;
}

/// <summary>在已有常驻画层上登记不占修炼栏的外来身份。远景保留标志，近景以身体和持物合绘。</summary>
internal sealed class AspectStyle
{
    /// <summary>同一来历的视觉编号。</summary>
    internal readonly string Id;
    /// <summary>承托和远景标志。</summary>
    internal readonly CultivationVisualProfile Profile;
    /// <summary>近景材质。</summary>
    internal readonly Pigment Color;
    /// <summary>近景结构及其动作。</summary>
    internal readonly InkPattern Body;
    /// <summary>随身实物的独立笔画，也可交给另一主形佩持。</summary>
    internal readonly InkPattern Sign;

    /// <summary>只登记一次。每种画笔只接收冻结的数值。</summary>
    internal AspectStyle(string id, PixelImage symbol, Pigment ink, InkPattern body, InkPattern sign)
    {
        Id = id;
        Color = ink;
        Body = body;
        Sign = sign;
        ColorUtility.TryParseHtmlString(ink.Mid, out var primary);
        ColorUtility.TryParseHtmlString(ink.Lit, out var light);
        Profile = new CultivationVisualProfile(CultivationVisualProfile.Form.Neutral, symbol, primary, light);
    }
}

/// <summary>只保留当前画稿和已经确认的另一件实物，不引用世界资料。</summary>
internal readonly struct AspectView(AspectStyle style, AspectState state, AspectStyle partner = null)
{
    /// <summary>当前形体。</summary>
    internal readonly AspectStyle Style = style;
    /// <summary>进度与资格。</summary>
    internal readonly AspectState State = state;
    /// <summary>真正合相时才出现的第二种标志。</summary>
    internal readonly AspectStyle Partner = partner;
}
