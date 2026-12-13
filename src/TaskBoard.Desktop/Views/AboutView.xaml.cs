using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TaskBoard.Desktop.Views;

public partial class AboutView : UserControl
{
    private IInputElement? _previousFocus;

    public AboutView()
    {
        InitializeComponent();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            _previousFocus = Keyboard.FocusedElement;
            Dispatcher.BeginInvoke(() => CloseButton.Focus());
        }
        else if (_previousFocus is not null)
        {
            var previous = _previousFocus;
            _previousFocus = null;
            Dispatcher.BeginInvoke(() => previous.Focus());
        }
    }
}
