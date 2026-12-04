using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using System;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Threading.Tasks;

namespace Cyber_Defense_Game.Views;

public partial class MainView : UserControl
{
    private const string AdminPassword = "cyber2026";
    public static string EnteredAdminPassword { get; private set; } = string.Empty;
    private static TextBox? _focusedTextBox;

    static MainView()
    {
        Button.ClickEvent.AddClassHandler<Button>((_, _) =>
            BrowserMusic.PlayEffectSafe("ui_click"));

        InputElement.PointerEnteredEvent.AddClassHandler<Button>((_, e) =>
        {
            if (e.Pointer.Type == PointerType.Mouse)
                BrowserMusic.PlayEffectSafe("ui_hover");
        });

        InputElement.GotFocusEvent.AddClassHandler<TextBox>((tb, _) =>
        {
            _focusedTextBox = tb;
        });

        InputElement.LostFocusEvent.AddClassHandler<TextBox>((tb, _) =>
        {
            if (_focusedTextBox == tb)
                _focusedTextBox = null;
        });
    }

    public MainView()
    {
        InitializeComponent();
        ShowMenu();
    }

    internal static void HandleMobileInputText(string text)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (_focusedTextBox == null || !_focusedTextBox.IsEnabled || _focusedTextBox.IsReadOnly)
                return;

            string current = _focusedTextBox.Text ?? string.Empty;
            int caret = Math.Clamp(_focusedTextBox.CaretIndex, 0, current.Length);
            _focusedTextBox.Text = current.Insert(caret, text);
            _focusedTextBox.CaretIndex = caret + text.Length;
        });
    }

    internal static void HandleMobileBackspace()
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (_focusedTextBox == null || !_focusedTextBox.IsEnabled || _focusedTextBox.IsReadOnly)
                return;

            string current = _focusedTextBox.Text ?? string.Empty;
            int caret = Math.Clamp(_focusedTextBox.CaretIndex, 0, current.Length);
            if (caret > 0 && current.Length > 0)
            {
                _focusedTextBox.Text = current.Remove(caret - 1, 1);
                _focusedTextBox.CaretIndex = caret - 1;
            }
        });
    }

    private void OnGameStarted()
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            bool startingFromHostLobby = ContentHost.Content is HostView;
            ShowCountdown();
            if (startingFromHostLobby)
                BrowserMusic.PlayEffectSafe("game_start");
        });
    }

    private void OnUpgradePhaseStarted()
    {
        if (!GameConnection.IsHost)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(ShowUpgradeVote);
        }
    }

    private void OnQuestionLoaded(string _)
    {
        if (!GameConnection.IsHost)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (ContentHost.Content is PlayerUpgradeView)
                {
                    ShowGame();
                }
            });
        }
    }

    private void OnGameOverReceived(int _)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(ShowGameOver);
    }

    private void OnVictoryReceived(int finalScore, int livesLeft)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(ShowVictory);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        GameConnection.GameStarted -= OnGameStarted;
        GameConnection.GameStarted += OnGameStarted;

        UpgradeStore.UpgradePhaseStarted -= OnUpgradePhaseStarted;
        UpgradeStore.UpgradePhaseStarted += OnUpgradePhaseStarted;

        QuestionStore.QuestionLoaded -= OnQuestionLoaded;
        QuestionStore.QuestionLoaded += OnQuestionLoaded;

        GameConnection.GameOverReceived -= OnGameOverReceived;
        GameConnection.GameOverReceived += OnGameOverReceived;

        GameConnection.VictoryReceived -= OnVictoryReceived;
        GameConnection.VictoryReceived += OnVictoryReceived;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        GameConnection.GameStarted -= OnGameStarted;
        UpgradeStore.UpgradePhaseStarted -= OnUpgradePhaseStarted;
        QuestionStore.QuestionLoaded -= OnQuestionLoaded;
        GameConnection.GameOverReceived -= OnGameOverReceived;
        GameConnection.VictoryReceived -= OnVictoryReceived;
        base.OnDetachedFromVisualTree(e);
    }

    public void ShowCountdown()
    {
        ContentHost.Content = new CountdownView(this);
    }

    public void ShowUpgradeVote()
    {
        if (GameConnection.IsHost)
            ContentHost.Content = new HostUpgradeView(this);
        else
            ContentHost.Content = new PlayerUpgradeView(this);
    }

    public void ShowGameOver()
    {
        if (ContentHost.Content is GameOverView)
            return;

        ContentHost.Content = new GameOverView(this);
        BrowserMusic.PlayEffectSafe("game_over_breach");
    }

    public void ShowVictory()
    {
        ContentHost.Content = new VictoryView(this);
    }

    public void ShowMenu()
    {
        BrowserMusic.StopSafe();
        UpgradeStore.ResetGame();
        PasswordOverlay.IsVisible = false;

        var menu = new MenuView();

        menu.HostClicked += (_, _) =>
        {
            GameConnection.IsHost = true;
            BrowserMusic.PlaySafe();
            ContentHost.Content = new HostView(this);
        };

        menu.JoinClicked += (_, _) =>
        {
            GameConnection.IsHost = false;
            ContentHost.Content = new JoinView(this);
        };

        menu.CreateQuestionClicked += (_, _) =>
        {
            AdminPasswordBox.Text = string.Empty;
            PasswordErrorText.IsVisible = false;
            PasswordOverlay.IsVisible = true;
            AdminPasswordBox.Focus();
        };

        ContentHost.Content = menu;
    }

    private void CancelPassword_Click(object? sender, RoutedEventArgs e)
    {
        PasswordOverlay.IsVisible = false;
        AdminPasswordBox.Text = string.Empty;
        PasswordErrorText.IsVisible = false;
    }

    private void ConfirmPassword_Click(object? sender, RoutedEventArgs e) => CheckAdminPassword();

    private void AdminPasswordBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            CheckAdminPassword();
        }
    }

    private async void CheckAdminPassword()
    {
        string entered = AdminPasswordBox.Text?.Trim() ?? string.Empty;

        if (entered == AdminPassword)
        {
            try
            {
                await GameConnection.ConnectAsync(GameConnection.DefaultServerUrl);
            }
            catch (Exception ex)
            {
                PasswordErrorText.Text = $"Verbinding mislukt: {ex.Message}";
                PasswordErrorText.IsVisible = true;
                return;
            }
            EnteredAdminPassword = entered;
            PasswordOverlay.IsVisible = false;
            PasswordErrorText.IsVisible = false;
            ContentHost.Content = new CreateQuestionView(this);
        }
        else
        {
            PasswordErrorText.Text = "Onjuist wachtwoord!";
            PasswordErrorText.IsVisible = true;
            AdminPasswordBox.Text = string.Empty;
            AdminPasswordBox.Focus();
        }
    }

    public void ShowGame()
    {
        if (GameConnection.IsHost)
        {
            if (ContentHost.Content is HostUpgradeView)
                BrowserMusic.PlayEffectSafe("whoosh");
            ContentHost.Content = new HostQuestionView(this);
        }
        else
            ContentHost.Content = new PlayerAnswerView(this);
    }
}

public static partial class BrowserFlappy
{
    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.getCyberPageUrl")]
    public static partial string PageUrl();
    public static void OpenSafe() { if (OperatingSystem.IsBrowser()) Open(); }
    public static void CloseSafe() { if (OperatingSystem.IsBrowser()) Close(); }

    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.openFlappyFeather")]
    private static partial void Open();

    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.closeFlappyFeather")]
    private static partial void Close();
}

public static partial class BrowserMusic
{
    public static void PlayEffectSafe(string effect)
    {
        if (OperatingSystem.IsBrowser() && GameConnection.IsHost)
            PlayEffect(effect);
    }

    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.playLobbyEffect")]
    private static partial void PlayEffect(string effect);

    public static void PlaySafe()
    {
        if (OperatingSystem.IsBrowser())
        {
            Play();
        }
    }

    public static void PlayDifficultySafe(string difficulty)
    {
        if (OperatingSystem.IsBrowser())
        {
            PlayDifficulty(difficulty);
        }
    }

    public static void StopSafe()
    {
        if (OperatingSystem.IsBrowser())
        {
            Stop();
        }
    }

    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.playHostMusic")]
    private static partial void Play();

    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.playDifficultyMusic")]
    private static partial void PlayDifficulty(string difficulty);

    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.stopHostMusic")]
    private static partial void Stop();
}

public static partial class BrowserInput
{
    public static string? AskName(string message, string defaultValue = "")
    {
        if (OperatingSystem.IsBrowser())
        {
            return Prompt(message, defaultValue);
        }
        return null;
    }

    public static string? GetLobbyCodeFromUrl()
    {
        if (OperatingSystem.IsBrowser())
        {
            return GetQueryCode();
        }
        return null;
    }

    public static Task<string?> ScanQrCodeAsync()
    {
        if (OperatingSystem.IsBrowser())
        {
            return ScanQrJs();
        }
        return Task.FromResult<string?>(null);
    }

    [SupportedOSPlatform("browser")]
    [JSExport]

public static void OnMobileInputText(string text)
    {
        MainView.HandleMobileInputText(text);
    }
    [SupportedOSPlatform("browser")]
    [JSExport]
    public static void OnMobileBackspace()
    {
        MainView.HandleMobileBackspace();
    }
    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.prompt")]
    private static partial string? Prompt(string message, string defaultValue);
    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.getLobbyCodeFromUrl")]
    private static partial string? GetQueryCode();
    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.scanLobbyQrCode")]
    private static partial Task<string?> ScanQrJs();
}
