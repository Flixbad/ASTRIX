using System.Windows;
using Astrix.Core.Models;

namespace Astrix.UI.Dialogs;

public partial class TidyWindow : Window
{
    public TidyPlan Plan { get; }

    public TidyWindow(TidyPlan plan)
    {
        InitializeComponent();
        Plan = plan;
        MovesGrid.ItemsSource = plan.Moves;
        SummaryText.Text = $"{plan.Moves.Count} élément(s) seront rangés. Tu pourras annuler ensuite.";
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
