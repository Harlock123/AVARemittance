using Avalonia;

namespace AVARemittance;

internal static class Program
{
    /// <summary>
    /// Starts the window, opening any files given. With <c>--mcp</c> it opens no window: it serves the Model Context
    /// Protocol for AI agents instead (see <see cref="Mcp.McpCommandLine"/> and Agents/AgentMain). <c>install-desktop</c>
    /// and <c>uninstall-desktop</c> (Linux) put it in the app launcher, or take it out (see <see cref="DesktopEntry"/>).
    /// </summary>
    [STAThread]
    public static int Main(string[] args)
    {
        // Linux: put the program in the app launcher, with its icon (or take it out); no window opens.
        if (DesktopEntry.IsCommand(args)) return DesktopEntry.Run(args[0].ToLowerInvariant(), Console.Out, Console.Error);
        if (Mcp.McpCommandLine.Wanted(args)) return Agents.AgentMain.Run(args);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .LogToTrace();
}
