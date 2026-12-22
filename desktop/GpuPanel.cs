using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AmpereDesktop;

public sealed class GpuPanel : UserControl
{
    private readonly Func<Card, (string Model, string TaskName, string State, string Pid)> _attribute;
    private readonly StackPanel _root;
    private readonly Dictionary<string, Border> _cardBorders = new();
    private CancellationTokenSource? _cts;

    private static readonly Brush BgDark = new SolidColorBrush(Color.FromRgb(0x12, 0x15, 0x1A));
    private static readonly Brush BgCard = new SolidColorBrush(Color.FromRgb(0x1C, 0x20, 0x28));
    private static readonly Brush AccentBlue = new SolidColorBrush(Color.FromRgb(0x00, 0x6A, 0xFF));
    private static readonly Brush DividerBrush = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));
    private static readonly Brush TextPrimary = Brushes.White;
    private static readonly Brush TextSecondary = new SolidColorBrush(Color.FromRgb(0x9A, 0xA0, 0xAA));

    static GpuPanel()
    {
        BgDark.Freeze(); BgCard.Freeze(); AccentBlue.Freeze();
        DividerBrush.Freeze(); TextPrimary.Freeze(); TextSecondary.Freeze();
    }

    public GpuPanel(Func<Card, (string Model, string TaskName, string State, string Pid)> attribute)
    {
        _attribute = attribute ?? throw new ArgumentNullException(nameof(attribute));
        Background = BgDark;
        _root = new StackPanel { Margin = new Thickness(8) };
        Content = _root;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _cts = new CancellationTokenSource();
        _ = PollLoopAsync(_cts.Token);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private async Task PollLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var cards = await GpuSampler.ReadAsync(ct);
                if (!ct.IsCancellationRequested) RenderCards(cards);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch { RenderCards(Array.Empty<Card>()); }

            try { await Task.Delay(2000, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private void RenderCards(Card[] cards)
    {
        _root.Children.Clear();
        _cardBorders.Clear();
        if(cards.Length==0) _root.Children.Add(new TextBlock { Text="GPU telemetry unavailable", Foreground=TextSecondary });

        foreach (var card in cards)
        {
            var attr = _attribute(card);
            var border = BuildCardBorder(card, attr);
            _cardBorders[card.Uuid] = border;
            _root.Children.Add(border);
        }
    }

    private Border BuildCardBorder(Card card, (string Model, string TaskName, string State, string Pid) attr)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        grid.RowDefinitions.Add(new RowDefinition());

        var inner = new StackPanel { Margin = new Thickness(12) };

        // Header row: model name + status badge
        inner.Children.Add(new TextBlock {Text=$"GPU {card.Index}   {card.Name}   ·   {DateTime.Now:T}", Foreground=TextSecondary});
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition());
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var modelText = new TextBlock
        {
            Text = attr.Model,
            Foreground = TextPrimary,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(modelText, 0);
        headerGrid.Children.Add(modelText);

        var badge = BuildBadge(attr.State);
        Grid.SetColumn(badge, 1);
        headerGrid.Children.Add(badge);

        inner.Children.Add(headerGrid);
        inner.Children.Add(MakeDivider());

        // Metrics row
        var metricsGrid = new Grid();
        for (int i = 0; i < 5; i++)
            metricsGrid.ColumnDefinitions.Add(new ColumnDefinition());

        AddMetric(metricsGrid, 0, "VRAM", FormatVram(card.Used, card.Total), card.Total > 0 ? (double)card.Used / card.Total : -1);
        AddMetric(metricsGrid, 1, "Activity", card.Busy >= 0 ? $"{card.Busy}%" : "N/A", card.Busy >= 0 ? card.Busy / 100.0 : -1);
        AddMetric(metricsGrid, 2, "Temp", card.Temp >= 0 ? $"{card.Temp}°C" : "N/A", card.Temp >= 0 ? card.Temp / 100.0 : -1);
        AddMetric(metricsGrid, 3, "Watts", card.Watts >= 0 ? $"{card.Watts:F1}W" : "N/A", card.Watts >= 0 ? card.Watts / 300.0 : -1);
        AddMetric(metricsGrid, 4, "PID", attr.Pid, -1);

        inner.Children.Add(metricsGrid);

        // Task info
        if (!string.IsNullOrEmpty(attr.TaskName))
        {
            inner.Children.Add(MakeDivider());
            var taskText = new TextBlock
            {
                Text = $"Task: {attr.TaskName}",
                Foreground = TextSecondary,
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 0)
            };
            inner.Children.Add(taskText);
        }

        grid.Children.Add(inner);

        return new Border
        {
            Background = BgCard,
            CornerRadius = new CornerRadius(6),
            BorderBrush = DividerBrush,
            BorderThickness = new Thickness(1),
            Child = grid
        };
    }

    private static Border BuildBadge(string state)
    {
        var (bg, fg) = state?.ToLowerInvariant() switch
        {
            "running" or "active" => (AccentBlue, TextPrimary),
            "stopped" or "idle" => (new SolidColorBrush(Color.FromRgb(0x2A, 0x2E, 0x36)), TextSecondary),
            "stale" or "error" => (new SolidColorBrush(Color.FromRgb(0x8B, 0x1A, 0x1A)), Brushes.White),
            _ => (new SolidColorBrush(Color.FromRgb(0x2A, 0x2E, 0x36)), TextSecondary)
        };

        return new Border
        {
            Background = bg,
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 3, 8, 3),
            Child = new TextBlock { Text = state ?? "Unknown", Foreground = fg, FontSize = 11 }
        };
    }

    private static void AddMetric(Grid grid, int col, string label, string value, double fraction)
    {
        var sp = new StackPanel { Margin = new Thickness(4, 6, 4, 6) };

        sp.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = TextSecondary,
            FontSize = 10,
            Margin = new Thickness(0, 0, 0, 2)
        });

        sp.Children.Add(new TextBlock
        {
            Text = value,
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeights.Medium
        });

        if (fraction >= 0)
        {
            var barBorder = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2E, 0x36)),
                Margin = new Thickness(0, 4, 0, 0)
            };
            var barFill = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = AccentBlue,
                Width = Math.Clamp(fraction, 0, 1) * 80 // approximate width
            };
            barBorder.Child = barFill;
            sp.Children.Add(barBorder);
        }

        Grid.SetColumn(sp, col);
        grid.Children.Add(sp);
    }

    private static Separator MakeDivider() => new()
    {
        Background = DividerBrush,
        Height = 1,
        Margin = new Thickness(0, 6, 0, 6)
    };

    private static string FormatVram(int used, int total)
    {
        if (total <= 0) return "N/A";
        return $"{used}/{total} MiB";
    }
}
