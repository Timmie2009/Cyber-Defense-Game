using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using System;
using System.Linq;
using System.Threading.Tasks;
using Cyber_Defense_Game.Helpers;

namespace Cyber_Defense_Game.Views;

public partial class JoinView : UserControl
{
    private readonly MainView? _main;
    private string _enteredName = string.Empty;
    private string _enteredCode = string.Empty;

    public JoinView()
    {
        InitializeComponent();
        CodeInput.AddHandler(PointerPressedEvent, MobileCodeInput, RoutingStrategies.Tunnel);
        NameInput.AddHandler(PointerPressedEvent, MobileNameInput, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) => CloseFlappy();

        if (!string.IsNullOrWhiteSpace(GameConnection.PendingJoinCode))
        {
            _enteredCode = GameConnection.PendingJoinCode;
            CodeInput.Text = _enteredCode;
            StatusText.Text = $"Lobby code {_enteredCode} loaded from QR code!";
            GameConnection.PendingJoinCode = string.Empty;
            _ = AutoJoinAfterQrAsync(_enteredCode);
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
        };

        NameInput.TextChanged += (_, _) => _enteredName = NameInput.Text ?? string.Empty;
    }

    public JoinView(MainView main) : this() => _main = main;

    private async void MobileCodeInput(object? sender, PointerPressedEventArgs e)
    {
        if (!OperatingSystem.IsBrowser() || e.Pointer.Type != PointerType.Touch || !CodeInput.IsEnabled) return;
        e.Handled = true;
        string? value = await BrowserInput.MobileEntryAsync("code", CodeInput.Text ?? "");
        if (value != null)
        {
            string digits = new string(value.Where(char.IsAsciiDigit).Take(6).ToArray());
            CodeInput.Text = digits;
            _enteredCode = digits;
        }
    }

    private async void MobileNameInput(object? sender, PointerPressedEventArgs e)
    {
        if (!OperatingSystem.IsBrowser() || e.Pointer.Type != PointerType.Touch || !NameInput.IsEnabled) return;
        e.Handled = true;
        string? value = await BrowserInput.MobileEntryAsync("name", NameInput.Text ?? "");
        if (value != null)
        {
            NameInput.Text = value;
            _enteredName = value;
        }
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
                StatusText.Text = "Lobby niet gevonden of niet meer actief. Controleer de code en probeer opnieuw.";
                return;
            }

            StatusText.Text = $"Joined lobby {code} as {name}! Waiting for host to start...";
            JoinCodePanel.IsVisible = false;
            NameInput.IsVisible = false;
            SubmitNameButton.IsVisible = false;
            LobbyControlsPanel.IsVisible = true;
            FlappyButton.IsVisible = true;
            CodeInput.IsEnabled = false;
            NameInput.IsEnabled = false;
        }
        catch (Exception ex)
        {
            SubmitNameButton.IsEnabled = true;
            StatusText.Text = $"Failed to join lobby: {ex.Message}";
        }
    }

    private async void ImageSelection_Changed(object? sender, SelectionChangedEventArgs e)
    {
        try
        {
            if (sender is ComboBox box && box.SelectedIndex >= 0)
                await GameConnection.ChangeImageAsync(box.SelectedIndex + 1);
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

    private void Flappy_Click(object? sender, RoutedEventArgs e)
    {
        if (OperatingSystem.IsBrowser()) BrowserFlappy.OpenSafe();
        else
        {
            FlappyHost.Content = new FlappyNative();
            FlappyPanel.IsVisible = true;
        }
    }

    private void CloseFlappy_Click(object? sender, RoutedEventArgs e) => CloseFlappy();
    private void CloseFlappy()
    {
        BrowserFlappy.CloseSafe();
        if (FlappyHost.Content is FlappyNative game) game.Stop();
        FlappyHost.Content = null;
        FlappyPanel.IsVisible = false;
    }
}
