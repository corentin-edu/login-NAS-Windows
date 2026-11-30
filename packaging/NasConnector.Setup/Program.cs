using System.Reflection;

namespace NasConnector.Setup;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (args.Any(arg => arg.Equals("--finish-delete", StringComparison.OrdinalIgnoreCase)))
        {
            return InstallOperations.FinishDelete(args);
        }

        if (args.Any(arg => arg.Equals("--check", StringComparison.OrdinalIgnoreCase)))
        {
            return InstallOperations.Check();
        }

        WizardMode mode;
        if (args.Any(arg => arg.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            mode = WizardMode.Uninstall;
        }
        else if (args.Any(arg => arg.Equals("--maintenance", StringComparison.OrdinalIgnoreCase)))
        {
            mode = WizardMode.Maintenance;
        }
        else
        {
            mode = InstallOperations.DetectLaunchMode();
        }

        Application.Run(new SetupWizardForm(mode));
        return 0;
    }

    public static string PackageVersion
    {
        get
        {
            string? info = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion;
            if (string.IsNullOrWhiteSpace(info))
            {
                return "1.0.0-beta.1";
            }

            int plus = info.IndexOf('+');
            return plus >= 0 ? info[..plus] : info;
        }
    }
}
