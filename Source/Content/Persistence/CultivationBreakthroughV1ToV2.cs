using System.IO;
using Cultiway.Core.Persistence;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Persistence;

/// <summary>旧存档的一场仙道演出并入现在共用的演出列表。</summary>
internal sealed class CultivationBreakthroughV1ToV2 : ISaveMigration
{
    /// <summary>只保存仙道突破的旧版本。</summary>
    public int FromVersion => 1;

    /// <summary>保留原本正在播放的境界、剩余时间和种子。</summary>
    /// <param name="data">对应存档部分的原始字段。</param>
    public JObject Apply(JObject data)
    {
        if (data["Value"] is not JObject old) throw new InvalidDataException("缺少原有突破演出");
        data["Value"] = new JObject
        {
            ["Cues"] = new JArray(new JObject
            {
                ["SystemId"] = nameof(Cultisyses.Xian),
                ["Level"] = old.Value<int>("visual_level"),
                ["Remaining"] = old.Value<float>("visual_timer"),
                ["Seed"] = old.Value<int>("rng_seed")
            })
        };
        return data;
    }
}
