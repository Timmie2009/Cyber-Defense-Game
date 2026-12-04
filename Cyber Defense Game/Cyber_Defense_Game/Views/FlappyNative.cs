using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace Cyber_Defense_Game.Views;

// Small native version for platforms that cannot host the browser game.
public sealed class FlappyNative : Control
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Random _random = new();
    private double _bird = .5, _velocity, _pipe = 1.15, _gap = .5;
    private int _score;
    private bool _playing, _scored;
    private DateTime _last;

    public FlappyNative()
    {
        Focusable = true;
        _timer.Tick += Tick;
        _last = DateTime.UtcNow;
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        Flap();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Space || e.Key == Key.Up) { Flap(); e.Handled = true; }
    }

    private void Flap()
    {
        if (!_playing) { _bird = .5; _pipe = 1.15; _score = 0; _scored = false; _playing = true; }
        _velocity = -.65;
    }

    private void Tick(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        double dt = Math.Min((now - _last).TotalSeconds, .05);
        _last = now;
        if (_playing)
        {
            _velocity += 1.8 * dt;
            _bird += _velocity * dt;
            _pipe -= .38 * dt;
            if (!_scored && _pipe + .12 < .25) { _score++; _scored = true; }
            if (_pipe < -.15) { _pipe = 1.1; _gap = .32 + _random.NextDouble() * .36; _scored = false; }
            if (_bird < .025 || _bird > .975 || (_pipe < .29 && _pipe + .12 > .21 && Math.Abs(_bird - _gap) > .16)) _playing = false;
        }
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 0 || h <= 0) return;
        context.FillRectangle(Brushes.SkyBlue, new Rect(0, 0, w, h));
        context.FillRectangle(Brushes.ForestGreen, new Rect(_pipe * w, 0, .12 * w, Math.Max(0, (_gap - .19) * h)));
        context.FillRectangle(Brushes.ForestGreen, new Rect(_pipe * w, (_gap + .19) * h, .12 * w, Math.Max(0, (1 - _gap - .19) * h)));
        context.DrawEllipse(Brushes.Gold, new Pen(Brushes.DarkOrange, 2), new Point(.25 * w, _bird * h), Math.Max(8, w * .035), Math.Max(8, w * .035));
        var text = new FormattedText(_playing ? $"Score: {_score}" : $"Score: {_score} — tik of druk op spatie", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 20, Brushes.White);
        context.DrawText(text, new Point(12, 12));
    }
}
