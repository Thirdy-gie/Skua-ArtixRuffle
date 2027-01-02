using CommunityToolkit.Mvvm.Messaging;
using Newtonsoft.Json;
using Skua.Core.Interfaces;
using Skua.Core.Messaging;
using Skua.Core.Models.GitHub;
using Skua.Core.Utils;
using System.Diagnostics;
using System.IO.Compression;

namespace Skua.Core.Services;

public class ClientUpdateService : IClientUpdateService
{
    private readonly ISettingsService _settingsService;
    private readonly IDialogService _dialogService;

    public ClientUpdateService(ISettingsService settingsService, IDialogService dialogService)
    {
        _settingsService = settingsService;
        _dialogService = dialogService;
    }

    public List<UpdateInfo> Releases { get; set; } = new();

    public async Task GetReleasesAsync()
    {
        // LoreForge (Artix BattleOn Engine / Ruffle edition) must never download upstream CleanFlash Skua
        // releases over itself. Keep Releases empty unless LoreForge publishes its own manifest.
        await Task.CompletedTask;
        Releases.Clear();
    }

    public async Task DownloadUpdateAsync(IProgress<string>? progress, UpdateInfo info)
    {
        progress?.Report("Blocked upstream CleanFlash overwrite.");
        _dialogService.ShowMessageBox(
            "LoreForge (Artix Ruffle Edition) blocks upstream CleanFlash Skua installers so updates never overwrite your Ruffle build.\r\n" +
            "Download LoreForge updates from https://github.com/Thirdy-gie/Skua-ArtixRuffle/releases.",
            "LoreForge Update Protection");
        await Task.CompletedTask;
        return;
    }
}