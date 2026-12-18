namespace SimpleFPSCounter;

internal sealed class SettingsForm : Form
{
    private static readonly Color Background = Color.FromArgb(12, 17, 25);
    private static readonly Color Surface = Color.FromArgb(23, 30, 41);
    private static readonly Color Foreground = Color.FromArgb(232, 238, 245);
    private static readonly Color Muted = Color.FromArgb(158, 173, 190);
    private static readonly Color Accent = Color.FromArgb(94, 234, 134);
    private readonly Settings settings;
    private readonly TextBox path = new();
    private readonly List<(CheckBox Box, Action<bool> Set)> choices = new();

    public SettingsForm(Settings settings)
    {
        this.settings = settings;
        Text = "Simple FPS Counter — Configurações";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(620, 620);
        Size = new Size(740, 800);
        BackColor = Background;
        ForeColor = Foreground;
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 74, Padding = new Padding(18, 12, 18, 12),
            FlowDirection = FlowDirection.RightToLeft, BackColor = Surface, WrapContents = false
        };
        Controls.Add(footer);
        var save = Button("Salvar alterações", true);
        var cancel = Button("Cancelar");
        cancel.DialogResult = DialogResult.Cancel;
        footer.Controls.Add(save);
        footer.Controls.Add(cancel);

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        Controls.Add(scroll);
        scroll.BringToFront();
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(26, 22, 26, 24), ColumnCount = 1
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        scroll.Controls.Add(content);

        Label Label(string text, float size, Color color, FontStyle style = FontStyle.Regular) =>
            new() { Text = text, AutoSize = true, Font = new Font("Segoe UI", size, style),
                ForeColor = color, Margin = new Padding(0, 0, 0, 7) };
        void AddHeading(string title, string subtitle)
        {
            content.Controls.Add(Label(title, 12, Foreground, FontStyle.Bold));
            content.Controls.Add(Label(subtitle, 9.5f, Muted));
        }

        content.Controls.Add(Label("SIMPLE FPS COUNTER", 9, Accent, FontStyle.Bold));
        content.Controls.Add(Label("Seu desempenho, do seu jeito.", 20, Foreground, FontStyle.Bold));
        var description = Label("Escolha o que aparece no overlay. Arraste o contador para movê-lo.", 10, Muted);
        description.Margin = new Padding(0, 0, 0, 24);
        content.Controls.Add(description);

        AddHeading("Métricas no overlay", "Ative somente as informações que você quer acompanhar.");
        var metrics = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, BackColor = Surface,
            Padding = new Padding(14, 12, 14, 12), ColumnCount = 2,
            Margin = new Padding(0, 5, 0, 10)
        };
        metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        content.Controls.Add(metrics);
        void Add(string label, bool initial, Action<bool> set)
        {
            var box = new CheckBox
            {
                Text = label, Checked = initial, AutoSize = true,
                ForeColor = Foreground, Margin = new Padding(4, 8, 4, 8),
                UseVisualStyleBackColor = true
            };
            metrics.Controls.Add(box);
            choices.Add((box, set));
        }
        Add("FPS exibidos", settings.Fps, v => settings.Fps = v);
        Add("CPU: uso e temperatura", settings.Cpu, v => settings.Cpu = v);
        Add("FPS mínimo e máximo", settings.MinMax, v => settings.MinMax = v);
        Add("GPU: uso e temperatura", settings.Gpu, v => settings.Gpu = v);
        Add("1% low", settings.Low, v => settings.Low = v);
        Add("Memória RAM", settings.Ram, v => settings.Ram = v);
        Add("Frame time", settings.FrameTime, v => settings.FrameTime = v);
        Add("Memória VRAM", settings.Vram, v => settings.Vram = v);
        Add("Gráfico de frame time", settings.Graph, v => settings.Graph = v);
        Add("Tipos de quadros", settings.FrameTypes, v => settings.FrameTypes = v);

        var selection = new FlowLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Top, WrapContents = true,
            Margin = new Padding(0, 0, 0, 24)
        };
        var all = Button("Mostrar tudo");
        var onlyFps = Button("Somente FPS");
        var none = Button("Desmarcar tudo");
        all.Click += (_, _) => choices.ForEach(c => c.Box.Checked = true);
        onlyFps.Click += (_, _) =>
        {
            choices.ForEach(c => c.Box.Checked = false);
            choices[0].Box.Checked = true;
        };
        none.Click += (_, _) => choices.ForEach(c => c.Box.Checked = false);
        selection.Controls.AddRange(new Control[] { all, onlyFps, none });
        content.Controls.Add(selection);

        AddHeading("Fonte dos dados", "Por padrão, é usado o PresentMon incluído. O caminho abaixo é opcional.");
        var pathRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2,
            Margin = new Padding(0, 5, 0, 12)
        };
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        path.Text = settings.PresentMonPath;
        path.PlaceholderText = "PresentMon incluído";
        path.Dock = DockStyle.Fill;
        path.BackColor = Surface;
        path.ForeColor = Foreground;
        path.BorderStyle = BorderStyle.FixedSingle;
        path.Margin = new Padding(0, 8, 10, 0);
        pathRow.Controls.Add(path);
        var browse = Button("Procurar...");
        browse.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Filter = "Executáveis (*.exe)|*.exe", Title = "Selecione o PresentMon" };
            if (dialog.ShowDialog(this) == DialogResult.OK) path.Text = dialog.FileName;
        };
        pathRow.Controls.Add(browse);
        content.Controls.Add(pathRow);
        var useBundled = Button("Usar incluído");
        useBundled.Margin = new Padding(0, 0, 0, 10);
        useBundled.Click += (_, _) => path.Clear();
        content.Controls.Add(useBundled);
        content.Controls.Add(Label("FG aparece quando o PresentMon identifica quadros gerados.", 9, Muted));

        save.Click += (_, _) =>
        {
            if (path.Text.Trim().Length > 0 && !File.Exists(path.Text.Trim()))
            {
                MessageBox.Show(this, "Selecione um executável PresentMon existente.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            settings.PresentMonPath = path.Text.Trim();
            foreach (var choice in choices) choice.Set(choice.Box.Checked);
            DialogResult = DialogResult.OK;
            Close();
        };
        AcceptButton = save;
        CancelButton = cancel;
    }

    private static Button Button(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, MinimumSize = new Size(100, 40),
            Padding = new Padding(12, 4, 12, 4), Margin = new Padding(0, 0, 8, 0),
            BackColor = primary ? Accent : Color.FromArgb(40, 50, 64),
            ForeColor = primary ? Background : Foreground,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }
}
