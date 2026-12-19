using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using AzureKvManager.Tui.Models;
using AzureKvManager.Tui.ViewModels;

namespace AzureKvManager.Tui.Views.Panels;

public sealed class VersionsPanel : FrameView
{
    private readonly IApplication _app;
    private readonly VersionsViewModel _viewModel;
    private readonly TableView _tableView;

    public event Action<SecretVersion>? VersionSelected;
    public event Action<string>? StatusChanged;

    public VersionsPanel(IApplication app, VersionsViewModel viewModel)
    {
        _app = app;
        _viewModel = viewModel;

        Title = "Secret Versions";
        TabStop = TabBehavior.TabGroup;

        _tableView = new TableView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            TabStop = TabBehavior.TabStop
        };

        _tableView.FullRowSelect = true;
        _tableView.MultiSelect = false;
        _tableView.Style.ShowVerticalCellLines = false;
        _tableView.Style.ShowVerticalHeaderLines = false;
        _tableView.Style.ExpandLastColumn = true;

        SetTableSource([]);
        _tableView.ValueChanged += OnVersionSelectionChanged;

        _viewModel.StateChanged += () => _app.Invoke(RenderFromViewModel);

        Add(_tableView);
    }

    public async Task LoadForSecretAsync(string vaultName, string secretName)
    {
        StatusChanged?.Invoke($"Loading versions for secret {secretName}...");

        var result = await _viewModel.LoadForSecretAsync(vaultName, secretName);

        if (result.IsStale)
        {
            StatusChanged?.Invoke("Versions load canceled.");
            return;
        }

        if (!result.Success)
        {
            StatusChanged?.Invoke($"Error loading versions for secret {secretName}: {result.ErrorMessage ?? "Unknown error"}");
            return;
        }

        // StateChanged already fired from VM → RenderFromViewModel handled the table.
        StatusChanged?.Invoke($"Versions loaded for secret {secretName}. ({_viewModel.Versions.Count} version(s))");
    }

    private void RenderFromViewModel()
    {
        SetTableSource(_viewModel.Versions);

        // Deselect to avoid auto-selecting first row after data changes
        _tableView.ValueChanged -= OnVersionSelectionChanged;
        _tableView.Value = null!;
        _tableView.ValueChanged += OnVersionSelectionChanged;
    }

    private void SetTableSource(IEnumerable<SecretVersion> versions)
    {
        var snapshot = versions.ToArray();

        _tableView.Table = new EnumerableTableSource<SecretVersion>(
            snapshot,
            new Dictionary<string, Func<SecretVersion, object>>
            {
                ["Version"] = version => DisplayFormat.ShortVersion(version.Version),
                ["Created"] = version => DisplayFormat.Date(version.Created),
                ["Expires"] = version => DisplayFormat.Date(version.Expires)
            }
        );

        _tableView.Update();
    }

    private void OnVersionSelectionChanged(object? sender, ValueChangedEventArgs<TableSelection?> args)
    {
        if (_viewModel.TryGetAt(args.NewValue?.SelectedCell.Y ?? -1, out var version))
        {
            VersionSelected?.Invoke(version);
        }
    }
}
