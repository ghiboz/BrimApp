using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Brim.Plugins;

namespace Brim.Plugin.Stocks;

/// <summary>
/// A sample Brim plugin: the stocks you choose, with the price and the change of the day, refreshed
/// every 5 minutes. The change of the first one is shown on the button. Data from Yahoo Finance
/// (no key, delayed): for information only.
/// </summary>
public sealed class StocksPlugin : IBrimPlugin
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(5);

    private IPluginHost _host = null!;
    private DispatcherTimer? _timer;
    private List<string> _symbols = [];
    private readonly Dictionary<string, Quote> _quotes = new(StringComparer.OrdinalIgnoreCase);
    private string? _error;
    private DateTime? _updatedAt;

    public string Id => "brim.sample.stocks";
    public string Name => "Stocks";
    public string Glyph => ""; // chart
    public string Author => "Brim sample";
    public double PanelWidth => 360;

    public string? IconBadge =>
        _symbols.Count > 0 && _quotes.TryGetValue(_symbols[0], out var q) ? Percent(q.Change) : null;

    public event Action? IconBadgeChanged;

    /// <summary>The panel, while it is open: redrawn when new prices arrive.</summary>
    private Action? _render;

    private string SettingsFile => Path.Combine(_host.DataFolder, "stocks.json");

    public void Start(IPluginHost host)
    {
        _host = host;
        _symbols = LoadSymbols();
        _timer = new DispatcherTimer { Interval = Every };
        _timer.Tick += async (_, _) => await RefreshAsync();
        _timer.Start();
        _ = RefreshAsync();
    }

    public void Stop() => _timer?.Stop();

    // --- Data --------------------------------------------------------------------------------

    private sealed record Quote(string Symbol, string? Name, double Price, double Change, string? Currency);

    private async Task RefreshAsync()
    {
        _error = null;
        foreach (var symbol in _symbols.ToList())
        {
            try { _quotes[symbol] = await FetchAsync(symbol); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                _error = $"{symbol}: {ex.Message}";
                _host.Log(_error);
            }
        }
        _updatedAt = DateTime.Now;
        IconBadgeChanged?.Invoke();
        _render?.Invoke();
    }

    private async Task<Quote> FetchAsync(string symbol)
    {
        var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(symbol)}?range=1d&interval=1d";
        // Yahoo answers "too many requests" to clients that do not look like a browser.
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        using var response = await _host.Http.SendAsync(request);
        if ((int)response.StatusCode == 404) throw new InvalidOperationException("symbol not found");
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var meta = doc.RootElement.GetProperty("chart").GetProperty("result")[0].GetProperty("meta");
        var price = meta.GetProperty("regularMarketPrice").GetDouble();
        var previous = meta.TryGetProperty("chartPreviousClose", out var p) ? p.GetDouble()
            : meta.GetProperty("previousClose").GetDouble();
        string? Text(string name) => meta.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        return new Quote(symbol, Text("shortName") ?? Text("longName"), price,
            previous == 0 ? 0 : (price - previous) / previous, Text("currency"));
    }

    // --- Settings ----------------------------------------------------------------------------

    private List<string> LoadSymbols()
    {
        try
        {
            if (File.Exists(SettingsFile))
                return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(SettingsFile)) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException) { }
        return ["FTSEMIB.MI", "ENI.MI", "AAPL"]; // a first example: the Milan index, an Italian and a US stock
    }

    private void SaveSymbols()
    {
        try { File.WriteAllText(SettingsFile, JsonSerializer.Serialize(_symbols)); }
        catch (IOException ex) { _host.Log("Cannot save: " + ex.Message); }
    }

    // --- Panel -------------------------------------------------------------------------------

    public FrameworkElement CreatePanel()
    {
        var root = new DockPanel { Height = 440 };

        var header = new Grid();
        header.Children.Add(new TextBlock { Text = "Stocks", Style = BrimStyle("PanelTitle") });
        var refresh = new Button { Content = "", Style = BrimStyle("SmallIconButton"), ToolTip = "Refresh", HorizontalAlignment = HorizontalAlignment.Right };
        refresh.Click += async (_, _) => await RefreshAsync();
        header.Children.Add(refresh);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var status = new TextBlock { Style = BrimStyle("ItemMeta"), Margin = new Thickness(0, 2, 0, 10) };
        DockPanel.SetDock(status, Dock.Top);
        root.Children.Add(status);

        // Add a symbol (as Yahoo Finance writes it: AAPL, ENI.MI, FTSEMIB.MI…)
        var add = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        add.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        add.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var box = new TextBox { Style = BrimStyle("FieldBox"), Tag = "Add a symbol, e.g. ENI.MI" };
        var addButton = new Button { Content = "Add", Style = BrimStyle("ChipButton"), Height = 30 };
        Grid.SetColumn(addButton, 1);
        add.Children.Add(box);
        add.Children.Add(addButton);
        DockPanel.SetDock(add, Dock.Bottom);
        var note = new TextBlock
        {
            Text = "Yahoo Finance, delayed. For information only.",
            Style = BrimStyle("HintText"),
            Margin = new Thickness(2, 8, 0, 0),
        };
        DockPanel.SetDock(note, Dock.Bottom);
        root.Children.Add(note);
        root.Children.Add(add);

        var list = new StackPanel();
        root.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        void AddSymbol()
        {
            var symbol = box.Text.Trim().ToUpperInvariant();
            box.Clear();
            if (symbol.Length == 0 || _symbols.Contains(symbol, StringComparer.OrdinalIgnoreCase)) return;
            _symbols.Add(symbol);
            SaveSymbols();
            _ = RefreshAsync();
        }
        addButton.Click += (_, _) => AddSymbol();
        box.KeyDown += (_, e) =>
        {
            if (e.Key != System.Windows.Input.Key.Enter) return;
            e.Handled = true;
            AddSymbol();
        };

        void Render()
        {
            status.Text = _error ?? (_updatedAt is { } at ? $"Updated at {at:HH:mm}" : "Loading…");
            list.Children.Clear();
            foreach (var symbol in _symbols)
                list.Children.Add(Row(symbol, () =>
                {
                    _symbols.Remove(symbol);
                    _quotes.Remove(symbol);
                    SaveSymbols();
                    IconBadgeChanged?.Invoke();
                    Render();
                }));
        }
        _render = Render;
        root.Unloaded += (_, _) => { if (_render == Render) _render = null; };
        Render();
        return root;
    }

    private FrameworkElement Row(string symbol, Action remove)
    {
        _quotes.TryGetValue(symbol, out var q);
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var name = new StackPanel();
        name.Children.Add(new TextBlock { Text = symbol, Style = BrimStyle("ItemText"), FontWeight = FontWeights.SemiBold });
        name.Children.Add(new TextBlock { Text = q?.Name ?? "", Style = BrimStyle("ItemMeta"), TextTrimming = TextTrimming.CharacterEllipsis });
        grid.Children.Add(name);

        var values = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 0, 4, 0) };
        values.Children.Add(new TextBlock
        {
            Text = q is null ? "—" : q.Price.ToString("N2", CultureInfo.CurrentCulture) + (q.Currency is null ? "" : " " + q.Currency),
            Style = BrimStyle("ItemText"),
            HorizontalAlignment = HorizontalAlignment.Right,
        });
        if (q is not null)
            values.Children.Add(new TextBlock
            {
                Text = Percent(q.Change),
                Style = BrimStyle("ItemMeta"),
                HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = new SolidColorBrush(q.Change >= 0 ? Color.FromRgb(0x7E, 0xE7, 0x87) : Color.FromRgb(0xFF, 0x6B, 0x6B)),
            });
        Grid.SetColumn(values, 1);
        grid.Children.Add(values);

        var delete = new Button { Content = "", Style = BrimStyle("SmallIconButton"), ToolTip = "Remove", VerticalAlignment = VerticalAlignment.Center };
        delete.Click += (_, _) => remove();
        Grid.SetColumn(delete, 2);
        grid.Children.Add(delete);
        return grid;
    }

    private static string Percent(double change) => (change >= 0 ? "+" : "") + change.ToString("P1", CultureInfo.CurrentCulture);

    /// <summary>One of Brim's styles (PanelTitle, ItemText, ChipButton…): the panel looks like the others.</summary>
    private static Style BrimStyle(string key) => (Style)Application.Current.FindResource(key);
}
