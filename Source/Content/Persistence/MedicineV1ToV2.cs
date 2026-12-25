using Cultiway.Content.Crafting;
using Cultiway.Core.Persistence;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Persistence;

/// <summary>首剂已经实收，只转换尚未释放的部分。旧药力已经扣过耐受。</summary>
internal sealed class MedicineV1ToV2 : ISaveMigration
{
    public int FromVersion => 1;

    /// <summary>从下一剂开始排程，保留原药渣和史册因果。</summary>
    public JObject Apply(JObject data)
    {
        var value = (JObject)data["Value"];
        int n = (int)value["Portions"];
        if (n is not (1 or 2)) throw new System.IO.InvalidDataException("旧疗程段数无效");
        var parts = DosePlan.Recovery((float)value["Remaining"], (MedicineKind)(int)value["Kind"], n, (bool?)value["Purify"] ?? false);
        value["Since"] = value["NextAt"];
        value["Parts"] = JArray.FromObject(parts);
        value["Progress"] = JArray.FromObject(new DoseProgress[parts.Length]);
        return data;
    }
}
