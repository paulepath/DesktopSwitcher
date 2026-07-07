namespace DesktopSwitcher.Agent;

internal sealed class DesktopNumberOverlay : IDisposable
{
    private readonly List<OverlayForm> _forms = [];

    public void ShowDesktopNumber(int desktopNumber)
    {
        var screens = Screen.AllScreens;

        while (_forms.Count < screens.Length)
        {
            _forms.Add(new OverlayForm());
        }

        for (var i = 0; i < _forms.Count; i++)
        {
            if (i < screens.Length)
            {
                _forms[i].ShowDesktopNumber(desktopNumber, screens[i].Bounds);
            }
            else
            {
                _forms[i].HideOverlay();
            }
        }
    }

    public void Dispose()
    {
        foreach (var form in _forms)
        {
            form.Dispose();
        }

        _forms.Clear();
    }

    private sealed class OverlayForm : Form
    {
        private readonly Label _label;
        private readonly System.Windows.Forms.Timer _hideTimer;

        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.Black;
            Opacity = 0.72;
            Size = new Size(360, 280);

            _label = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 128, FontStyle.Bold, GraphicsUnit.Point),
                TextAlign = ContentAlignment.MiddleCenter
            };

            Controls.Add(_label);

            _hideTimer = new System.Windows.Forms.Timer
            {
                Interval = 850
            };
            _hideTimer.Tick += (_, _) => HideOverlay();
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                const int wsExNoActivate = 0x08000000;
                const int wsExToolWindow = 0x00000080;

                var createParams = base.CreateParams;
                createParams.ExStyle |= wsExNoActivate | wsExToolWindow;
                return createParams;
            }
        }

        public void ShowDesktopNumber(int desktopNumber, Rectangle screenBounds)
        {
            _label.Text = desktopNumber.ToString();
            Location = new Point(
                screenBounds.Left + (screenBounds.Width - Width) / 2,
                screenBounds.Top + (screenBounds.Height - Height) / 2);

            _hideTimer.Stop();
            Show();
            BringToFront();
            _hideTimer.Start();
        }

        public void HideOverlay()
        {
            _hideTimer.Stop();
            Hide();
        }
    }
}
