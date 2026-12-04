using System.Threading.Tasks;
using Avalonia;
using Avalonia.Browser;
using Cyber_Defense_Game;

internal sealed partial class Program
{
    private static async Task Main(string[] args)
    {
        await BuildAvaloniaApp()
            .StartBrowserAppAsync("out");
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>();
}
