// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
namespace DragonAI.UI.Windows;

public partial class KnowledgeGraphWindow : Window
{
    private readonly KnowledgeGraphEngine _graph;
    private readonly LoggingService _log;
    private readonly ObservableCollection<KnowledgeNodeVM> _nodes = new();

    public KnowledgeGraphWindow(KnowledgeGraphEngine graph, LoggingService log)
    {
        _graph = graph; _log = log;
        InitializeComponent();
        Loaded += async (_, _) => await LoadNodesAsync();
    }

    private async Task LoadNodesAsync(string? subject = null)
    {
        var nodes = await _graph.QueryAsync(subject, limit: 100);
        await Dispatcher.InvokeAsync(() =>
        {
            _nodes.Clear();
            foreach (var n in nodes)
                _nodes.Add(new KnowledgeNodeVM
                {
                    Subject = n.Subject,
                    Predicate = n.Predicate,
                    Object = n.Object,
                    Confidence = $"{n.Confidence:F2}",
                    Reinforcements = n.ReinforcementCount.ToString(),
                    Source = n.Source,
                    IsVerified = n.IsVerified,
                    CreatedAt = n.CreatedAt.ToString("dd/MM HH:mm"),
                    VerifiedIcon = n.IsVerified ? "✅" : ""
                });

            if (FindName("NodeCountLabel") is System.Windows.Controls.Label lbl)
                lbl.Content = $"{_nodes.Count} relazioni nel grafo";
        });
    }

    private async void SearchSubject_Click(object sender, RoutedEventArgs e)
    {
        var subject = (FindName("SubjectSearchBox") as System.Windows.Controls.TextBox)?.Text?.Trim();
        await LoadNodesAsync(subject);
    }

    private async void AddNode_Click(object sender, RoutedEventArgs e)
    {
        var s = (FindName("SubjectBox") as System.Windows.Controls.TextBox)?.Text?.Trim();
        var p = (FindName("PredicateBox") as System.Windows.Controls.TextBox)?.Text?.Trim();
        var o = (FindName("ObjectBox") as System.Windows.Controls.TextBox)?.Text?.Trim();

        if (string.IsNullOrEmpty(s) || string.IsNullOrEmpty(p) || string.IsNullOrEmpty(o)) return;

        await _graph.AddNodeAsync(s, p, o, 0.8, "manual");
        await LoadNodesAsync();
        MessageBox.Show($"Aggiunto: {s} {p} {o}", "Nodo aggiunto",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void InitializeComponent() { }
}

public class KnowledgeNodeVM
{
    public string Subject { get; set; } = "";
    public string Predicate { get; set; } = "";
    public string Object { get; set; } = "";
    public string Confidence { get; set; } = "";
    public string Reinforcements { get; set; } = "";
    public string Source { get; set; } = "";
    public bool IsVerified { get; set; }
    public string CreatedAt { get; set; } = "";
    public string VerifiedIcon { get; set; } = "";
}
