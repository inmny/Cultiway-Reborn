using System;
using Cultiway.Const;
using Cultiway.Core;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Components;

/// <summary>一种修炼方式已经积累的标准化有效修炼量。</summary>
public struct CultivationMethodPracticeEntry
{
    /// <summary>对应的 <see cref="Libraries.CultivateMethodAsset"/> 标识。</summary>
    public string method_id;

    /// <summary>折算后的有效修炼月数；一表示一标准月的有效修炼。</summary>
    public float effective_months;
}

/// <summary>
/// 保存角色按修炼方式归集的实践量，以及实践过程实际接触的八维元素组成。
/// 语义不在此处固化，而是在读取时通过修炼方式资产解析。
/// </summary>
public struct CultivationPracticeState : IComponent
{
    /// <summary>各修炼方式的累计有效修炼月数。</summary>
    public CultivationMethodPracticeEntry[] methods;

    /// <summary>随个人实修保存，只有真正应过一拍的人才占用。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public RhythmStudy rhythm;

    /// <summary>亲历与猜想分开保存，不为无关居民分配笔记。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public InquiryNotes inquiry;

    /// <summary>仅在实际运笔后分配。实物不随人物退场而消失。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public BrushStudy brush;
    /// <summary>另一门书画保留自己的落笔与已用笔势。单修者沿用原有记录。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling=Newtonsoft.Json.NullValueHandling.Ignore)]
    public System.Collections.Generic.Dictionary<string, BrushStudy> OtherBrushes;

    /// <summary>首次有实收时才分配。功课按所习技艺分别保留。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public System.Collections.Generic.Dictionary<string,ArtStudy> Arts;
    /// <summary>病人仅保留当前待回访的药案，诊者离开也不撤销正在生效的药力。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public Crafting.Treatment Visit;

    /// <summary>一个人只持有一份待验批语，转修和换界不重置已经付出的代价。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public Augury Omen;
    /// <summary>主顾一次只委托一批材料。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public Crafting.TradeClaim Claim;

    /// <summary>按有效修炼月数加权累积、尚未归一化的八维元素暴露。</summary>
    public ElementComposition element_exposure;

    /// <summary>参与元素暴露累计的有效修炼月数总和。</summary>
    public float element_exposure_weight;

    /// <summary>把一次已经换算为标准月的实践结算归入对应修炼方式。</summary>
    public void Record(
        string methodId,
        float effectiveMonths,
        ElementComposition? exposure = null)
    {
        if (string.IsNullOrEmpty(methodId) || effectiveMonths <= 0f) return;

        bool found = false;
        if (methods != null)
        {
            for (var i = 0; i < methods.Length; i++)
            {
                if (!string.Equals(methods[i].method_id, methodId, StringComparison.Ordinal)) continue;
                methods[i].effective_months += effectiveMonths;
                found = true;
                break;
            }
        }

        if (!found)
        {
            int previousLength = methods?.Length ?? 0;
            Array.Resize(ref methods, previousLength + 1);
            methods[previousLength] = new CultivationMethodPracticeEntry
            {
                method_id = methodId,
                effective_months = effectiveMonths
            };
        }

        if (!exposure.HasValue) return;
        ElementComposition composition = exposure.Value;
        float total = 0f;
        for (var i = 0; i < ElementIndex.Count; i++) total += Mathf.Max(0f, composition[i]);
        if (total <= 0.0001f) return;

        for (var i = 0; i < ElementIndex.Count; i++)
            element_exposure[i] += Mathf.Max(0f, composition[i]) / total * effectiveMonths;
        element_exposure_weight += effectiveMonths;
    }

    /// <summary>尝试把累计元素暴露解析成归一化的八维组成。</summary>
    public readonly bool TryResolveElementExposure(out ElementComposition composition)
    {
        composition = default;
        if (element_exposure_weight <= 0.0001f) return false;

        for (var i = 0; i < ElementIndex.Count; i++)
            composition[i] = Mathf.Max(0f, element_exposure[i]) / element_exposure_weight;
        composition.Normalize();
        return true;
    }

    /// <summary>复制内部数组，避免角色传承或克隆后共享同一份实践条目。</summary>
    public readonly CultivationPracticeState DeepClone()
    {
        var clone = this;
        clone.rhythm = rhythm?.Copy();
        clone.inquiry = inquiry?.Copy();
        clone.brush = brush?.Copy();
        if(OtherBrushes!=null)
        {
            clone.OtherBrushes=new();
            foreach(var note in OtherBrushes)clone.OtherBrushes.Add(note.Key,note.Value.Copy());
        }
        clone.Visit=Visit?.Copy();
        clone.Omen=Omen?.Copy();
        clone.Claim = Claim?.Copy();
        if(Arts!=null)
        {
            clone.Arts=new();
            foreach(var pair in Arts)clone.Arts.Add(pair.Key,pair.Value.Copy());
        }
        clone.methods = methods == null
            ? null
            : (CultivationMethodPracticeEntry[])methods.Clone();
        return clone;
    }
}
