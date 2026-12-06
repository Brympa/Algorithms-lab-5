using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;

namespace AlgorithmsLab.Desktop;

public partial class MainWindow : Window
{
    private const double CompactBreakpoint = 1020;

    private bool closing;
    private bool readyToClose;
    private bool syncingNav;
    private bool? isCompact;

    public MainWindow()
    {
        InitializeComponent();
        TraversalView.Configure(GraphTaskMode.Traversal);
        MaxFlowView.Configure(GraphTaskMode.MaxFlow);
        MstView.Configure(GraphTaskMode.Mst);
        ShortestPathView.Configure(GraphTaskMode.ShortestPath);

        SelectTab(0);
        UpdateThemeLabel();
        ApplyResponsiveLayout(Width < CompactBreakpoint);
    }

    private void WindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (ActualWidth > 0)
            ApplyResponsiveLayout(ActualWidth < CompactBreakpoint);
    }

    private void ApplyResponsiveLayout(bool compact)
    {
        if (isCompact == compact)
            return;

        isCompact = compact;
        TopBar.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        SidebarPanel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        SidebarColumn.Width = compact ? new GridLength(0) : new GridLength(228);
        WorkspaceContent.Margin = compact ? new Thickness(14, 12, 14, 16) : new Thickness(28, 22, 28, 28);

        TraversalView.SetCompact(compact);
        MaxFlowView.SetCompact(compact);
        MstView.SetCompact(compact);
        ShortestPathView.SetCompact(compact);
    }

    private void Navigate(object sender, RoutedEventArgs e)
    {
        if (syncingNav)
            return;

        var index = sender == SideNav1 || sender == TopNav1 ? 0
            : sender == SideNav2 || sender == TopNav2 ? 1
            : sender == SideNav3 || sender == TopNav3 ? 2
            : 3;
        SelectTab(index);
    }

    private void SelectTab(int index)
    {
        syncingNav = true;
        try
        {
            SideNav1.IsChecked = TopNav1.IsChecked = index == 0;
            SideNav2.IsChecked = TopNav2.IsChecked = index == 1;
            SideNav3.IsChecked = TopNav3.IsChecked = index == 2;
            SideNav4.IsChecked = TopNav4.IsChecked = index == 3;
        }
        finally
        {
            syncingNav = false;
        }

        TraversalView.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        MaxFlowView.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        MstView.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        ShortestPathView.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;
        WorkspaceScroll.ScrollToTop();
    }

    private void ToggleTheme(object sender, RoutedEventArgs e)
    {
        Theme.Apply(!Theme.IsDark);
        TraversalView.RefreshTheme();
        MaxFlowView.RefreshTheme();
        MstView.RefreshTheme();
        ShortestPathView.RefreshTheme();
        UpdateThemeLabel();
    }

    private void UpdateThemeLabel()
    {
        var label = Theme.IsDark ? "Светлая тема" : "Тёмная тема";
        var icon = Theme.IsDark ? "\uE706" : "\uE708";
        ThemeLabel.Text = label;
        ThemeIcon.Text = icon;
        TopThemeIcon.Text = icon;
        TopThemeButton.ToolTip = label;
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (readyToClose)
            return;

        e.Cancel = true;
        if (closing)
            return;

        closing = true;
        IsEnabled = false;
        await Dispatcher.Yield();
        await Task.WhenAll(
            TraversalView.CloseAsync(),
            MaxFlowView.CloseAsync(),
            MstView.CloseAsync(),
            ShortestPathView.CloseAsync());
        readyToClose = true;
        Close();
    }
}
