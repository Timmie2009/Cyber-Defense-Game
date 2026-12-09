using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using System;

namespace Cyber_Defense_Game.Views;

public partial class MenuView : UserControl
{
    public event EventHandler? HostClicked;
    public event EventHandler? JoinClicked;
    public event EventHandler? CreateQuestionClicked;

    public MenuView()
    {
        InitializeComponent();

        SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width <= 0 || e.NewSize.Height <= 0) return;

            bool isPortrait = e.NewSize.Height > e.NewSize.Width;
            MenuStack.Orientation = isPortrait ? Orientation.Vertical : Orientation.Horizontal;
            MenuStack.Spacing = isPortrait ? 18 : 24;
        };
    }

    private void Host_Click(object? sender, RoutedEventArgs e) => HostClicked?.Invoke(this, EventArgs.Empty);
    private void Join_Click(object? sender, RoutedEventArgs e) => JoinClicked?.Invoke(this, EventArgs.Empty);
    private void CreateQuestion_Click(object? sender, RoutedEventArgs e) => CreateQuestionClicked?.Invoke(this, EventArgs.Empty);
}
