using Skua.Core.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Skua.WPF.Views;

/// <summary>
/// Interaction logic for ApplicationOptionsView.xaml
/// </summary>
public partial class ApplicationOptionsView : UserControl
{
    public ApplicationOptionsView()
    {
        InitializeComponent();
        DataContextChanged += ApplicationOptionsView_DataContextChanged;
        Loaded += ApplicationOptionsView_Loaded;
    }

    private void ApplicationOptionsView_Loaded(object sender, RoutedEventArgs e) => ApplyGrouping();

    private void ApplicationOptionsView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e) => ApplyGrouping();

    private void ApplyGrouping()
    {
        if (DataContext is not ApplicationOptionsViewModel vm)
            return;

        ICollectionView view = CollectionViewSource.GetDefaultView(vm.ApplicationOptions);
        if (view.GroupDescriptions.Count == 0)
            view.GroupDescriptions.Add(new PropertyGroupDescription("Category"));
    }
}
