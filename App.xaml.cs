using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace font_displayer;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        EventManager.RegisterClassHandler(typeof(TextBox), UIElement.PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(SelectAllOnTripleClick), true);
        base.OnStartup(e);
    }

    private static void SelectAllOnTripleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 3 || sender is not TextBox box) return;
        box.Focus();
        box.SelectAll();
        e.Handled = true;
    }
}
