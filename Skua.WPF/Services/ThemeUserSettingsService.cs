using CommunityToolkit.Mvvm.ComponentModel;
using MaterialDesignColors;
using MaterialDesignThemes.Wpf;
using Skua.Core.Interfaces;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Windows.Media;

namespace Skua.WPF.Services;

public class ThemeUserSettingsService : ObservableObject
{
    private const string ArtixForgePreset = "Artix Forge,Dark,#FFD9A74A,#FFC93338,#FF120F0A,#FFFAF7F2,true,4.5,Medium,All";
    private const string BattleOnCrimsonPreset = "BattleOn Crimson,Dark,#FFC93338,#FFD9A74A,#FFFAF7F2,#FF120F0A,true,4.5,Medium,All";

    public ThemeUserSettingsService(ISettingsService settings)
    {
        _settings = settings;
        _paletteHelper = new();

        List<ThemeItem> defaultThemes = GetThemes(_settings.Get<StringCollection>("DefaultThemes"));
        ThemeItem artixForge = ThemeItem.FromString(ArtixForgePreset);
        if (!defaultThemes.Any(t => t.Name == artixForge.Name))
            defaultThemes.Insert(0, artixForge);
        ThemeItem battleOnCrimson = ThemeItem.FromString(BattleOnCrimsonPreset);
        if (!defaultThemes.Any(t => t.Name == battleOnCrimson.Name))
            defaultThemes.Insert(1, battleOnCrimson);
        DefaultThemes = defaultThemes.ToArray();

        UserThemes = GetThemes(_settings.Get<StringCollection>("UserThemes"));
        string? rawCurrent = _settings.Get<string>("CurrentTheme");
        ThemeItem current = ThemeItem.FromString(rawCurrent);
        if (current.Name is "Null" or "Error" || (current.Name == "Skua" && current.PrimaryColor == Color.FromRgb(0x60, 0x7D, 0x8B)))
        {
            CurrentTheme = artixForge;
            SaveCurrentTheme();
        }
        else
        {
            CurrentTheme = current;
        }
        SetTheme(CurrentTheme);
    }

    private readonly PaletteHelper _paletteHelper;
    private readonly ISettingsService _settings;

    public ThemeItem[] DefaultThemes { get; }
    public List<ThemeItem> UserThemes { get; set; }
    public ThemeItem CurrentTheme { get; set; }

    public List<ThemeItem> GetThemes(StringCollection? themeStrings)
    {
        if (themeStrings is null)
            return new();
        List<ThemeItem> themes = new();
        foreach (string? themeString in themeStrings)
            themes.Add(ThemeItem.FromString(themeString));

        return themes;
    }

    public void SetTheme(object? theme)
    {
        if (theme is not ThemeItem themeItem)
            return;

        SetTheme(themeItem);
        SaveCurrentTheme();
    }

    public void SetTheme(ThemeItem themeItem)
    {
        ITheme theme = _paletteHelper.GetTheme();

        theme.SetPrimaryColor(themeItem.PrimaryColor);
        theme.SetSecondaryColor(themeItem.SecondaryColor);

        theme.PrimaryLight = new ColorPair(theme.PrimaryLight.Color, themeItem.PrimaryForegroundColor);
        theme.PrimaryMid = new ColorPair(theme.PrimaryMid.Color, themeItem.PrimaryForegroundColor);
        theme.PrimaryDark = new ColorPair(theme.PrimaryDark.Color, themeItem.PrimaryForegroundColor);

        theme.SecondaryLight = new ColorPair(theme.SecondaryLight.Color, themeItem.SecondaryForegroundColor);
        theme.SecondaryMid = new ColorPair(theme.SecondaryMid.Color, themeItem.SecondaryForegroundColor);
        theme.SecondaryDark = new ColorPair(theme.SecondaryDark.Color, themeItem.SecondaryForegroundColor);

        if (theme is Theme internalTheme)
            internalTheme.ColorAdjustment = themeItem.UseColorAdjustment ? themeItem.ColorAdjustment : null;

        theme.SetBaseTheme(themeItem.BaseTheme);

        if (themeItem.BaseTheme is MaterialDesignDarkTheme)
        {
            theme.Background = Color.FromRgb(0x0B, 0x0D, 0x12);
            theme.Paper = Color.FromRgb(0x11, 0x14, 0x1C);
            theme.CardBackground = Color.FromRgb(0x16, 0x1A, 0x24);
            theme.ToolBarBackground = Color.FromRgb(0x11, 0x14, 0x1C);
            theme.Body = Color.FromRgb(0xF3, 0xEF, 0xE6);
            theme.BodyLight = Color.FromRgb(0xA6, 0xAC, 0xBA);
            theme.Divider = Color.FromRgb(0x25, 0x2A, 0x38);
            theme.TextFieldBoxBackground = Color.FromRgb(0x16, 0x1A, 0x24);
            theme.TextFieldBoxHoverBackground = Color.FromRgb(0x1E, 0x24, 0x34);
            theme.TextFieldBoxDisabledBackground = Color.FromRgb(0x12, 0x15, 0x1D);
            theme.FlatButtonClick = Color.FromArgb(0x28, 0xD9, 0xA7, 0x4A);
            theme.FlatButtonRipple = Color.FromArgb(0x40, 0xD9, 0xA7, 0x4A);
            theme.ChipBackground = Color.FromRgb(0x1C, 0x21, 0x2E);
            theme.ToolTipBackground = Color.FromRgb(0x14, 0x18, 0x22);
            theme.Selection = Color.FromArgb(0x44, 0xD9, 0xA7, 0x4A);
        }

        _paletteHelper.SetTheme(theme);
        if (themeItem.BaseTheme is MaterialDesignDarkTheme && System.Windows.Application.Current?.Resources is { } res)
        {
            res["MaterialDesignSnackbarBackground"] = new SolidColorBrush(Color.FromRgb(0x16, 0x1A, 0x24));
            res["MaterialDesignSnackbarMouseOver"] = new SolidColorBrush(Color.FromRgb(0x1E, 0x24, 0x34));
            res["MaterialDesignSnackbarRipple"] = new SolidColorBrush(Color.FromArgb(0x40, 0xD9, 0xA7, 0x4A));
        }
        CurrentTheme = themeItem;
    }

    public void SaveTheme(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return;
        if (_paletteHelper.GetTheme() is not Theme theme)
            return;

        ThemeItem themeItem = new()
        {
            Name = name,
            BaseTheme = theme.GetBaseTheme().GetBaseTheme(),
            PrimaryColor = theme.PrimaryMid.Color,
            SecondaryColor = theme.SecondaryMid.Color,
            PrimaryForegroundColor = theme.PrimaryMid.GetForegroundColor(),
            SecondaryForegroundColor = theme.SecondaryMid.GetForegroundColor(),
            UseColorAdjustment = theme.ColorAdjustment is not null,
            ColorAdjustment = theme.ColorAdjustment
        };

        SaveTheme(themeItem);
    }

    public void SaveTheme(ThemeItem themeItem)
    {
        CurrentTheme = themeItem;
        SaveCurrentTheme();

        if (!UserThemes.Contains(themeItem))
            UserThemes.Add(themeItem);
        else
        {
            int index = UserThemes.IndexOf(themeItem);
            UserThemes[index] = themeItem;
        }

        SaveUserTheme();
        OnPropertyChanged(nameof(UserThemes));
        OnPropertyChanged(nameof(CurrentTheme));
    }

    public void RemoveTheme(object? theme)
    {
        if (theme is not ThemeItem themeItem)
            return;

        RemoveTheme(themeItem);
    }

    public void RemoveTheme(ThemeItem themeItem)
    {
        if (CurrentTheme == themeItem)
        {
            CurrentTheme = DefaultThemes[0];
            SetTheme(CurrentTheme);
            SaveCurrentTheme();
            OnPropertyChanged(nameof(CurrentTheme));
        }
        UserThemes.Remove(themeItem);
        SaveUserTheme();
        OnPropertyChanged(nameof(UserThemes));
    }

    private void SaveUserTheme()
    {
        StringCollection userThemes = new();
        userThemes.AddRange(UserThemes.Select(t => t.ConvertToString()).ToArray());
        _settings.Set("UserThemes", userThemes);
    }

    private void SaveCurrentTheme()
    {
        _settings.Set("CurrentTheme", CurrentTheme.ConvertToString());
    }
}