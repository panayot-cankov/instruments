using System;
using System.Configuration;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 0)
        {
            if (args.Length != 2 || args[0] != "--smoke")
            {
                throw new ArgumentException("Expected --smoke <output directory>.");
            }
            Directory.CreateDirectory(args[1]);
            HostUi.WriteReport("App_1", args[1]);
            var exitCode = RunChild("App_2", args);
            return exitCode == 0 ? RunChild("App_3", args) : exitCode;
        }

        Application.EnableVisualStyles();
        using var form = new HostUi("Launcher");
        form.AddCommand("Open App_1 in Launcher", () => form.ShowEmbeddedApp("App_1"));
        var childArgs = new[] { "--from-launcher" };
        form.AddCommand("Open App_2 in a new AppDomain", () => RunChild("App_2", childArgs));
        form.AddCommand("Open App_3 without an entry assembly", () => RunChild("App_3", childArgs));
        Application.Run(form);
        return 0;
    }

    private static int RunChild(string name, string[] args)
    {
        var appBase = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_2");
        var executable = Path.Combine(appBase, ConfigurationManager.AppSettings["App2Executable"] ?? "App_2.exe");
        var child = AppDomain.CreateDomain(name, null, new AppDomainSetup
        {
            ApplicationBase = appBase,
            ConfigurationFile = executable + ".config",
        });
        try
        {
            if (name == "App_2")
            {
                return child.ExecuteAssembly(executable, args);
            }

            child.CreateInstanceFrom(executable, "App3Bootstrap", false, BindingFlags.Default,
                null, new object[] { args }, null, null);
            return 0;
        }
        finally
        {
            AppDomain.Unload(child);
        }
    }
}
