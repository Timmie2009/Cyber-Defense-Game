using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cyber_Defense_Game.Views;

public partial class HostQuestionView : UserControl
{
    private readonly MainView? _main;
    private readonly Dictionary<string, (string Name, int AnswerIndex)> _playerAnswers = new();
    private CancellationTokenSource? _timerCts;
    private TopLevel? _attachedTopLevel;
    private bool _timeUp;
    private bool _roundOverclockActive;
    private QuizQuestion _currentQuestion = QuestionStore.GetCurrentQuestion();

    public HostQuestionView()
    {
        InitializeComponent();

        SizeChanged += (_, e) => ApplyResponsiveLayout(e.NewSize.Width, e.NewSize.Height);

        Loaded += (_, _) =>
        {
            ApplyResponsiveLayout(Bounds.Width, Bounds.Height);
            _attachedTopLevel = TopLevel.GetTopLevel(this);
            _attachedTopLevel?.AddHandler(KeyDownEvent, OnHostKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        };

        Unloaded += (_, _) =>
        {
            _attachedTopLevel?.RemoveHandler(KeyDownEvent, OnHostKeyDown);
            _attachedTopLevel = null;
        };
    }
    private void ApplyResponsiveLayout(double width, double height)
    {
        if (width <= 0 || height <= 0) return;

        bool isPortrait = height > width;

        if (isPortrait)
        {
            RootScrollViewer.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
            RootDock.Margin = new Thickness(12);

            HeaderGrid.RowDefinitions = new RowDefinitions("Auto,Auto,Auto");

            Grid.SetRow(StatusBadge, 0);
            StatusBadge.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
            StatusBadge.Margin = new Thickness(0, 0, 0, 8);

            Grid.SetRow(QuestionBox, 1);
            QuestionBox.Margin = new Thickness(0, 0, 0, 8);
            QuestionBox.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;

            Grid.SetRow(NextQuestionButton, 2);
            NextQuestionButton.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;

            OptionsGrid.Rows = 4;
            OptionsGrid.Columns = 1;
            OptionsGrid.Margin = new Thickness(4);
        }
        else
        {
            RootScrollViewer.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
            RootDock.Margin = new Thickness(30);

            HeaderGrid.RowDefinitions = new RowDefinitions("Auto");

            Grid.SetRow(StatusBadge, 0);
            StatusBadge.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
            StatusBadge.Margin = new Thickness(0);

            Grid.SetRow(QuestionBox, 0);
            QuestionBox.Margin = new Thickness(290, 0, 290, 0);
            QuestionBox.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;

            Grid.SetRow(NextQuestionButton, 0);
            NextQuestionButton.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right;

            OptionsGrid.Rows = 2;
            OptionsGrid.Columns = 2;
            OptionsGrid.Margin = new Thickness(20, 5, 20, 5);
        }
    }

    public HostQuestionView(MainView main) : this() => _main = main;

    private async void OnHostKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;

        if (!_timeUp)
        {
            _timeUp = true;
            _timerCts?.Cancel();

            int roundScore = _roundOverclockActive ? 200 : 100;
            UpgradeStore.TeamScore += roundScore;
            UpdateStatusBadge(false);

            try
            {
                await GameConnection.EndRoundAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"EndRound debug warning: {ex.Message}");
            }
        }

        NextQuestion_Click(this, new RoutedEventArgs());
    }

    private void OnAnswerReceived(string connectionId, string name, int answerIndex)
    {
        if (_timeUp) return;

        bool everyoneAnswered = false;

        lock (_playerAnswers)
        {
            _playerAnswers[connectionId] = (name, answerIndex);

            int totalPlayers = GameConnection.CurrentPlayers.Count;
            if (totalPlayers > 0 && _playerAnswers.Count >= totalPlayers)
            {
                everyoneAnswered = true;
            }
        }

        UpdateAnsweredCount();

        if (everyoneAnswered)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (_timeUp) return;
                _timerCts?.Cancel();
                FinishRound("Everyone answered!");
            });
        }
    }

    private void OnPlayersUpdated(List<string> _) => UpdateAnsweredCount();

    protected override async void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        GameConnection.AnswerReceived -= OnAnswerReceived;
        GameConnection.AnswerReceived += OnAnswerReceived;

        GameConnection.PlayersUpdated -= OnPlayersUpdated;
        GameConnection.PlayersUpdated += OnPlayersUpdated;

        UpgradeStore.EnsureGameQueue();

        if (UpgradeStore.GameQueue.Count > 0)
        {
            if (UpgradeStore.QuestionIndex >= UpgradeStore.GameQueue.Count)
                UpgradeStore.QuestionIndex = 0;

            string currentName = UpgradeStore.GameQueue[UpgradeStore.QuestionIndex].Title;
            QuestionStore.SetActiveQuestion(currentName);
            await SafeLoadQuestionAsync(currentName);
        }

        StartRound();
    }

    private async Task SafeLoadQuestionAsync(string questionName)
    {
        try
        {
            await GameConnection.LoadQuestionAsync(questionName);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"LoadQuestion warning: {ex.Message}");
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timerCts?.Cancel();
        BrowserMusic.StopSafe();
        GameConnection.AnswerReceived -= OnAnswerReceived;
        GameConnection.PlayersUpdated -= OnPlayersUpdated;
        base.OnDetachedFromVisualTree(e);
    }

    private static void SetOptionText(TextBlock target, string text)
    {
        target.Text = text;
        target.FontSize = text.Length switch
        {
            > 85 => 14,
            > 65 => 16,
            > 45 => 19,
            > 30 => 22,
            _ => 25
        };
    }

    private void UpdateStatusBadge(bool roundThreatScannerActive)
    {
        ScoreText.Text = $"Score: {UpgradeStore.TeamScore}";
        string hearts = new string('❤', Math.Max(0, UpgradeStore.TeamLives));
        LivesText.Text = $"Lives: {hearts} ({UpgradeStore.TeamLives}/3)";

        List<string> buffs = new();
        if (UpgradeStore.ExtraTimeRoundsLeft > 0)
            buffs.Add($"⏱ Extra Time ({UpgradeStore.ExtraTimeRoundsLeft} left)");
 
        if (_roundOverclockActive)
            buffs.Add($"⚡ Overclock 2.5x / 2x DMG ({UpgradeStore.OverclockRoundsLeft} left)");

        if (roundThreatScannerActive)
            buffs.Add($"🔍 Threat Scanner ({UpgradeStore.ThreatScannerRoundsLeft} left)");

        if (buffs.Count > 0)
        {
            ActiveBuffText.Text = string.Join(" | ", buffs);
            ActiveBuffText.IsVisible = true;
        }
        else
        {
            ActiveBuffText.IsVisible = false;
        }
    }

    private async void StartRound()
    {
        _currentQuestion = QuestionStore.GetCurrentQuestion();

        _roundOverclockActive = UpgradeStore.OverclockRoundsLeft > 0;
        if (_roundOverclockActive)
            UpgradeStore.OverclockRoundsLeft--;

        bool useThreatScanner = UpgradeStore.ThreatScannerRoundsLeft > 0;
        if (useThreatScanner)
            UpgradeStore.ThreatScannerRoundsLeft--;

        int roundSeconds = 30;
        if (UpgradeStore.ExtraTimeRoundsLeft > 0)
        {
            roundSeconds = 45;
            UpgradeStore.ExtraTimeRoundsLeft--;
        }

        UpdateStatusBadge(useThreatScanner);

        try
        {
            BrowserMusic.PlayDifficultySafe(_currentQuestion.Difficulty);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Music warning: {ex.Message}");
        }

        int questionNumber = UpgradeStore.QuestionIndex + 1;
        int totalInQueue = Math.Max(1, UpgradeStore.GameQueue.Count);
        string fullQuestionText = $"Q{questionNumber}/{totalInQueue} [{_currentQuestion.Difficulty}] {_currentQuestion.QuestionText}";
        QuestionTitleText.Text = fullQuestionText;
        QuestionTitleText.FontSize = fullQuestionText.Length switch
        {
            > 120 => 20,
            > 80 => 24,
            > 50 => 30,
            _ => 36
        };

        Control[] borders = { OptionABorder, OptionBBorder, OptionCBorder, OptionDBorder };
        foreach (var b in borders) b.Opacity = 1.0;

        TextBlock[] resultTexts = { OptionAResultText, OptionBResultText, OptionCResultText, OptionDResultText };
        foreach (var rt in resultTexts)
        {
            rt.Text = "";
            rt.IsVisible = false;
        }

        SetOptionText(OptionAText, $"A: {_currentQuestion.OptionA}");
        SetOptionText(OptionBText, $"B: {_currentQuestion.OptionB}");
        SetOptionText(OptionCText, $"C: {_currentQuestion.OptionC}");
        SetOptionText(OptionDText, $"D: {_currentQuestion.OptionD}");

        if (useThreatScanner)
        {
            var wrongIndices = Enumerable.Range(0, 4)
                .Where(i => i != _currentQuestion.CorrectIndex)
                .ToList();

            int eliminated = wrongIndices[Random.Shared.Next(wrongIndices.Count)];
            borders[eliminated].Opacity = 0.25;

            TextBlock[] texts = { OptionAText, OptionBText, OptionCText, OptionDText };
            texts[eliminated].Text += " (ELIMINATED)";

            try
            {
                await GameConnection.EliminateOptionAsync(eliminated);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"EliminateOption warning: {ex.Message}");
            }
        }

        lock (_playerAnswers)
        {
            _playerAnswers.Clear();
        }

        UpdateAnsweredCount();

        _timeUp = false;
        NextQuestionButton.IsVisible = false;

        _timerCts?.Cancel();
        _timerCts = new CancellationTokenSource();
        _ = RunCountdownAsync(roundSeconds, _timerCts.Token);
    }

    private async void NextQuestion_Click(object? sender, RoutedEventArgs e)
    {
        UpgradeStore.EnsureGameQueue();
        if (UpgradeStore.GameQueue.Count == 0) return;

        UpgradeStore.QuestionsPlayed++;
        UpgradeStore.QuestionIndex++;

        if (UpgradeStore.TeamLives <= 0)
        {
            try
            {
                await GameConnection.TriggerGameOverAsync(UpgradeStore.TeamScore);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"TriggerGameOver warning: {ex.Message}");
            }

            _main?.ShowGameOver();
            return;
        }

        if (UpgradeStore.QuestionIndex >= UpgradeStore.GameQueue.Count)
        {
            _timerCts?.Cancel();
            BrowserMusic.StopSafe();
            BrowserMusic.PlayEffectSafe("victory_fanfare");

            try
            {
                await GameConnection.TriggerVictoryAsync(UpgradeStore.TeamScore, UpgradeStore.TeamLives);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"TriggerVictory warning: {ex.Message}");
            }

            _main?.ShowVictory();
            return;
        }

        if (UpgradeStore.QuestionsPlayed % 5 == 0)
        {
            _main?.ShowUpgradeVote();
            return;
        }

        string nextName = UpgradeStore.GameQueue[UpgradeStore.QuestionIndex].Title;
        try
        {
            await GameConnection.LoadQuestionAsync(nextName);
            QuestionStore.SetActiveQuestion(nextName);
            StartRound();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"LoadQuestion failed: {ex}");
        }
    }
    private async Task RunCountdownAsync(int startSeconds, CancellationToken token)
    {
        try
        {
            for (int seconds = startSeconds; seconds > 0; seconds--)
            {
                if (token.IsCancellationRequested) return;
                TimerText.Text = $"Time left: {seconds}";
                await Task.Delay(1000, token);
            }
            if (token.IsCancellationRequested) return;
            FinishRound("Time's up!");
        }
        catch (TaskCanceledException) { }
    }
    private void UpdateAnsweredCount()
    {
        int answered;
        lock (_playerAnswers)
        {
            answered = _playerAnswers.Count;
        }
        int total = GameConnection.CurrentPlayers.Count;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        AnsweredCountText.Text = $"Answered: {answered} / {total}");
    }
    private async void FinishRound(string reason)
    {
        if (_timeUp) return;
        _timeUp = true;
        string[] options =
        {
$"A ({_currentQuestion.OptionA})",
$"B ({_currentQuestion.OptionB})",
$"C ({_currentQuestion.OptionC})",
$"D ({_currentQuestion.OptionD})"
};
        string correctLabel = _currentQuestion.CorrectIndex >= 0 && _currentQuestion.CorrectIndex < options.Length
        ? options[_currentQuestion.CorrectIndex]
        : "Unknown";
        TimerText.Text = $"{reason} Correct answer: {correctLabel}";
        RevealResults();
        try
        {
            await GameConnection.EndRoundAsync();
        }
        catch (Exception ex)
        {
            TimerText.Text = $"EndRound error: {ex.Message}";
        }
    }
    private void RevealResults()
    {
        int[] counts = new int[4];
        int totalVotes = 0;
        lock (_playerAnswers)
        {
            foreach (var entry in _playerAnswers.Values)
            {
                if (entry.AnswerIndex >= 0 && entry.AnswerIndex < 4)
                {
                    counts[entry.AnswerIndex]++;
                    totalVotes++;
                }
            }
        }

        int totalPlayers = GameConnection.CurrentPlayers.Count > 0
        ? GameConnection.CurrentPlayers.Count
        : totalVotes;
        int correctVotes = _currentQuestion.CorrectIndex >= 0 && _currentQuestion.CorrectIndex < 4
        ? counts[_currentQuestion.CorrectIndex]
        : 0;
        int roundScore = totalPlayers > 0
        ? (int)Math.Round((double)correctVotes / totalPlayers * 100)
        : 0;
        // Inside RevealResults():
        if (totalPlayers > 0 && roundScore < 50)
        {
            int damage = _roundOverclockActive ? 2 : 1;
            UpgradeStore.TeamLives = Math.Max(0, UpgradeStore.TeamLives - damage);
        }

        if (_roundOverclockActive)
        {
            roundScore = (int)Math.Round(roundScore * 2.5);
        }

        UpgradeStore.TeamScore += roundScore;
        UpdateStatusBadge(false);
        ScoreText.Text = $"Score: {UpgradeStore.TeamScore} (+{roundScore})";
        Control[] borders = { OptionABorder, OptionBBorder, OptionCBorder, OptionDBorder };
        TextBlock[] resultTexts = { OptionAResultText, OptionBResultText, OptionCResultText, OptionDResultText };
        for (int i = 0; i < 4; i++)
        {
            double percentage = totalVotes > 0
            ? Math.Round((double)counts[i] / totalVotes * 100, 1)
            : 0;
            bool isCorrect = i == _currentQuestion.CorrectIndex;
            borders[i].Opacity = isCorrect ? 1.0 : 0.35;
            resultTexts[i].Text = isCorrect
            ? $"{percentage}% ({counts[i]} votes) ✅"
            : $"{percentage}% ({counts[i]} votes)";
            resultTexts[i].Foreground = isCorrect
            ? Avalonia.Media.Brushes.LightGreen
            : Avalonia.Media.Brushes.Gold;
            resultTexts[i].IsVisible = true;
        }
        NextQuestionButton.IsVisible = true;
    }
}