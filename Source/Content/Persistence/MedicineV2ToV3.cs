using Cultiway.Core.Persistence;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Persistence;

/// <summary>第二版仅有一丸，把原来的计时、实收和未放份额原样放入个人列表。</summary>
internal sealed class MedicineV2ToV3 : ISaveMigration
{
    public int FromVersion => 2;
    public JObject Apply(JObject data)
    {
        var old = (JObject)data["Value"];
        old["WorkedAt"] = (double)old["Since"] - 1;
        data["Value"] = new JObject
        {
            ["Portions"] = old["Portions"], ["NextAt"] = old["NextAt"], ["Tracks"] = new JArray(old)
        };
        return data;
    }
}
