using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Cultiway.UI;

public static class CharacterPanelExtensions
{
    private const string HostName = "CultiwayCharacterPanelExtensionsHost";
    private static readonly List<CharacterPanelRegistration> Registrations = new();
    private static CharacterPanelExtensionHost _host;

    /// <summary>由玩法层提供当前境界与可消耗护盾，界面只负责显示。</summary>
    internal static Func<Actor, string> Realm;
    internal static Func<Actor, float> Shield;

    internal static IReadOnlyList<CharacterPanelRegistration> RegisteredEntries => Registrations;

    public static void RegisterIconValue(string id, Func<Actor, bool> visible,
        Func<Actor, CharacterPanelIconValueState> read)
    {
        Register(CharacterPanelRegistration.IconValue(id, visible, read));
    }

    public static void RegisterIconValue(string id, Func<Actor, CharacterPanelIconValueState> read)
    {
        RegisterIconValue(id, null, read);
    }

    public static void RegisterProgressBar(string id, Func<Actor, bool> visible,
        Func<Actor, CharacterPanelProgressBarState> read)
    {
        Register(CharacterPanelRegistration.ProgressBar(id, visible, read));
    }

    public static void RegisterProgressBar(string id, Func<Actor, CharacterPanelProgressBarState> read)
    {
        RegisterProgressBar(id, null, read);
    }

    private static void Register(CharacterPanelRegistration registration)
    {
        var index = Registrations.FindIndex(x => x.Id == registration.Id);
        if (index >= 0)
        {
            Registrations[index] = registration;
        }
        else
        {
            Registrations.Add(registration);
        }

        EnsureHost();
    }

    private static void EnsureHost()
    {
        if (_host != null) return;

        foreach (var host in Resources.FindObjectsOfTypeAll<CharacterPanelExtensionHost>())
        {
            if (host == null) continue;
            _host = host;
            return;
        }

        var obj = new GameObject(HostName, typeof(CharacterPanelExtensionHost));
        Object.DontDestroyOnLoad(obj);
        _host = obj.GetComponent<CharacterPanelExtensionHost>();
    }
}

public readonly struct CharacterPanelIconValueState
{
    public readonly string Text;
    public readonly string IconPath;
    public readonly string TooltipTitle;
    public readonly string TooltipDescription;
    public readonly string TooltipDetail;
    public readonly Color? TextColor;

    public CharacterPanelIconValueState(string text, string iconPath, string tooltipTitle,
        string tooltipDescription = "", string tooltipDetail = "", Color? textColor = null)
    {
        Text = text ?? string.Empty;
        IconPath = iconPath ?? string.Empty;
        TooltipTitle = tooltipTitle ?? string.Empty;
        TooltipDescription = tooltipDescription ?? string.Empty;
        TooltipDetail = tooltipDetail ?? string.Empty;
        TextColor = textColor;
    }
}

public readonly struct CharacterPanelProgressBarState
{
    public readonly float Value;
    public readonly float Max;
    public readonly string IconPath;
    public readonly string TooltipTitle;
    public readonly string TooltipDescription;
    public readonly string TooltipDetail;
    public readonly Color? FillColor;

    public CharacterPanelProgressBarState(float value, float max, string iconPath, string tooltipTitle,
        string tooltipDescription = "", string tooltipDetail = "", Color? fillColor = null)
    {
        Value = value;
        Max = max;
        IconPath = iconPath ?? string.Empty;
        TooltipTitle = tooltipTitle ?? string.Empty;
        TooltipDescription = tooltipDescription ?? string.Empty;
        TooltipDetail = tooltipDetail ?? string.Empty;
        FillColor = fillColor;
    }
}

internal readonly struct CharacterPanelRegistration
{
    private readonly Func<Actor, bool> _visible;
    private readonly Func<Actor, CharacterPanelIconValueState> _readIconValue;
    private readonly Func<Actor, CharacterPanelProgressBarState> _readProgressBar;

    public string Id { get; }
    public CharacterPanelEntryKind Kind { get; }

    private CharacterPanelRegistration(string id, CharacterPanelEntryKind kind, Func<Actor, bool> visible,
        Func<Actor, CharacterPanelIconValueState> readIconValue,
        Func<Actor, CharacterPanelProgressBarState> readProgressBar)
    {
        if (string.IsNullOrEmpty(id)) throw new ArgumentException("Character panel entry id is empty", nameof(id));

        Id = id;
        Kind = kind;
        _visible = visible;
        _readIconValue = readIconValue;
        _readProgressBar = readProgressBar;
    }

    public static CharacterPanelRegistration IconValue(string id, Func<Actor, bool> visible,
        Func<Actor, CharacterPanelIconValueState> read)
    {
        if (read == null) throw new ArgumentNullException(nameof(read));
        return new CharacterPanelRegistration(id, CharacterPanelEntryKind.IconValue, visible, read, null);
    }

    public static CharacterPanelRegistration ProgressBar(string id, Func<Actor, bool> visible,
        Func<Actor, CharacterPanelProgressBarState> read)
    {
        if (read == null) throw new ArgumentNullException(nameof(read));
        return new CharacterPanelRegistration(id, CharacterPanelEntryKind.ProgressBar, visible, null, read);
    }

    public bool IsVisible(Actor actor)
    {
        return _visible?.Invoke(actor) ?? true;
    }

    public CharacterPanelIconValueState ReadIconValue(Actor actor)
    {
        return _readIconValue(actor);
    }

    public CharacterPanelProgressBarState ReadProgressBar(Actor actor)
    {
        return _readProgressBar(actor);
    }
}

internal enum CharacterPanelEntryKind
{
    IconValue,
    ProgressBar
}
