using CommunityToolkit.Mvvm.DependencyInjection;
using Skua.Core.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Skua.WPF.Views;

/// <summary>
/// Interaction logic for GameOptionsView.xaml
/// </summary>
public partial class GameOptionsView : UserControl
{
    private readonly ICollectionView _collectionView;
    private string _selectedCategory = "All";

    public GameOptionsView()
    {
        InitializeComponent();
        DataContext = Ioc.Default.GetService<GameOptionsViewModel>();
        _collectionView = CollectionViewSource.GetDefaultView(((GameOptionsViewModel)DataContext!).GameOptions);
        _collectionView.GroupDescriptions.Clear();
        _collectionView.GroupDescriptions.Add(new PropertyGroupDescription("Category"));
        _collectionView.SortDescriptions.Clear();
        _collectionView.SortDescriptions.Add(new SortDescription("CategoryOrder", ListSortDirection.Ascending));
        _collectionView.SortDescriptions.Add(new SortDescription("Tag", ListSortDirection.Ascending));
        _collectionView.SortDescriptions.Add(new SortDescription("Content", ListSortDirection.Ascending));
        _collectionView.Filter = Search;
    }

    private bool Search(object obj)
    {
        if (obj is not DisplayOptionItemViewModelBase optionItem)
            return false;

        if (_selectedCategory != "All" && !string.Equals(optionItem.Category, _selectedCategory, System.StringComparison.Ordinal))
            return false;

        string? query = SearchBox?.Text;
        if (string.IsNullOrWhiteSpace(query))
            return true;

        return optionItem.Content.Contains(query, System.StringComparison.OrdinalIgnoreCase)
            || optionItem.Description.Contains(query, System.StringComparison.OrdinalIgnoreCase)
            || optionItem.Category.Contains(query, System.StringComparison.OrdinalIgnoreCase);
    }

    private void TextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _collectionView?.Refresh();
    }

    private void CategoryPill_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.Tag is string category)
        {
            _selectedCategory = category;
            _collectionView?.Refresh();
        }
    }
}
