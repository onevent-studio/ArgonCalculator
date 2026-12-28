using Avalonia.Controls;
using Avalonia.Interactivity;
using ArgonCalculator.Models;
using ArgonCalculator.ViewModels;

namespace ArgonCalculator.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void HistoryItem_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: CalculationHistoryItem item } &&
            DataContext is MainWindowViewModel viewModel)
        {
            viewModel.SelectHistoryCommand.Execute(item);
        }
    }
}
