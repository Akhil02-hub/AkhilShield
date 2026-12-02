using System.Drawing;
using System.Windows.Forms;
using AkhilShield.Core.Models;
using AkhilShield.Core.Security;

namespace AkhilShield.Desktop;

public sealed class PrivateWindow : Form
{
    private readonly ScreenProtectionService _screenService;
    private readonly Label _statusLabel;
    private readonly TextBox _scratchBox;

    public ScreenProtectionState LastState { get; private set; } = new();

    public PrivateWindow(ScreenProtectionService screenService)
    {
        _screenService = screenService;

        Text = "Akhil Shield — Private Capture-Protected Window";
        Size = new Size(680, 440);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 19, 29);
        ForeColor = Color.FromArgb(241, 245, 249);
        Font = new Font("Segoe UI", 10f);

        var header = new Label
        {
            Dock = DockStyle.Top,
            Height = 56,
            Padding = new Padding(16, 12, 16, 4),
            Text = "Private Sensitive-Info Window (In-Memory Only — Never Saved to Disk)"
        };

        _statusLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 32,
            Padding = new Padding(16, 0, 16, 8),
            ForeColor = Color.FromArgb(96, 165, 250),
            Text = "Applying WDA_EXCLUDEFROMCAPTURE..."
        };

        _scratchBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(19, 25, 38),
            ForeColor = Color.FromArgb(241, 245, 249),
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "View or draft sensitive information here. When active, Windows Snipping Tool and standard DWM screen capture render this window black/invisible. Nothing typed here is logged or saved."
        };

        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 16) };
        panel.Controls.Add(_scratchBox);

        Controls.Add(panel);
        Controls.Add(_statusLabel);
        Controls.Add(header);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyProtection();
    }

    private void ApplyProtection()
    {
        LastState = _screenService.ApplyToWindow(Handle, enable: true, privateWindowOpen: true);
        _statusLabel.Text = LastState.Active
            ? $"Active — {LastState.ApiResult}"
            : $"Attention — {LastState.ApiResult}";
        _statusLabel.ForeColor = LastState.Active
            ? Color.FromArgb(16, 185, 129)
            : Color.FromArgb(239, 68, 68);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _scratchBox.Clear();
        base.OnFormClosed(e);
    }
}
