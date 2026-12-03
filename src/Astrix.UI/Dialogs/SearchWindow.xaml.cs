using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Astrix.Shell.Shell;

namespace Astrix.UI.Dialogs;

public sealed class SearchHit
{
    public required string Path { get; init; }
    public required string Name { get; init; }
    public required string FenceTitle { get; init; }
    public override string ToString() => $"{Name}  —  {FenceTitle}";
}

public partial class SearchWindow : Window
{
    private readonly Func<string, IReadOnlyList<SearchHit>> _search;
    private readonly Action<SearchHit> _open;

    public SearchWindow(Func<string, IReadOnlyList<SearchHit>> search, Action<SearchHit> open)
    {
        InitializeComponent();
        _search = search;
        _open = open;
        Loaded += (_, _) => QueryBox.Focus();
    }

    private void QueryBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ResultsList.ItemsSource = _search(QueryBox.Text);
    }

    private void ResultsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultsList.SelectedItem is SearchHit hit)
        {
            _open(hit);
        }
    }
}
