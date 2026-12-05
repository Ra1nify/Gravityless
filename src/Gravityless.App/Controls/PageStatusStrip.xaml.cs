using System.Windows;

namespace Gravityless.App.Controls;

/// <summary>Inline status strip; collapses entirely when idle.</summary>
public partial class PageStatusStrip
{
    public PageStatusStrip()
    {
        InitializeComponent();
    }

    public void ShowBusy(string text)
    {
        SetText(null, text);
    }

    /// <summary>Renders a "[current/total]" prefix when total is positive.</summary>
    public void ShowStep(int current, int total, string text)
    {
        SetText(total > 0 ? $"[{current}/{total}]" : null, text);
    }

    public void Clear()
    {
        MessageText.Text = string.Empty;
        Visibility = Visibility.Collapsed;
    }

    private void SetText(string? prefix, string text)
    {
        MessageText.Text = string.IsNullOrEmpty(prefix) ? text : $"{prefix} {text}";
        Visibility = Visibility.Visible;
    }
}
