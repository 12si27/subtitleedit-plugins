using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Projektanker.Icons.Avalonia;
using Projektanker.Icons.Avalonia.MaterialDesign;
using SubtitleEdit.Plugins.Shared;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // CI uses the same installer as the UI, without starting Avalonia.
        if (args.Length is 2 or 3 && args[0] == "--prepare-kiwi")
        {
            try
            {
                var destination = args[1];
                var strings = UiStrings.For(null);
                var package = KiwiAssets.CurrentPackage ?? throw new NotSupportedException(strings.UnsupportedPlatform);
                if (args.Length == 3 && package.Rid != args[2])
                {
                    throw new InvalidOperationException($"Expected Kiwi platform {args[2]}, got {package.Rid}.");
                }

                KiwiInstaller.InstallAsync(package, destination, strings, null, CancellationToken.None)
                    .GetAwaiter().GetResult();
                Console.WriteLine($"Kiwi {Kiwi.Version} prepared in {Path.GetFullPath(destination)}");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        IconProvider.Current.Register<MaterialDesignIconProvider>();
        return PluginBootstrap.Run<KoreanSpellApp>(args);
    }
}

public sealed class KoreanSpellApp : PluginApp
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    protected override Window CreateMainWindow(PluginRequest request) => new PreviewWindow(request);
}
