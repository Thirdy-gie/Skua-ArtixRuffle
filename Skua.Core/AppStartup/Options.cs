using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Skua.Core.Interfaces;
using Skua.Core.Messaging;
using Skua.Core.Scripts;
using Skua.Core.Utils;
using Skua.Core.ViewModels;
using System.Reflection;

namespace Skua.Core.AppStartup;

internal class Options
{
    private sealed record OptionMeta(string Category, int Order, string? Label, string Description, string? Suffix = null);

    private static readonly Dictionary<string, OptionMeta> GameOptionMetadata = new(StringComparer.Ordinal)
    {
        // 1. Combat & Movement
        [nameof(IScriptOption.InfiniteRange)] = new("Combat & Movement", 1, "Infinite Range", "Attack targets and cast skills from anywhere in the current room."),
        [nameof(IScriptOption.Magnetise)] = new("Combat & Movement", 1, "Magnetise", "Pull nearby monsters toward your character."),
        [nameof(IScriptOption.AggroMonsters)] = new("Combat & Movement", 1, "Aggro Monsters", "Automatically aggro monsters in your current cell."),
        [nameof(IScriptOption.AggroAllMonsters)] = new("Combat & Movement", 1, "Aggro All Monsters", "Automatically aggro monsters across every cell in the map."),
        [nameof(IScriptOption.AttackWithoutTarget)] = new("Combat & Movement", 1, "Attack Without Target", "Allow firing skills even when no target is selected."),
        [nameof(IScriptOption.DisableCollisions)] = new("Combat & Movement", 1, "Disable Collisions", "Walk freely through map walls and terrain collisions."),
        [nameof(IScriptOption.WalkSpeed)] = new("Combat & Movement", 1, "Walk Speed", "Character movement speed inside the map (default: 8).", "spd"),

        // 2. Visuals & Performance
        [nameof(IScriptOption.LagKiller)] = new("Visuals & Performance", 2, "Lag Killer", "Disable animations, VFX, SFX, players, and monsters. Synced with Engine Bar and F6."),
        [nameof(IScriptOption.ShowFPS)] = new("Visuals & Performance", 2, "Show FPS", "Display the in-game frame-rate overlay."),
        [nameof(IScriptOption.SetFPS)] = new("Visuals & Performance", 2, "Target FPS", "Target stage frame-rate for the game engine.", "FPS"),
        [nameof(IScriptOption.SkipCutscenes)] = new("Visuals & Performance", 2, "Skip Cutscenes", "Automatically skip story cutscenes while playing or farming."),
        [nameof(IScriptOption.DisableDeathAds)] = new("Visuals & Performance", 2, "Disable Death Ads", "Suppress the respawn promotion banner when defeated."),
        [nameof(IScriptOption.HidePlayers)] = new("Visuals & Performance", 2, "Hide Players", "Hide other players on screen while keeping your character and effects visible."),
        [nameof(IScriptOption.DisableFX)] = new("Visuals & Performance", 2, "Disable Skill FX", "Disable spell and attack visual effects only."),

        // 3. Drops & Farming
        [nameof(IScriptOption.AcceptACDrops)] = new("Drops & Farming", 3, "Accept AC Drops", "Automatically pick up AdventureCoin-tagged item drops."),
        [nameof(IScriptOption.AcceptAllDrops)] = new("Drops & Farming", 3, "Accept All Drops", "Automatically pick up all incoming item drops."),
        [nameof(IScriptOption.RejectAllDrops)] = new("Drops & Farming", 3, "Reject All Drops", "Automatically decline non-whitelisted item drops."),
        [nameof(IScriptOption.PrivateRooms)] = new("Drops & Farming", 3, "Private Rooms", "Join private numbered room instances instead of public rooms."),
        [nameof(IScriptOption.PrivateNumber)] = new("Drops & Farming", 3, "Private Number", "Preferred private room number (0 uses a random private number)."),

        // 4. Relogin & Timings
        [nameof(IScriptOption.AutoRelogin)] = new("Relogin & Timings", 4, "Auto Relogin", "Automatically reconnect to your chosen server if disconnected."),
        [nameof(IScriptOption.AutoReloginAny)] = new("Relogin & Timings", 4, "Relogin Any Server", "Fall back to any available server when your preferred server is full."),
        [nameof(IScriptOption.RetryRelogin)] = new("Relogin & Timings", 4, "Retry Relogin", "Keep retrying if a relogin attempt fails."),
        [nameof(IScriptOption.SafeRelogin)] = new("Relogin & Timings", 4, "Safe Relogin", "Wait briefly before reconnecting to avoid server rate limits."),
        [nameof(IScriptOption.SafeTimings)] = new("Relogin & Timings", 4, "Safe Timings", "Apply conservative action pacing during script execution."),
        [nameof(IScriptOption.RestPackets)] = new("Relogin & Timings", 4, "Rest Packets", "Use packet-based resting to recover HP and MP."),
        [nameof(IScriptOption.ActionDelay)] = new("Relogin & Timings", 4, "Action Delay", "Delay between standard bot actions.", "ms"),
        [nameof(IScriptOption.HuntDelay)] = new("Relogin & Timings", 4, "Hunt Delay", "Delay between cell hops when hunting monsters.", "ms"),
        [nameof(IScriptOption.HuntBuffer)] = new("Relogin & Timings", 4, "Hunt Buffer", "Extra cell buffer before switching hunt cells."),
        [nameof(IScriptOption.MaximumTries)] = new("Relogin & Timings", 4, "Maximum Tries", "Maximum retry count for general script operations."),
        [nameof(IScriptOption.JoinMapTries)] = new("Relogin & Timings", 4, "Join Map Tries", "Maximum retries when joining a map."),
        [nameof(IScriptOption.QuestAcceptAndCompleteTries)] = new("Relogin & Timings", 4, "Quest Tries", "Maximum retries for accepting or completing a quest."),
        [nameof(IScriptOption.ReloginTries)] = new("Relogin & Timings", 4, "Relogin Tries", "Maximum reconnection attempts after a disconnect."),
        [nameof(IScriptOption.ReloginTryDelay)] = new("Relogin & Timings", 4, "Relogin Delay", "Wait time between relogin attempts.", "ms"),
        [nameof(IScriptOption.LoadTimeout)] = new("Relogin & Timings", 4, "Load Timeout", "Timeout while waiting for map or data loads.", "ms"),
        [nameof(IScriptOption.LoginTimeout)] = new("Relogin & Timings", 4, "Login Timeout", "Timeout while waiting for server login.", "ms"),
    };

    // Unnecessary client-side vanity spoofs omitted from UI (C# IScriptOption properties stay 100% intact for scripts)
    private static readonly HashSet<string> HiddenGameOptionProperties = new(StringComparer.Ordinal)
    {
        nameof(IScriptOption.OptionDictionary),
        nameof(ObservableRecipient.IsActive),
        nameof(IScriptOption.GuildColor),
        nameof(IScriptOption.NameColor),
        nameof(IScriptOption.CustomName),
        nameof(IScriptOption.CustomGuild),
        nameof(IScriptOption.ReloginServer),
    };

    internal static GameOptionsViewModel CreateGameOptions(IServiceProvider s)
    {
        IScriptOption scriptOpt = s.GetService<IScriptOption>()!;

        List<DisplayOptionItemViewModelBase> options = new()
        {
            new CommandOptionItemViewModel<IRelayCommand>(
                "Reload Current Map",
                "Reloads your current map instance without relogging.",
                "3",
                new RelayCommand(Ioc.Default.GetRequiredService<IScriptMap>().Reload))
            {
                Category = "Visuals & Performance",
                CategoryOrder = 2
            }
        };

        foreach (PropertyInfo pi in scriptOpt.GetType().GetProperties())
        {
            if (HiddenGameOptionProperties.Contains(pi.Name))
                continue;
            // Set in CoreBots Options (Other > Bot Creators Only) instead.
            if (ScriptOption.IsCoreBotsOption(pi.Name))
                continue;

            GameOptionMetadata.TryGetValue(pi.Name, out OptionMeta? meta);
            string label = meta?.Label ?? s.GetRequiredService<IDecamelizer>().Decamelize(pi.Name, null);
            string description = meta?.Description ?? label;
            string category = meta?.Category ?? "Relogin & Timings";
            int order = meta?.Order ?? 4;

            if (pi.PropertyType == typeof(bool))
            {
                var item = CreateOptionItem<bool>(s, label, description, pi.Name, "1", new RelayCommand<bool>(b => pi.SetValue(scriptOpt, b)));
                item.Category = category;
                item.CategoryOrder = order;
                options.Add(item);
            }
            else if (pi.PropertyType == typeof(string))
            {
                var item = CreateOptionItem<string>(s, label, description, pi.Name, "2", new RelayCommand<string>(value => pi.SetValue(scriptOpt, value)));
                item.Category = category;
                item.CategoryOrder = order;
                options.Add(item);
            }
            else if (pi.PropertyType == typeof(int))
            {
                var item = CreateOptionItemWithSuffix<int>(s, label, description, pi.Name, "2", meta?.Suffix, new RelayCommand<string>(value =>
                {
                    if (!int.TryParse(value, out int result))
                        return;
                    pi.SetValue(scriptOpt, result);
                }));
                item.Category = category;
                item.CategoryOrder = order;
                options.Add(item);
            }
        }

        return new GameOptionsViewModel(options, s.GetService<IScriptServers>()!, scriptOpt);

        static BindingOptionItemViewModel<T, ScriptOption> CreateOptionItem<T>(IServiceProvider s, string label, string description, string binding, string tag, IRelayCommand command)
            => new(label, description, tag, binding, (ScriptOption)s.GetRequiredService<IScriptOption>(), command);

        static BindingOptionItemViewModel<T, ScriptOption> CreateOptionItemWithSuffix<T>(IServiceProvider s, string label, string description, string binding, string tag, string? suffixText, IRelayCommand command)
        {
            global::Skua.Core.ViewModels.BindingOptionItemViewModel<T, global::Skua.Core.Scripts.ScriptOption> item =
                new(label, description, tag, binding, (ScriptOption)s.GetRequiredService<IScriptOption>(), command)
                {
                    SuffixText = suffixText
                };
            return item;
        }
    }

    internal static ApplicationOptionsViewModel CreateAppOptions(IServiceProvider s)
    {
        List<DisplayOptionItemViewModelBase> appOptions = new()
        {
            new CommandOptionItemViewModel<bool>(
                "Show Username in Title",
                "Display your logged-in AQW username in the window title bar and tray tooltip.",
                "1_ShowUsernameInTitle",
                new RelayCommand<bool>(value => Ioc.Default.GetRequiredService<MainViewModel>().ShowUsernameInTitle = value),
                Ioc.Default.GetRequiredService<ISettingsService>().Get<bool>("ShowUsernameInTitle"))
            {
                Category = "Window & Display"
            },

            new CommandOptionItemViewModel<bool>(
                "Square Window Corners",
                "Use crisp square window edges instead of rounded corners (recommended on Windows 10).",
                "1_SquareWindowCorners",
                new RelayCommand<bool>(value =>
                {
                    Ioc.Default.GetRequiredService<ISettingsService>().Set("SquareWindowCorners", value);
                    WeakReferenceMessenger.Default.Send(new SquareWindowCornersMessage(value));
                }),
                Ioc.Default.GetRequiredService<ISettingsService>().Get<bool>("SquareWindowCorners"))
            {
                Category = "Window & Display"
            },

            new CommandOptionItemViewModel<int>(
                "* UI Animation Frame-rate",
                "Target frame-rate for desktop UI animations. Restart required to apply.",
                "2_ClientAnim",
                "FPS",
                new RelayCommand<string>(value =>
                {
                    if (!int.TryParse(value, out int result) || result < 1)
                        return;
                    Ioc.Default.GetRequiredService<ISettingsService>().Set("AnimationFrameRate", result);
                }),
                s.GetRequiredService<ISettingsService>().Get<int>("AnimationFrameRate"))
            {
                Category = "Window & Display"
            },

            CreateSettingOptionItem<bool>(
                "Check for Script Updates",
                "Check the script repository for new or updated scripts on startup.",
                "1_CheckBotScriptsUpdates",
                "CheckBotScriptsUpdates",
                "Updates"),
            CreateSettingOptionItem<bool>(
                "Auto Update Scripts",
                "Automatically download script updates when found (requires Check for Script Updates).",
                "1_AutoUpdateBotScripts",
                "AutoUpdateBotScripts",
                "Updates"),
            CreateSettingOptionItem<bool>(
                "Check for Skill Set Updates",
                "Check for updated Advanced Skill rotations on startup.",
                "1_CheckAdvanceSkillSetsUpdates",
                "CheckAdvanceSkillSetsUpdates",
                "Updates"),
            CreateSettingOptionItem<bool>(
                "Auto Update Skill Sets",
                "Automatically update Advanced Skill sets when available.",
                "1_AutoUpdateAdvanceSkillSetsUpdates",
                "AutoUpdateAdvanceSkillSetsUpdates",
                "Updates"),
            CreateSettingOptionItem<bool>(
                "Check for Junk Items Updates",
                "Check for updated junk item filter lists on startup.",
                "1_CheckJunkItemsUpdates",
                "CheckJunkItemsUpdates",
                "Updates"),
            CreateSettingOptionItem<bool>(
                "Auto Update Junk Items",
                "Automatically update the junk item filter list when available.",
                "1_AutoUpdateJunkItems",
                "AutoUpdateJunkItems",
                "Updates"),

            new CommandOptionItemViewModel<IRelayCommand>(
                "Clear Engine & Flash Cache",
                "Clears cached Ruffle and Flash Player game assets to fix corrupted SWFs or stuck map loads.",
                "3_ClearCache",
                new RelayCommand(() =>
                {
                    string[] cacheDirs =
                    {
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Adobe", "Flash Player"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Macromedia", "Flash Player"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ruffle", "cache"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ruffle", "cache")
                    };

                    foreach (string dir in cacheDirs)
                    {
                        try
                        {
                            if (Directory.Exists(dir))
                                Directory.Delete(dir, true);
                        }
                        catch { }
                    }
                }))
            {
                Category = "Engine Maintenance"
            }
        };

        return new ApplicationOptionsViewModel(appOptions);

        static RelayCommand<T> CreateSettingCommand<T>(string key) => new(b => Ioc.Default.GetRequiredService<ISettingsService>().Set(key, b));
        static CommandOptionItemViewModel<T> CreateSettingOptionItem<T>(string content, string description, string tag, string key, string category)
            => new(content, description, tag, CreateSettingCommand<T>(key), Ioc.Default.GetRequiredService<ISettingsService>().Get<T>(key))
            {
                Category = category
            };
    }
}
