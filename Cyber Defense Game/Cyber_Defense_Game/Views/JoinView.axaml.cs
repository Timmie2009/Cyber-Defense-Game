using Avalonia.Controls;
using Avalonia;
using Avalonia.Interactivity;
using System;
using System.Linq;
using System.Threading.Tasks;
using Cyber_Defense_Game.Helpers;

namespace Cyber_Defense_Game.Views;

public partial class JoinView : UserControl
{
    private static JoinView? _activeMobileJoin;
    private readonly MainView? _main;
    private string _enteredName = string.Empty;
    private string _enteredCode = string.Empty;

    public JoinView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => UpdateResponsiveLayout(e.NewSize.Width, e.NewSize.Height);

        if (!string.IsNullOrWhiteSpace(GameConnection.PendingJoinCode))
        {
            _enteredCode = GameConnection.PendingJoinCode;
            CodeInput.Text = _enteredCode;
            JoinCodePanel.IsVisible = false;
            StatusText.Text = $"Lobby {_enteredCode} selected. Enter your name to join.";
            GameConnection.PendingJoinCode = string.Empty;
        }

        CodeInput.TextChanged += (_, _) =>
        {
            string digitsOnly = new string((CodeInput.Text ?? string.Empty).Where(char.IsAsciiDigit).Take(6).ToArray());
            if (CodeInput.Text != digitsOnly)
            {
                CodeInput.Text = digitsOnly;
                CodeInput.CaretIndex = digitsOnly.Length;
            }
            _enteredCode = digitsOnly;
        }; ;

        NameInput.TextChanged += (_, _) => _enteredName = NameInput.Text ?? string.Empty;
        LayoutUpdated += (_, _) => UpdateMobileFields();
    }
    private void UpdateResponsiveLayout(double width, double height)
    {
        if (width <= 0 || height <= 0) return;

        bool isPortrait = height > width;

        if (isPortrait)
        {
            CodeGrid.Rows = 2;
            CodeGrid.Columns = 1;
            CodeInput.Margin = new Thickness(0, 0, 0, 10);
            ScanQrButton.Margin = new Thickness(0);

            LobbyControlsPanel.Rows = 3;
            LobbyControlsPanel.Columns = 1;
        }
        else
        {
            CodeGrid.Rows = 1;
            CodeGrid.Columns = 2;
            CodeInput.Margin = new Thickness(0, 0, 6, 0);
            ScanQrButton.Margin = new Thickness(6, 0, 0, 0);

            LobbyControlsPanel.Rows = 1;
            LobbyControlsPanel.Columns = 3;
        }
    }

    public JoinView(MainView main) : this() => _main = main;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (OperatingSystem.IsBrowser()) _activeMobileJoin = this;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (OperatingSystem.IsBrowser() && _activeMobileJoin == this)
        {
            _activeMobileJoin = null;
            BrowserInput.RemoveMobileJoinFields();
        }
        base.OnDetachedFromVisualTree(e);
    }

    internal static void SetMobileJoinField(string kind, string value)
    {
        var view = _activeMobileJoin;
        if (view == null) return;
        if (kind == "code" && view.CodeInput.IsEnabled)
        {
            string digits = new string(value.Where(char.IsAsciiDigit).Take(6).ToArray());
            view.CodeInput.Text = digits;
            view._enteredCode = digits;
        }
        else if (kind == "name" && view.NameInput.IsEnabled)
        {
            view.NameInput.Text = value;
            view._enteredName = value;
        }
    }

    private void UpdateMobileFields()
    {
        if (!OperatingSystem.IsBrowser() || _activeMobileJoin != this) return;
        var top = TopLevel.GetTopLevel(this);
        if (top == null || top.Bounds.Width <= 0 || top.Bounds.Height <= 0) return;
        UpdateMobileField("code", CodeInput, JoinCodePanel.IsVisible, top);
        UpdateMobileField("name", NameInput, NameInput.IsVisible, top);
    }

    private static void UpdateMobileField(string kind, TextBox field, bool visible, TopLevel top)
    {
        if (!OperatingSystem.IsBrowser()) return;
        var point = field.TranslatePoint(new Point(0, 0), top);
        if (!point.HasValue) return;
        BrowserInput.UpdateMobileJoinField(kind, point.Value.X, point.Value.Y, field.Bounds.Width, field.Bounds.Height,
            top.Bounds.Width, top.Bounds.Height, visible, field.IsEnabled, field.Text ?? string.Empty);
    }

    private async Task AutoJoinAfterQrAsync(string code)
    {
        if (string.IsNullOrWhiteSpace(_enteredName))
        {
            string? asked = BrowserInput.AskName("Enter your name to join the lobby:");
            if (!string.IsNullOrWhiteSpace(asked))
            {
                NameInput.Text = asked.Trim();
                _enteredName = asked.Trim();
            }
        }

        if (!string.IsNullOrWhiteSpace(_enteredName))
        {
            await SubmitJoinAsync(this, new RoutedEventArgs());
        }
        else
        {
            StatusText.Text = $"Lobby {code} scanned! Enter your name to join.";
            NameInput.Focus();
        }
    }

    private async void ScanQr_Click(object? sender, RoutedEventArgs e)
    {
        StatusText.Text = "Scan button pressed...";

        if (OperatingSystem.IsBrowser())
        {
            try
            {
                StatusText.Text = "Opening browser scanner...";
                string? scanned = await BrowserInput.ScanQrCodeAsync();
                if (!string.IsNullOrWhiteSpace(scanned))
                {
                    string code = ExtractSixDigitCode(scanned);
                    if (code.Length == 6)
                    {
                        CodeInput.Text = code;
                        _enteredCode = code;
                        await AutoJoinAfterQrAsync(code);
                    }
                    else
                    {
                        StatusText.Text = "QR code did not contain a valid 6-digit lobby code.";
                    }
                }
                else
                {
                    StatusText.Text = "QR scan cancelled.";
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Camera unavailable ({ex.Message}). Enter the 6-digit code manually.";
            }
        }
        else if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
        {
            try
            {
                StatusText.Text = "Requesting mobile permission...";
                bool hasPermission = await CameraHelper.RequestCameraPermissionAsync();

                StatusText.Text = "Opening scanner...";
                var options = new Plugin.Scanner.Options.BarcodeScanOptions
                {
                    Formats = Plugin.Scanner.Core.Models.Enums.BarcodeFormat.QR
                };
                var result = await Plugin.Scanner.Avalonia.BarcodeScanner.Default.ScanAsync(options, System.Threading.CancellationToken.None);

                if (result != null && !string.IsNullOrWhiteSpace(result.Value))
                {
                    string code = ExtractSixDigitCode(result.Value);
                    if (code.Length == 6)
                    {
                        CodeInput.Text = code;
                        _enteredCode = code;
                        await AutoJoinAfterQrAsync(code);
                    }
                    else
                    {
                        StatusText.Text = "QR code did not contain a valid 6-digit lobby code.";
                    }
                }
                else
                {
                    StatusText.Text = "QR scan cancelled.";
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Scanner error ({ex.Message}). Enter the 6-digit code manually.";
            }
        }
    }

    private static string ExtractSixDigitCode(string raw)
    {
        if (raw.Contains("code=", StringComparison.OrdinalIgnoreCase))
        {
            string afterCode = raw.Split("code=", StringSplitOptions.RemoveEmptyEntries).Last();
            string digits = new string(afterCode.TakeWhile(char.IsAsciiDigit).Take(6).ToArray());
            if (digits.Length == 6) return digits;
        }
        return new string(raw.Where(char.IsAsciiDigit).Take(6).ToArray());
    }

    private async void SubmitJoin_Click(object? sender, RoutedEventArgs e) =>
        await SubmitJoinAsync(sender, e);

    private async Task SubmitJoinAsync(object? sender, RoutedEventArgs e)
    {
        string code = (_enteredCode ?? CodeInput.Text ?? string.Empty).Trim();
        string name = (_enteredName ?? NameInput.Text ?? string.Empty).Trim();

        if (code.Length != 6)
        {
            StatusText.Text = "Please enter a valid 6-digit lobby code.";
            return;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            StatusText.Text = "Please enter your name.";
            return;
        }

        SubmitNameButton.IsEnabled = false;
        StatusText.Text = "Joining lobby...";

        try
        {
            await GameConnection.ConnectAsync(GameConnection.DefaultServerUrl);
            bool joined = await GameConnection.JoinLobbyAsync(code, name);
            if (!joined)
            {
                SubmitNameButton.IsEnabled = true;
                StatusText.Text = "Lobby not found or no longer active. Check the code and try again.";
                JoinCodePanel.IsVisible = true;
                return;
            }

            StatusText.Text = $"Joined lobby {code} as {name}! Waiting for host to start...";
            LobbyControlsPanel.IsVisible = true;
            CodeInput.IsEnabled = false;
            NameInput.IsEnabled = false;
            UpdateMobileFields();
        }
        catch (Exception ex)
        {
            SubmitNameButton.IsEnabled = true;
            StatusText.Text = $"Failed to join lobby: {ex.Message}";
        }
    }

    private async void Image1_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            await GameConnection.ChangeImageAsync(1);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Image error: {ex.Message}";
        }
    }

    private async void Image2_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            await GameConnection.ChangeImageAsync(2);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Image error: {ex.Message}";
        }
    }

    private async void Image3_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            await GameConnection.ChangeImageAsync(3);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Image error: {ex.Message}";
        }
    }

    private void Back_Click(object? sender, RoutedEventArgs e)
    {
        _main?.ShowMenu();
    }
}
