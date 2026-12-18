namespace SimpleFPSCounter;

internal sealed class CounterContext : ApplicationContext
{
    private readonly Settings settings = Settings.Load();
    private readonly Overlay overlay;
    private readonly NotifyIcon tray;
    private readonly Icon trayIcon;
    private readonly GlobalHotkeys hotkeys = new();
    private readonly ToolStripMenuItem visibility = new("Ocultar overlay");
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 500 };
    private Capture? capture;
    private Hardware? hardware;
    private HardwareSnapshot? hardwareSnapshot;
    private Task<HardwareSnapshot>? hardwareTask;
    private Task<string>? screenshotTask;
    private DateTime nextHardware;
    private bool overlayEnabled = true;
    private bool hardwareFailed;
    private bool exiting;

    public CounterContext()
    {
        overlay = new Overlay(settings);
        overlay.PositionChanged += SaveSettings;
        overlay.ScreenshotRequested += TakeScreenshot;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Configurar...", null, (_, _) => Configure());
        visibility.Click += (_, _) => ToggleOverlay();
        menu.Items.Add(visibility);
        menu.Items.Add("Licenças...", null, (_, _) => ShowLicenses());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Encerrar", null, (_, _) => ExitThread());
        trayIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
            ?? throw new InvalidOperationException("Não foi possível carregar o ícone do aplicativo.");
        tray = new NotifyIcon { Text = "Simple FPS Counter", Icon = trayIcon, ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => Configure();
        overlay.UpdateData(null, null);
        SyncVisibility();
        hotkeys.ToggleOverlay += ToggleOverlay;
        hotkeys.MoveOverlay += overlay.MoveToNextCorner;
        hotkeys.Exit += ExitThread;
        hotkeys.Screenshot += TakeScreenshot;
        var failures = hotkeys.Register();
        if (failures.Count > 0)
        {
            string message = "Não foi possível registrar estes atalhos:\n" + string.Join("\n", failures) +
                "\nEles podem estar em uso por outro aplicativo. A bandeja continua disponível.";
            Notify("Um ou mais atalhos não estão disponíveis.");
            overlay.BeginInvoke(() => MessageBox.Show(message, "Atalhos indisponíveis",
                MessageBoxButtons.OK, MessageBoxIcon.Warning));
        }
        timer.Tick += (_, _) => Tick();
        timer.Start();
        StartCapture();
    }

    private async void TakeScreenshot()
    {
        if (exiting) return;
        if (screenshotTask != null)
        {
            Notify("A captura anterior ainda está sendo salva.");
            return;
        }
        try
        {
            Rectangle bounds = Screenshot.MonitorBounds(capture?.TargetWindow ?? IntPtr.Zero);
            string directory = Screenshot.PicturesDirectory();
            screenshotTask = Task.Run(() => Screenshot.Capture(bounds, directory));
            string path = await screenshotTask;
            if (!exiting) Notify($"Captura salva: {path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                                   System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException or
                                   ArgumentException or InvalidOperationException or OutOfMemoryException)
        {
            if (!exiting)
            {
                Notify($"Falha ao capturar: {ex.Message}");
                MessageBox.Show(ex.Message, "Erro na captura de tela", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally { screenshotTask = null; }
    }

    private void ToggleOverlay()
    {
        overlayEnabled = !overlayEnabled;
        SyncVisibility();
    }

    private void SyncVisibility()
    {
        overlay.Visible = overlayEnabled && overlay.HasContent;
        visibility.Text = overlayEnabled ? "Ocultar overlay" : "Mostrar overlay";
    }

    private void StartCapture()
    {
        capture?.Dispose();
        capture = null;
        try
        {
            string path = string.IsNullOrWhiteSpace(settings.PresentMonPath)
                ? BundledPresentMon.GetPath() : settings.PresentMonPath;
            var next = new Capture();
            next.Failed += message =>
            {
                if (exiting || overlay.IsDisposed || !overlay.IsHandleCreated) return;
                overlay.BeginInvoke(() =>
                {
                    if (exiting || capture != next) return;
                    Notify(message);
                    MessageBox.Show(message, "Erro de captura", MessageBoxButtons.OK, MessageBoxIcon.Error);
                });
            };
            capture = next;
            next.Start(path);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or
                                   System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            capture = null;
            Notify(ex.Message);
            MessageBox.Show(ex.Message, "Erro de captura", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void ShowLicenses()
    {
        using var dialog = new Form
        {
            Text = "Licenças de terceiros", StartPosition = FormStartPosition.CenterScreen,
            Size = new Size(800, 600), MinimumSize = new Size(480, 360)
        };
        using var text = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
            WordWrap = false, Dock = DockStyle.Fill, Font = new Font("Consolas", 10)
        };
        var sections = new List<string>();
        foreach (var (title, name) in new[]
                 {
                     ("PresentMon", "SimpleFPSCounter.PresentMon.License"),
                     (".NET", "SimpleFPSCounter.Dotnet.License"),
                     (".NET: avisos de terceiros", "SimpleFPSCounter.Dotnet.Notices")
                 })
        {
            using var stream = typeof(CounterContext).Assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"Licença não encontrada: {name}");
            using var reader = new StreamReader(stream);
            sections.Add($"{title}\r\n\r\n{reader.ReadToEnd()}");
        }
        text.Text = string.Join("\r\n\r\n----------------------------------------\r\n\r\n", sections);
        dialog.Controls.Add(text);
        dialog.ShowDialog();
    }

    private void Tick()
    {
        capture?.UpdateTarget();
        if (hardwareTask is { IsCompleted: true })
        {
            try { hardwareSnapshot = hardwareTask.GetAwaiter().GetResult(); }
            catch (Exception ex)
            {
                hardwareSnapshot = null;
                Notify($"Erro ao ler sensores: {ex.Message}");
                nextHardware = DateTime.UtcNow.AddSeconds(30);
            }
            hardwareTask = null;
        }
        bool hardwareSelected = settings.Cpu || settings.Gpu || settings.Ram || settings.Vram;
        if (hardwareSelected && hardware == null && !hardwareFailed)
        {
            try
            {
                hardware = new Hardware();
                if (hardware.Warnings.Count > 0) Notify(string.Join(" ", hardware.Warnings));
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                hardwareFailed = true;
                Notify($"Não foi possível iniciar sensores: {ex.Message}");
                MessageBox.Show(ex.Message, "Sensores indisponíveis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        if (hardwareSelected && hardware != null && hardwareTask == null && DateTime.UtcNow >= nextHardware)
        {
            nextHardware = DateTime.UtcNow.AddSeconds(2);
            hardwareTask = Task.Run(hardware.Read);
        }
        overlay.UpdateData(capture?.Snapshot(), hardwareSnapshot);
        SyncVisibility();
    }

    private void Configure()
    {
        string previous = settings.PresentMonPath;
        using var form = new SettingsForm(settings);
        if (form.ShowDialog() != DialogResult.OK) return;
        SaveSettings();
        if (!string.Equals(previous, settings.PresentMonPath, StringComparison.OrdinalIgnoreCase) ||
            capture == null || !capture.IsRunning)
            StartCapture();
        Tick();
    }

    private void SaveSettings()
    {
        try { settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Não foi possível salvar as configurações: {ex.Message}", "Simple FPS Counter",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void Notify(string message)
    {
        tray.BalloonTipTitle = "Simple FPS Counter";
        tray.BalloonTipText = message.Length > 240 ? message[..240] : message;
        tray.ShowBalloonTip(5000);
    }

    protected override void ExitThreadCore()
    {
        exiting = true;
        timer.Stop();
        timer.Dispose();
        hotkeys.Dispose();
        if (screenshotTask != null)
        {
            try { screenshotTask.GetAwaiter().GetResult(); }
            catch (Exception ex)
            {
                MessageBox.Show($"Não foi possível salvar a captura: {ex.Message}", "Erro na captura de tela",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        capture?.Dispose();
        if (hardwareTask != null)
        {
            try { hardwareTask.GetAwaiter().GetResult(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Erro ao encerrar sensores: {ex.Message}"); }
        }
        hardware?.Dispose();
        tray.Visible = false;
        tray.Dispose();
        trayIcon.Dispose();
        overlay.Dispose();
        base.ExitThreadCore();
    }
}
