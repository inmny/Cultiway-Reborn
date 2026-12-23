using System.Globalization;
using Cultiway.Content.UI.KingdomPolicies;
using Cultiway.Core;
using Cultiway.UI;
using NeoModLoader.api;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.Atlas;

/// <summary>世界日长独立于国策，世界工具栏可在尚无国家时调整。</summary>
public sealed class WindowDayLength : AbstractWideWindow<WindowDayLength>
{
    public const string Id = "Cultiway.UI.DayLength";
    private InputField seconds;
    private Text label, hint;
    private Tab save;
    protected override void Init()
    {
        UiMapSheet.Management(UiWindowContext.Bind(BackgroundTransform), style: UiPresentations.Magic);
        CivicArt.Picture(BackgroundTransform, 22, 23, 276, 83, 9);
        label = Label(BackgroundTransform, "Length", 22, 111, 155, 26, 11, Style.Gold);
        seconds = UiElements.CreateInput(BackgroundTransform, "Seconds", "", "6", 112, 25);
        seconds.contentType = InputField.ContentType.DecimalNumber;
        seconds.characterLimit = 12;
        Place((RectTransform)seconds.transform, 186, 111, 112, 25);
        hint = Label(BackgroundTransform, "Hint", 22, 140, 276, 48, 9, Style.Ivory);
        save = new Tab(BackgroundTransform, "Apply", 103, 192, 114, 25, null, Apply);
    }
    public override void OnNormalEnable()
    {
        seconds.SetTextWithoutNotify(WorldCalendar.DaySeconds.ToString("0.###", CultureInfo.InvariantCulture));
        label.text = WindowKingdomPolicies.T("DayLength");
        hint.text = WindowKingdomPolicies.T("DayHint");
        save.Text.text = WindowKingdomPolicies.T("Apply");
        save.Select(true);
    }
    private void Apply()
    {
        if (float.TryParse(seconds.text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) &&
            WorldCalendar.SetDaySeconds(value)) GetComponent<ScrollWindow>().clickHide();
        else hint.text = WindowKingdomPolicies.T("InvalidDayLength");
    }
}
