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
    private const string AdminPassword = "Ticci_Panda";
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
        string? qrCode = BrowserInput.GetLobbyCodeFromUrl();
        if (qrCode != null && qrCode.Length == 6 && System.Linq.Enumerable.All(qrCode, char.IsAsciiDigit))
        {
            GameConnection.IsHost = false;
            GameConnection.PendingJoinCode = qrCode;
            ContentHost.Content = new JoinView(this);
        }
        else
        {
            ShowMenu();
        }
        Loaded += MainView_Loaded;
    }

    internal static void HandleMobileSetText(string fullText)
    {
        if (_focusedTextBox == null || !_focusedTextBox.IsEnabled || _focusedTextBox.IsReadOnly)
            return;

        if (_focusedTextBox.Text != fullText)
        {
            _focusedTextBox.Text = fullText;
            _focusedTextBox.CaretIndex = fullText.Length;
        }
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

    private async void MainView_Loaded(object? sender, RoutedEventArgs e)
    {
        Loaded -= MainView_Loaded;

        try
        {
            await GameConnection.ConnectAsync("https://cyberquiz.tail9822f1.ts.net");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Initial SignalR connect warning: {ex}");
        }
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

    private void CheckAdminPassword()
    {
        string entered = AdminPasswordBox.Text?.Trim() ?? string.Empty;

        if (entered == AdminPassword)
        {
            EnteredAdminPassword = entered;
            PasswordOverlay.IsVisible = false;
            PasswordErrorText.IsVisible = false;
            ContentHost.Content = new CreateQuestionView(this);
        }
        else
        {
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
    [SupportedOSPlatform("browser")]
    [JSExport]
    public static void OnNativeJoinInput(string kind, string value) => JoinView.SetMobileJoinField(kind, value);

    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.updateMobileJoinField")]
    public static partial void UpdateMobileJoinField(string kind, double x, double y, double width, double height, double viewWidth, double viewHeight, bool visible, bool enabled, string value);

    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.removeMobileJoinFields")]
    public static partial void RemoveMobileJoinFields();

    [SupportedOSPlatform("browser")]
    [JSExport]
    public static void OnMobileSetText(string fullText)
    {
        MainView.HandleMobileSetText(fullText);
    }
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
    [JSImport("globalThis.prompt")]
    private static partial string? Prompt(string message, string defaultValue);

    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.getLobbyCodeFromUrl")]
    private static partial string? GetQueryCode();

    [SupportedOSPlatform("browser")]
    [JSImport("globalThis.scanLobbyQrCode")]
    private static partial Task<string?> ScanQrJs();
}
