namespace SimpleFPSCounter;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) =>
            MessageBox.Show(e.Exception.Message, "Simple FPS Counter", MessageBoxButtons.OK, MessageBoxIcon.Error);
        try
        {
            Application.Run(new CounterContext());
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Simple FPS Counter", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
