using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SimpleFPSCounter;

internal sealed class GlobalHotkeys : NativeWindow, IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint NoRepeat = 0x4000;
    private const uint Control = 0x0002;
    private readonly List<int> registered = new();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr window, int id);

    public event Action? ToggleOverlay;
    public event Action? MoveOverlay;
    public event Action? Exit;
    public event Action? Screenshot;

    public IReadOnlyList<string> Register()
    {
        CreateHandle(new CreateParams { Caption = "Simple FPS Counter hotkeys", Parent = new IntPtr(-3) });
        var failures = new List<string>();
        void Add(int id, string name, uint modifiers, Keys key)
        {
            if (RegisterHotKey(Handle, id, modifiers | NoRepeat, (uint)key))
                registered.Add(id);
            else
                failures.Add($"{name}: {new Win32Exception(Marshal.GetLastWin32Error()).Message}");
        }
        Add(1, "F10", 0, Keys.F10);
        Add(2, "F11", 0, Keys.F11);
        Add(3, "Ctrl+F10", Control, Keys.F10);
        Add(4, "F9", 0, Keys.F9);
        return failures;
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmHotkey)
        {
            switch (message.WParam.ToInt32())
            {
                case 1: ToggleOverlay?.Invoke(); return;
                case 2: MoveOverlay?.Invoke(); return;
                case 3: Exit?.Invoke(); return;
                case 4: Screenshot?.Invoke(); return;
            }
        }
        base.WndProc(ref message);
    }

    public void Dispose()
    {
        foreach (int id in registered)
        {
            if (!UnregisterHotKey(Handle, id))
                System.Diagnostics.Debug.WriteLine($"Falha ao liberar atalho {id}: {new Win32Exception(Marshal.GetLastWin32Error()).Message}");
        }
        registered.Clear();
        DestroyHandle();
    }
}
