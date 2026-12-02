using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal sealed class HostUi : Form
{
    private readonly Panel content = new Panel { Dock = DockStyle.Fill };
    private readonly FlowLayoutPanel commands = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };

    internal HostUi(string title)
    {
        Text = title;
        ClientSize = new Size(950, 450);
        Controls.Add(content);
        Controls.Add(commands);
    }

    internal void AddCommand(string name, Action execute)
    {
        var button = new Button { Text = name, AutoSize = true };
        button.Click += (sender, args) => execute();
        commands.Controls.Add(button);
    }

    internal void ShowEmbeddedApp(string name)
    {
        var view = (Control)InvokeFactory(name, "CreateView");
        while (content.Controls.Count > 0)
        {
            content.Controls[0].Dispose();
        }
        content.Controls.Add(view);
    }

    internal static void WriteReport(string name, string outputDirectory, string reportName)
    {
        var report = (string)InvokeFactory(name, "CaptureReport");
        File.WriteAllText(Path.Combine(outputDirectory, reportName + ".txt"), report);
    }

    private static object InvokeFactory(string name, string methodName)
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name, name + ".dll");
        var entry = Assembly.LoadFrom(path).GetType("RadControlFactory", throwOnError: true)!;
        var method = entry.GetMethod(methodName) ?? throw new MissingMethodException(entry.FullName, methodName);
        return method.Invoke(null, null)!;
    }
}
