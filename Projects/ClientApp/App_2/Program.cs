using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args) => Run("App_2", args);

    internal static void Run(string name, string[] args)
    {
        if (args.Length == 2 && args[0] == "--smoke")
        {
            Directory.CreateDirectory(args[1]);
            var prefix = name == "App_3" ? "App_3_" : "";
            HostUi.WriteReport("App_2_1", args[1], prefix + "App_2_1");
            HostUi.WriteReport("App_2_2", args[1], prefix + "App_2_2");
            return;
        }

        var launched = args.Length == 1 && args[0] == "--from-launcher";
        if (args.Length != 0 && !launched)
        {
            throw new ArgumentException("Expected --from-launcher or --smoke <output directory>.");
        }

        Application.EnableVisualStyles();
        using var form = new HostUi(name);
        form.AddCommand("Open App_2_1", () => form.ShowEmbeddedApp("App_2_1"));
        form.AddCommand("Open App_2_2", () => form.ShowEmbeddedApp("App_2_2"));
        if (launched)
        {
            form.ShowDialog();
        }
        else
        {
            Application.Run(form);
        }
    }
}

public sealed class App3Bootstrap : MarshalByRefObject
{
    public App3Bootstrap(string[] args)
    {
        if (Assembly.GetEntryAssembly() != null)
        {
            throw new InvalidOperationException("App_3 must run without an entry assembly.");
        }

        Program.Run("App_3", args);
    }
}
