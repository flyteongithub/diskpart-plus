using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DiskpartPlus.App.Localization;
using DiskpartPlus.App.ViewModels;
using DiskpartPlus.Windows.Execution;
using DiskpartPlus.Windows.Inventory;

namespace DiskpartPlus.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainViewModel ViewModel => _viewModel;

    // "More" style buttons open their menu on a normal click, lined up under the button.
    private void OpenMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { ContextMenu: { } menu } button)
        {
            menu.DataContext = button.DataContext;
            menu.PlacementTarget = button;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    // Switching language restarts the app, so it's off while diskpart is running.
    private void LanguageMenu_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsBusy || sender is not FrameworkElement button)
        {
            return;
        }

        var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var (code, name) in UiLanguage.Available)
        {
            var item = new MenuItem { Header = name, IsCheckable = true, IsChecked = code == UiLanguage.Chosen };
            item.Click += (_, _) => UiLanguage.SwitchTo(code);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    public MainWindow()
    {
        InitializeComponent();

        // Don't open bigger than the screen on small laptops.
        var area = SystemParameters.WorkArea;
        Width = Math.Min(Width, area.Width * 0.94);
        Height = Math.Min(Height, area.Height * 0.94);
        _viewModel = new MainViewModel(new CimStorageInventory(), new DiskpartRunner(), () => this);
        DataContext = _viewModel;
        Loaded += async (_, _) => await _viewModel.RefreshAsync();

        // The table sits inside a scrolling panel, so pass the mouse wheel up to it.
        PartitionGrid.PreviewMouseWheel += (sender, e) =>
        {
            e.Handled = true;
            var forwarded = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = MouseWheelEvent,
                Source = sender,
            };
            ((UIElement)PartitionGrid.Parent).RaiseEvent(forwarded);
        };
    }
}
