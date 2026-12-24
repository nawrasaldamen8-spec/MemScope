using System.Windows;
using System.Windows.Threading;

namespace MemScope.PracticeTarget;

public partial class MainWindow : Window
{
    private readonly NativeMemoryRegion _region = new();
    private readonly DispatcherTimer _timer;

    public MainWindow()
    {
        InitializeComponent();
        PidText.Text = $"PID: {Environment.ProcessId} · Native VirtualAlloc Pages";
        ScoreAddrText.Text = $"VA: 0x{_region.ScoreAddress:X}";
        HealthAddrText.Text = $"VA: 0x{_region.HealthAddress:X}";

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => RefreshReadouts();
        _timer.Start();
        RefreshReadouts();
    }

    private void RefreshReadouts()
    {
        ScoreText.Text = _region.ReadScore().ToString();
        HealthText.Text = _region.ReadHealth().ToString();
        Utf8Text.Text = $"UTF-8  (0x{_region.Utf8Address:X}): {_region.ReadUtf8()}";
        Utf16Text.Text = $"UTF-16 (0x{_region.Utf16Address:X}): {_region.ReadUtf16()}";
        LockedText.Text = $"{_region.ReadLocked()}  (VA: 0x{_region.LockedAddress:X} · Locked)";
    }

    private void OnScoreMinus(object sender, RoutedEventArgs e) { _region.AddScore(-10); RefreshReadouts(); }
    private void OnScorePlus(object sender, RoutedEventArgs e) { _region.AddScore(10); RefreshReadouts(); }
    private void OnHealthMinus(object sender, RoutedEventArgs e) { _region.AddHealth(-5); RefreshReadouts(); }
    private void OnHealthPlus(object sender, RoutedEventArgs e) { _region.AddHealth(5); RefreshReadouts(); }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        _region.Dispose();
        base.OnClosed(e);
    }
}
