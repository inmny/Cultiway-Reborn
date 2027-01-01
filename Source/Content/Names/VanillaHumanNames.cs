using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Cultiway.Content.Names;

/// <summary>只为原版人类补充默认音译名。加载器关闭可选依赖编译时，仍可向已经运行的中文名登记。</summary>
internal static class VanillaHumanNames
{
    // 名册中尚未入场的居民没有实体。启动时从相同的音译词库组合完整姓名，各文化共用。
    internal static string[] Male { get; private set; }
    internal static string[] Female { get; private set; }

    /// <summary>所有模组完成初始化后登记一次，不处理已经拥有名字的对象。</summary>
    /// <param name="folder">修仙模组目录。</param>
    internal static void Register(string folder)
    {
        const string ns = "Chinese_Name.Naming.";
        var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
            string.Equals(a.GetName().Name, "CHINESENAME", StringComparison.OrdinalIgnoreCase));
        if (assembly == null) return;
        try
        {
            var api = assembly.GetType(ns + "NamingApi", true);
            var service = api.GetProperty("Current").GetValue(null);
            var pack = assembly.GetType(ns + "NamingPack", true);
            var read = assembly.GetType(ns + "NamingJson", true).GetMethod("Read", new[] { typeof(string) });
            string json = File.ReadAllText(Path.Combine(folder, "Content", "Naming", "vanilla-human.naming.json"));
            object names = read.MakeGenericMethod(pack).Invoke(null, new object[] { json });
            service.GetType().GetMethod("RegisterDefaultPack", new[] { pack }).Invoke(service, new[] { names });
            try
            {
                var classic = service.GetType().GetMethod("GetPackage", new[] { typeof(string) })
                    .Invoke(service, new object[] { "chinesename:classic" });
                BuildResidentNames(pack, classic, names);
            }
            catch (Exception error)
            {
                ModClass.LogWarningConcurrent("人口名册未取得音译词库，沿用原版取名。" + error.GetBaseException().Message);
            }
        }
        catch (Exception error)
        {
            ModClass.LogWarningConcurrent("原版人类音译名接入失败，沿用已有命名规则。" + error.GetBaseException().Message);
        }
    }

    private static void BuildResidentNames(Type pack, object classic, object names)
    {
        // 一次性读取，避免每种文化建名册时反复调用上千次取名接口。
        var pools = pack.GetProperty("Pools");
        var words = (IEnumerable)pack.GetProperty("Words").GetValue(classic);
        var translated = new Dictionary<string, string>();
        foreach (var word in words)
        {
            var type = word.GetType();
            string id = (string)type.GetProperty("Id").GetValue(word);
            if (id.StartsWith("chinesename:western-", StringComparison.Ordinal) &&
                type.GetProperty("Chinese").GetValue(word) is string text && !string.IsNullOrWhiteSpace(text))
                translated[id] = text;
        }

        string[] Pool(object source, string id)
        {
            var table = (Dictionary<string, Dictionary<string, double>>)pools.GetValue(source);
            return table[id].Keys.Where(translated.ContainsKey).Select(key => translated[key])
                .Distinct().OrderBy(text => text, StringComparer.Ordinal).ToArray();
        }
        var surnames = Pool(classic, "chinesename:western-surname");
        string[] Combine(string id) => Pool(names, id)
            .SelectMany(given => surnames.Select(surname => given + "·" + surname)).ToArray();
        var male = Combine("cultiway:human-male");
        var female = Combine("cultiway:human-female");
        if (male.Length == 0 || female.Length == 0) throw new InvalidDataException("缺少音译名或姓氏。");
        Male = male;
        Female = female;
    }
}
