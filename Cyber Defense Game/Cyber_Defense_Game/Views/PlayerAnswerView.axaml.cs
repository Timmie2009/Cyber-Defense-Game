using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System;

namespace Cyber_Defense_Game.Views;

public partial class PlayerAnswerView : UserControl
{
    private readonly MainView? _main;
    private bool _hasAnswered;
    private int _selectedAnswerIndex = -1;
    private int _imageGeneration;

    public PlayerAnswerView()
    {
        InitializeComponent();

        SizeChanged += (_, e) => UpdateGridOrientation(e.NewSize.Width, e.NewSize.Height);
    }

    public PlayerAnswerView(MainView main) : this() => _main = main;

    private void UpdateGridOrientation(double width, double height)
    {
        if (width <= 0 || height <= 0) return;

        bool isPortrait = height > width;
        AnswerGrid.Rows = isPortrait ? 4 : 2;
        AnswerGrid.Columns = isPortrait ? 1 : 2;
    }

    private void ResetButtons()
    {
        Button[] buttons = { RedButton, GreenButton, BlueButton, WhiteButton };
        foreach (var btn in buttons)
        {
            btn.IsEnabled = true;
            btn.Opacity = 1.0;
        }
    }

    private void ApplyEliminatedOption(int wrongIndex)
    {
        Button[] buttons = { RedButton, GreenButton, BlueButton, WhiteButton };
        if (wrongIndex >= 0 && wrongIndex < buttons.Length)
        {
            buttons[wrongIndex].IsEnabled = false;
            buttons[wrongIndex].Opacity = 0.2;
            StatusText.Text = "Threat Scanner removed 1 wrong answer!";
        }
    }

    private void OnQuestionLoaded(string questionName)
    {
        var q = QuestionStore.GetByName(questionName);

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _imageGeneration++;
            _hasAnswered = false;
            _selectedAnswerIndex = -1;
            SelectedImage.IsVisible = false;
            SelectedImage.Source = null;
            ResetButtons();
            AnswerGrid.IsVisible = true;
            StatusText.Text = $"[{q.Difficulty}] {q.Title} - Pick an answer!";

            if (UpgradeStore.EliminatedOptionIndex >= 0)
            {
                ApplyEliminatedOption(UpgradeStore.EliminatedOptionIndex);
            }
        });
    }

    private void OnOptionEliminated(int wrongIndex)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ApplyEliminatedOption(wrongIndex));
    }

    private void OnRoundEnded()
    {
        var current = QuestionStore.GetCurrentQuestion();
        bool isCorrect = _hasAnswered && _selectedAnswerIndex == current.CorrectIndex;

        string resultAsset = isCorrect
            ? "avares://Cyber_Defense_Game/Assets/Goed%20quizstickers.png"
            : "avares://Cyber_Defense_Game/Assets/Fout%20quizstickers.png";

        Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
        {
            int generation = ++_imageGeneration;
            try
            {
                AnswerGrid.IsVisible = false;
                StatusText.Text = isCorrect
                    ? "Correct! 🎉"
                    : _hasAnswered ? "Wrong! ❌" : "Time's up! ❌";
                using var stream = OperatingSystem.IsBrowser()
                    ? new System.IO.MemoryStream(await new System.Net.Http.HttpClient().GetByteArrayAsync(new Uri(new Uri(BrowserFlappy.PageUrl()), "result-images/" + (isCorrect ? "Goed%20quizstickers.png" : "Fout%20quizstickers.png"))))
                    : AssetLoader.Open(new Uri(resultAsset));
                var bitmap = new Bitmap(stream);
                if (generation != _imageGeneration) { bitmap.Dispose(); return; }
                SelectedImage.Source = bitmap;
                SelectedImage.IsVisible = true;
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Image load failed: {ex.Message}";
            }
        });
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        QuestionStore.QuestionLoaded -= OnQuestionLoaded;
        QuestionStore.QuestionLoaded += OnQuestionLoaded;

        GameConnection.OptionEliminated -= OnOptionEliminated;
        GameConnection.OptionEliminated += OnOptionEliminated;

        GameConnection.RoundEnded -= OnRoundEnded;
        GameConnection.RoundEnded += OnRoundEnded;

        UpdateGridOrientation(Bounds.Width, Bounds.Height);
        ResetButtons();
        var current = QuestionStore.GetCurrentQuestion();
        StatusText.Text = $"[{current.Difficulty}] {current.Title} - Pick an answer!";

        if (UpgradeStore.EliminatedOptionIndex >= 0)
        {
            ApplyEliminatedOption(UpgradeStore.EliminatedOptionIndex);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _imageGeneration++;
        QuestionStore.QuestionLoaded -= OnQuestionLoaded;
        GameConnection.OptionEliminated -= OnOptionEliminated;
        GameConnection.RoundEnded -= OnRoundEnded;
        base.OnDetachedFromVisualTree(e);
    }

    private void Red_Click(object? sender, RoutedEventArgs e) =>
        SendAnswer(0, "Red", "avares://Cyber_Defense_Game/Assets/Rood.png");

    private void Green_Click(object? sender, RoutedEventArgs e) =>
        SendAnswer(1, "Green", "avares://Cyber_Defense_Game/Assets/Groen.png");

    private void Blue_Click(object? sender, RoutedEventArgs e) =>
        SendAnswer(2, "Blue", "avares://Cyber_Defense_Game/Assets/Blauw.png");

    private void White_Click(object? sender, RoutedEventArgs e) =>
        SendAnswer(3, "White", "avares://Cyber_Defense_Game/Assets/Wit.png");

    private async void SendAnswer(int index, string label, string assetPath)
    {
        if (_hasAnswered) return;
        _hasAnswered = true;
        _selectedAnswerIndex = index;

        try
        {
            await GameConnection.SubmitAnswerAsync(index);

            using var stream = AssetLoader.Open(new Uri(assetPath));
            SelectedImage.Source = new Bitmap(stream);
            AnswerGrid.IsVisible = false;
            SelectedImage.IsVisible = true;

            StatusText.Text = $"You picked {label}! Waiting for other players...";
        }
        catch (Exception ex)
        {
            _hasAnswered = false;
            _selectedAnswerIndex = -1;
            StatusText.Text = $"Error: {ex.Message}";
        }
    }
}
