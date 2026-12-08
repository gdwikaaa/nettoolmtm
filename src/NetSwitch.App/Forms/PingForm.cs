using NetSwitch.App.Controllers;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Forms;

/// <summary>
/// Ping window. Thin: buttons call PingController; results arrive via IProgress and are added to the table.
/// The window never freezes because pinging is awaited, not blocked on.
/// </summary>
public partial class PingForm : Form
{
    private const int MaxRows = 1000; // keeps memory flat during a long continuous ping

    private readonly PingController _controller;
    private int _rowNumber;

    public PingForm(PingController controller, string? initialHost)
    {
        _controller = controller;
        BuildLayout();

        _hostTextBox.Text = initialHost ?? "";

        _startButton.Click += async (_, _) => await StartAsync();
        _stopButton.Click += (_, _) => _controller.Stop();
        _clearButton.Click += (_, _) => ClearResults();
        _continuousCheckBox.CheckedChanged += (_, _) => _countNumeric.Enabled = !_continuousCheckBox.Checked;
        FormClosing += (_, _) => _controller.Stop(); // closing the window also stops a running ping
    }

    private async Task StartAsync()
    {
        string? error = PingController.ValidateHost(_hostTextBox.Text);
        if (error is not null)
        {
            MessageBox.Show(this, error, "Ping", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _hostTextBox.Focus();
            return;
        }

        ClearResults();
        SetRunning(true);
        try
        {
            // Progress<T> remembers the UI thread and calls AddResult there.
            var progress = new Progress<PingResult>(AddResult);
            await _controller.RunAsync(
                _hostTextBox.Text, _continuousCheckBox.Checked, (int)_countNumeric.Value, (int)_timeoutNumeric.Value, progress);
        }
        finally
        {
            if (!IsDisposed)
            {
                SetRunning(false);
            }
        }
    }

    private void AddResult(PingResult result)
    {
        if (IsDisposed)
        {
            return;
        }

        _rowNumber++;
        var row = new ListViewItem(
        [
            _rowNumber.ToString(),
            result.Timestamp.ToString("HH:mm:ss"),
            result.Host,
            PingController.FormatStatus(result),
            PingController.FormatRoundtrip(result),
            result.Ttl?.ToString() ?? "",
            result.ReplyAddress ?? "",
        ]);
        if (result.Status != PingStatus.Success)
        {
            row.BackColor = Color.MistyRose;
            row.ToolTipText = PingController.FormatStatus(result);
        }

        _resultsListView.BeginUpdate();
        _resultsListView.Items.Add(row);
        while (_resultsListView.Items.Count > MaxRows)
        {
            _resultsListView.Items.RemoveAt(0);
        }
        _resultsListView.EndUpdate();
        row.EnsureVisible(); // auto-scroll to the newest row

        _statisticsLabel.Text = _controller.Statistics.Format();
    }

    private void ClearResults()
    {
        _rowNumber = 0;
        _resultsListView.Items.Clear();
        _statisticsLabel.Text = "Belum ada ping.";
    }

    private void SetRunning(bool running)
    {
        _startButton.Enabled = !running;
        _stopButton.Enabled = running;
        _clearButton.Enabled = !running;
        _hostTextBox.ReadOnly = running;
        _countNumeric.Enabled = !running && !_continuousCheckBox.Checked;
        _continuousCheckBox.Enabled = !running;
        _timeoutNumeric.Enabled = !running;
    }
}
