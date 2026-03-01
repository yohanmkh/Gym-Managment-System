using GymAppManager.Desktop.ViewModels;
using System.Windows;

namespace GymAppManager.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
