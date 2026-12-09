using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using System;

namespace Cyber_Defense_Game.Views;

public partial class PlayerUpgradeView : UserControl
{
    private readonly MainView? _main;
    private bool _hasVoted;

    public PlayerUpgradeView()
    {
        InitializeComponent();

        SizeChanged += (_, e) => UpdateGridLayout(e.NewSize.Width, e.NewSize.Height);
    }

    public PlayerUpgradeView(MainView main) : this() => _main = main;

    private void UpdateGridLayout(double width, double height)
    {
        if (width <= 0 || height <= 0) return;

        int visibleCount = 1; // SkipButton is always visible
        if (Option1Button.IsVisible) visibleCount++;
        if (Option2Button.IsVisible) visibleCount++;

        bool isPortrait = height > width;
        UpgradeGrid.Rows = isPortrait ? visibleCount : 1;
        UpgradeGrid.Columns = isPortrait ? 1 : visibleCount;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _hasVoted = false;

        if (UpgradeStore.Option1 != null)
        {
            Option1Button.IsVisible = true;
            Option1Text.Text = $"{UpgradeStore.Option1.Name} ({UpgradeStore.Option1.Cost} pts)";
        }
        else
        {
            Option1Button.IsVisible = false;
        }

        if (UpgradeStore.Option2 != null)
        {
            Option2Button.IsVisible = true;
            Option2Text.Text = $"{UpgradeStore.Option2.Name} ({UpgradeStore.Option2.Cost} pts)";
        }
        else
        {
            Option2Button.IsVisible = false;
        }

        StatusText.Text = "Vote for an upgrade or skip to save score!";
        UpdateGridLayout(Bounds.Width, Bounds.Height);
    }

    private void Option1_Click(object? sender, RoutedEventArgs e)
    {
        if (UpgradeStore.Option1 != null)
            SendVote(0, UpgradeStore.Option1.Name);
    }

    private void Option2_Click(object? sender, RoutedEventArgs e)
    {
        if (UpgradeStore.Option2 != null)
            SendVote(1, UpgradeStore.Option2.Name);
    }

    private void Skip_Click(object? sender, RoutedEventArgs e) =>
        SendVote(2, "Skip (Save Score)");

    private async void SendVote(int choiceIndex, string label)
    {
        if (_hasVoted) return;
        _hasVoted = true;

        try
        {
            await GameConnection.SubmitUpgradeVoteAsync(choiceIndex);
            StatusText.Text = $"You voted for {label}! Waiting for host...";
        }
        catch (Exception ex)
        {
            _hasVoted = false;
            StatusText.Text = $"Error: {ex.Message}";
        }
    }
}
