using Avalonia.Controls;

namespace PjuNetworkTester.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Closed += (_, _) => Connectivity.EndSessions();
    }
}