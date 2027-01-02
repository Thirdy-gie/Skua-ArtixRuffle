using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;
using System.Text;

namespace Skua.Core.ViewModels;

public partial class CBOClassEquipmentViewModel : ObservableObject, IManageCBOptions
{
    public CBOClassEquipmentViewModel(IScriptInventory inventory, IScriptBank bank)
    {
        _inventory = inventory;
        _bank = bank;
    }

    private readonly IScriptInventory _inventory;
    private readonly IScriptBank _bank;

    public List<string> Helms { get; private set; } = new();
    public List<string> Armors { get; private set; } = new();
    public List<string> Capes { get; private set; } = new();
    public List<string> Weapons { get; private set; } = new();
    public List<string> Pets { get; private set; } = new();
    public List<string> GroundItems { get; private set; } = new();

    [ObservableProperty]
    private string? _selectedFarmHelm;

    [ObservableProperty]
    private string? _selectedFarmArmor;

    [ObservableProperty]
    private string? _selectedFarmCape;

    [ObservableProperty]
    private string? _selectedFarmWeapon;

    [ObservableProperty]
    private string? _selectedFarmPet;

    [ObservableProperty]
    private string? _selectedFarmGroundItem;

    [ObservableProperty]
    private string? _selectedSoloHelm;

    [ObservableProperty]
    private string? _selectedSoloArmor;

    [ObservableProperty]
    private string? _selectedSoloCape;

    [ObservableProperty]
    private string? _selectedSoloWeapon;

    [ObservableProperty]
    private string? _selectedSoloPet;

    [ObservableProperty]
    private string? _selectedSoloGroundItem;

    [ObservableProperty]
    private string? _selectedDodgeHelm;

    [ObservableProperty]
    private string? _selectedDodgeArmor;

    [ObservableProperty]
    private string? _selectedDodgeCape;

    [ObservableProperty]
    private string? _selectedDodgeWeapon;

    [ObservableProperty]
    private string? _selectedDodgePet;

    [ObservableProperty]
    private string? _selectedDodgeGroundItem;

    [ObservableProperty]
    private string? _selectedBossHelm;

    [ObservableProperty]
    private string? _selectedBossArmor;

    [ObservableProperty]
    private string? _selectedBossCape;

    [ObservableProperty]
    private string? _selectedBossWeapon;

    [ObservableProperty]
    private string? _selectedBossPet;

    [ObservableProperty]
    private string? _selectedBossGroundItem;

    [RelayCommand]
    private void RefreshInventory()
    {
        string? soloHelm = SelectedSoloHelm, soloArmor = SelectedSoloArmor, soloCape = SelectedSoloCape,
                soloWeapon = SelectedSoloWeapon, soloPet = SelectedSoloPet, soloGround = SelectedSoloGroundItem;
        string? farmHelm = SelectedFarmHelm, farmArmor = SelectedFarmArmor, farmCape = SelectedFarmCape,
                farmWeapon = SelectedFarmWeapon, farmPet = SelectedFarmPet, farmGround = SelectedFarmGroundItem;
        string? dodgeHelm = SelectedDodgeHelm, dodgeArmor = SelectedDodgeArmor, dodgeCape = SelectedDodgeCape,
                dodgeWeapon = SelectedDodgeWeapon, dodgePet = SelectedDodgePet, dodgeGround = SelectedDodgeGroundItem;
        string? bossHelm = SelectedBossHelm, bossArmor = SelectedBossArmor, bossCape = SelectedBossCape,
                bossWeapon = SelectedBossWeapon, bossPet = SelectedBossPet, bossGround = SelectedBossGroundItem;

        List<InventoryItem> allItems = new();
        if (_inventory.Items is not null)
            allItems.AddRange(_inventory.Items);
        if (_bank.Items is not null)
            allItems.AddRange(_bank.Items);

        Helms = MergeUniqueSorted(
            allItems.Where(i => i.Category == ItemCategory.Helm && i.EnhancementLevel > 0).Select(i => i.Name),
            soloHelm, farmHelm, dodgeHelm, bossHelm);
        Armors = MergeUniqueSorted(
            allItems.Where(i => i.Category == ItemCategory.Armor).Select(i => i.Name),
            soloArmor, farmArmor, dodgeArmor, bossArmor);
        Capes = MergeUniqueSorted(
            allItems.Where(i => i.Category == ItemCategory.Cape && i.EnhancementLevel > 0).Select(i => i.Name),
            soloCape, farmCape, dodgeCape, bossCape);
        Weapons = MergeUniqueSorted(
            allItems.Where(i => i.ItemGroup == "Weapon" && i.EnhancementLevel > 0).Select(i => i.Name),
            soloWeapon, farmWeapon, dodgeWeapon, bossWeapon);
        Pets = MergeUniqueSorted(
            allItems.Where(i => i.Category == ItemCategory.Pet).Select(i => i.Name),
            soloPet, farmPet, dodgePet, bossPet);
        GroundItems = MergeUniqueSorted(
            allItems.Where(i => i.Category == ItemCategory.Misc).Select(i => i.Name),
            soloGround, farmGround, dodgeGround, bossGround);

        OnPropertyChanged(nameof(Helms));
        OnPropertyChanged(nameof(Armors));
        OnPropertyChanged(nameof(Capes));
        OnPropertyChanged(nameof(Weapons));
        OnPropertyChanged(nameof(Pets));
        OnPropertyChanged(nameof(GroundItems));

        SelectedSoloHelm = soloHelm;
        SelectedSoloArmor = soloArmor;
        SelectedSoloCape = soloCape;
        SelectedSoloWeapon = soloWeapon;
        SelectedSoloPet = soloPet;
        SelectedSoloGroundItem = soloGround;

        SelectedFarmHelm = farmHelm;
        SelectedFarmArmor = farmArmor;
        SelectedFarmCape = farmCape;
        SelectedFarmWeapon = farmWeapon;
        SelectedFarmPet = farmPet;
        SelectedFarmGroundItem = farmGround;

        SelectedDodgeHelm = dodgeHelm;
        SelectedDodgeArmor = dodgeArmor;
        SelectedDodgeCape = dodgeCape;
        SelectedDodgeWeapon = dodgeWeapon;
        SelectedDodgePet = dodgePet;
        SelectedDodgeGroundItem = dodgeGround;

        SelectedBossHelm = bossHelm;
        SelectedBossArmor = bossArmor;
        SelectedBossCape = bossCape;
        SelectedBossWeapon = bossWeapon;
        SelectedBossPet = bossPet;
        SelectedBossGroundItem = bossGround;
    }

    private static List<string> MergeUniqueSorted(IEnumerable<string> source, params string?[] preserve)
    {
        HashSet<string> set = new(StringComparer.OrdinalIgnoreCase);
        foreach (string item in source)
        {
            if (!string.IsNullOrWhiteSpace(item))
                set.Add(item);
        }
        foreach (string? item in preserve)
        {
            if (!string.IsNullOrWhiteSpace(item))
                set.Add(item);
        }
        List<string> result = set.ToList();
        result.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    public StringBuilder Save(StringBuilder builder)
    {
        builder.AppendLine($"Helm1Select: {SelectedSoloHelm}");
        builder.AppendLine($"Armor1Select: {SelectedSoloArmor}");
        builder.AppendLine($"Cape1Select: {SelectedSoloCape}");
        builder.AppendLine($"Weapon1Select: {SelectedSoloWeapon}");
        builder.AppendLine($"Pet1Select: {SelectedSoloPet}");
        builder.AppendLine($"GroundItem1Select: {SelectedSoloGroundItem}");

        builder.AppendLine($"Helm2Select: {SelectedFarmHelm}");
        builder.AppendLine($"Armor2Select: {SelectedFarmArmor}");
        builder.AppendLine($"Cape2Select: {SelectedFarmCape}");
        builder.AppendLine($"Weapon2Select: {SelectedFarmWeapon}");
        builder.AppendLine($"Pet2Select: {SelectedFarmPet}");
        builder.AppendLine($"GroundItem2Select: {SelectedFarmGroundItem}");

        builder.AppendLine($"Helm3Select: {SelectedDodgeHelm}");
        builder.AppendLine($"Armor3Select: {SelectedDodgeArmor}");
        builder.AppendLine($"Cape3Select: {SelectedDodgeCape}");
        builder.AppendLine($"Weapon3Select: {SelectedDodgeWeapon}");
        builder.AppendLine($"Pet3Select: {SelectedDodgePet}");
        builder.AppendLine($"GroundItem3Select: {SelectedDodgeGroundItem}");

        builder.AppendLine($"Helm4Select: {SelectedBossHelm}");
        builder.AppendLine($"Armor4Select: {SelectedBossArmor}");
        builder.AppendLine($"Cape4Select: {SelectedBossCape}");
        builder.AppendLine($"Weapon4Select: {SelectedBossWeapon}");
        builder.AppendLine($"Pet4Select: {SelectedBossPet}");
        builder.AppendLine($"GroundItem4Select: {SelectedBossGroundItem}");

        return builder;
    }

    public void SetValues(Dictionary<string, string> values)
    {
        string GetValue(string key) => values.TryGetValue(key, out string? value) ? value : string.Empty;

        string soloHelm = GetValue("Helm1Select");
        string soloArmor = GetValue("Armor1Select");
        string soloCape = GetValue("Cape1Select");
        string soloWeapon = GetValue("Weapon1Select");
        string soloPet = GetValue("Pet1Select");
        string soloGround = GetValue("GroundItem1Select");

        string farmHelm = GetValue("Helm2Select");
        string farmArmor = GetValue("Armor2Select");
        string farmCape = GetValue("Cape2Select");
        string farmWeapon = GetValue("Weapon2Select");
        string farmPet = GetValue("Pet2Select");
        string farmGround = GetValue("GroundItem2Select");

        string dodgeHelm = GetValue("Helm3Select");
        string dodgeArmor = GetValue("Armor3Select");
        string dodgeCape = GetValue("Cape3Select");
        string dodgeWeapon = GetValue("Weapon3Select");
        string dodgePet = GetValue("Pet3Select");
        string dodgeGround = GetValue("GroundItem3Select");

        string bossHelm = GetValue("Helm4Select");
        string bossArmor = GetValue("Armor4Select");
        string bossCape = GetValue("Cape4Select");
        string bossWeapon = GetValue("Weapon4Select");
        string bossPet = GetValue("Pet4Select");
        string bossGround = GetValue("GroundItem4Select");

        Helms = MergeUniqueSorted(Helms, soloHelm, farmHelm, dodgeHelm, bossHelm);
        Armors = MergeUniqueSorted(Armors, soloArmor, farmArmor, dodgeArmor, bossArmor);
        Capes = MergeUniqueSorted(Capes, soloCape, farmCape, dodgeCape, bossCape);
        Weapons = MergeUniqueSorted(Weapons, soloWeapon, farmWeapon, dodgeWeapon, bossWeapon);
        Pets = MergeUniqueSorted(Pets, soloPet, farmPet, dodgePet, bossPet);
        GroundItems = MergeUniqueSorted(GroundItems, soloGround, farmGround, dodgeGround, bossGround);

        OnPropertyChanged(nameof(Helms));
        OnPropertyChanged(nameof(Armors));
        OnPropertyChanged(nameof(Capes));
        OnPropertyChanged(nameof(Weapons));
        OnPropertyChanged(nameof(Pets));
        OnPropertyChanged(nameof(GroundItems));

        SelectedSoloHelm = soloHelm;
        SelectedSoloArmor = soloArmor;
        SelectedSoloCape = soloCape;
        SelectedSoloWeapon = soloWeapon;
        SelectedSoloPet = soloPet;
        SelectedSoloGroundItem = soloGround;

        SelectedFarmHelm = farmHelm;
        SelectedFarmArmor = farmArmor;
        SelectedFarmCape = farmCape;
        SelectedFarmWeapon = farmWeapon;
        SelectedFarmPet = farmPet;
        SelectedFarmGroundItem = farmGround;

        SelectedDodgeHelm = dodgeHelm;
        SelectedDodgeArmor = dodgeArmor;
        SelectedDodgeCape = dodgeCape;
        SelectedDodgeWeapon = dodgeWeapon;
        SelectedDodgePet = dodgePet;
        SelectedDodgeGroundItem = dodgeGround;

        SelectedBossHelm = bossHelm;
        SelectedBossArmor = bossArmor;
        SelectedBossCape = bossCape;
        SelectedBossWeapon = bossWeapon;
        SelectedBossPet = bossPet;
        SelectedBossGroundItem = bossGround;
    }
}