using Cultiway.Core.Persistence;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Skills;

/// <summary>占用改为自动推导后，旧资料缺省仍保留原来的全身限制。</summary>
internal static class LegacyMovementSaveMigrations
{
    /// <summary>只补旧缺省，不修改作者明确写入的部位和姿态。</summary>
    /// <param name="definition">旧完整构造或固定输入中的构造快照。</param>
    internal static void Preserve(JObject definition)
    {
        if (definition?["Body"] is JObject body && body["Occupancy"] == null) body["Occupancy"] = 5;
    }
}

/// <summary>正式世界构造改用实际部位推导，旧声明继续作为额外预留。</summary>
internal sealed class ConstructionsV9ToV10 : ISaveMigration
{
    /// <summary>已有阶段但尚未自动推导部位的正式格式。</summary>
    public int FromVersion => 9;
    /// <summary>转换旧缺省，运行只使用当前编译和控制入口。</summary>
    /// <param name="data">保存层提供的独立旧资料。</param>
    public JObject Apply(JObject data)
    {
        if (data["Definitions"] is JArray definitions)
            foreach (JObject definition in definitions.Children<JObject>()) LegacyMovementSaveMigrations.Preserve(definition);
        return data;
    }
}

/// <summary>旧创法请求的来源及模型身体快照保留原占用，不改变其随机输入。</summary>
internal sealed class CreationV6ToV7 : ISaveMigration
{
    /// <summary>已有内部阶段创作的请求格式。</summary>
    public int FromVersion => 6;
    /// <summary>补齐旧身体缺省，原种子、规则号和队列状态保持原意。</summary>
    /// <param name="data">保存层提供的旧请求副本。</param>
    public JObject Apply(JObject data)
    {
        LegacyMovementSaveMigrations.Preserve(data["Source"] as JObject);
        if (data["Resources"] is JObject resources && resources["Bodies"] is JArray bodies)
            foreach (JObject body in bodies.Children<JObject>()) LegacyMovementSaveMigrations.Preserve(body);
        return data;
    }
}

/// <summary>正式世界仅保留旧声明是否要求停步。</summary>
internal sealed class ConstructionsV16ToV17 : ISaveMigration
{
    public int FromVersion => 16;

    public JObject Apply(JObject data)
    {
        if (data["Definitions"] is JArray definitions)
            foreach (JObject definition in definitions.Children<JObject>()) Convert(definition);
        return data;
    }

    /// <summary>从旧部位标记读取全身停步位，并删除这组标记。</summary>
    internal static void Convert(JObject definition)
    {
        if (definition?["Body"] is not JObject body || body["Occupancy"] is not JValue value) return;
        if (value.Type == JTokenType.Integer && (value.Value<int>() & 4) != 0) body["StopMovement"] = true;
        body.Remove("Occupancy");
    }
}

/// <summary>已受理的创法输入一起移除旧分部位预留。</summary>
internal sealed class CreationV37ToV38 : ISaveMigration
{
    public int FromVersion => 37;

    public JObject Apply(JObject data)
    {
        ConstructionsV16ToV17.Convert(data["Source"] as JObject);
        if (data["Resources"] is not JObject resources) return data;
        if (resources["Bodies"] is JArray bodies)
            foreach (JObject definition in bodies.Children<JObject>()) ConstructionsV16ToV17.Convert(definition);
        ConstructionsV16ToV17.Convert(resources["MartialBody"] as JObject);
        return data;
    }
}

/// <summary>旧的等待请求仍使用原本的构造资料。</summary>
internal sealed class CreationV38ToV39 : ISaveMigration
{
    public int FromVersion => 38;
    public JObject Apply(JObject data) => data;
}
