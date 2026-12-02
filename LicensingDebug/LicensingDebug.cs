#nullable enable

using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

public static class LicensingDebug
{
    private const string RuntimeName = "Telerik.Licensing.Runtime";

    public static void Show(Type controlType)
    {
        using var dialog = new Form
        {
            Text = "Licensing Debug",
            ClientSize = new Size(950, 450),
            StartPosition = FormStartPosition.CenterScreen,
        };
        var report = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            Text = Capture(controlType),
        };
        var close = new Button { Text = "Close", Dock = DockStyle.Bottom, DialogResult = DialogResult.Cancel };
        dialog.Controls.Add(report);
        dialog.Controls.Add(close);
        dialog.CancelButton = close;
        dialog.ActiveControl = report;
        dialog.ShowDialog();
    }

    public static string Capture(Type controlType)
    {
        var domain = AppDomain.CurrentDomain;
        var control = controlType.Assembly;
        var report = new StringBuilder()
            .AppendLine($"Domain: {domain.FriendlyName} (ID {domain.Id})")
            .AppendLine($"Configuration: {domain.SetupInformation.ConfigurationFile}")
            .AppendLine($"Control: {controlType.FullName}")
            .AppendLine($"Control assembly: {Describe(control)}");
        var requested = control.GetReferencedAssemblies().Where(name => name.Name == RuntimeName).ToArray();
        foreach (var reference in requested)
        {
            report.AppendLine($"Requested runtime: {reference.FullName}");
        }
        if (requested.Length == 0)
        {
            report.AppendLine("Requested runtime: (no direct reference)");
        }

        var assemblies = domain.GetAssemblies()
            .Where(assembly => assembly.GetName().Name == RuntimeName)
            .ToArray();
        report.AppendLine($"Loaded {RuntimeName}:");
        foreach (var assembly in assemblies.Select(Describe).OrderBy(value => value, StringComparer.Ordinal))
        {
            report.AppendLine($" - {assembly}");
        }
        if (assemblies.Length == 0)
        {
            report.AppendLine(" - (none)");
        }

        var entry = Assembly.GetEntryAssembly();
        var entryName = entry?.GetName().Name;
        var missingAttributes = false;
        report.AppendLine($"Entry assembly: {(entry == null ? "(none)" : Describe(entry))}");
        try
        {
            var names = entry?.GetCustomAttributesData()
                .Select(attribute => attribute.AttributeType)
                .Where(type => type.Namespace == "Telerik.Licensing")
                .Select(type => type.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            report.AppendLine($"Entry licensing attributes: {(names == null || names.Length == 0 ? "(none)" : string.Join(", ", names))}");
            missingAttributes = names?.Length == 0;
        }
        catch (Exception ex) when (ex is FileNotFoundException || ex is FileLoadException || ex is BadImageFormatException || ex is TypeLoadException)
        {
            report.AppendLine($"Entry attribute inspection failed: {ex.GetType().Name} (0x{ex.HResult:X8})");
        }

        var multipleVersions = assemblies.Select(assembly => assembly.GetName().Version).Distinct().Skip(1).Any();
        report.AppendLine().AppendLine("RECOMMENDATIONS");
        if (entry != null && !missingAttributes && !multipleVersions)
        {
            report.AppendLine("(none)");
        }
        else
        {
            if (entry == null)
            {
                report.AppendLine("No entry assembly was found. Before creating Telerik controls, call TelerikLicensing.RegisterEntryAssembly(assembly) in this AppDomain with the assembly that contains the licensing attributes.");
            }
            else if (missingAttributes)
            {
                report.AppendLine($"Add Telerik.Licensing script key attributes to: {entryName}.")
                    .AppendLine("Use the example for your project language and replace eyJhbGc... with your script key.")
                    .AppendLine()
                    .AppendLine("C#:")
                    .AppendLine("```")
                    .AppendLine("[assembly: global::Telerik.Licensing.EvidenceAttribute(\"eyJhbGc...\")]")
                    .AppendLine("```")
                    .AppendLine()
                    .AppendLine("VB.NET:")
                    .AppendLine("```")
                    .AppendLine("Imports Telerik.Licensing")
                    .AppendLine("<Assembly: Telerik.Licensing.EvidenceAttribute(\"eyJhbGc...\")>")
                    .AppendLine("```");
            }
            if (entry == null || multipleVersions)
            {
                if (entry == null || missingAttributes)
                {
                    report.AppendLine();
                }
                report.AppendLine(entry == null
                    ? "Ensure the current AppDomain configuration has a binding redirect so the controls and registration use the same licensing runtime."
                    : $"Add a binding redirect to pin the licensing version in: {entryName}.");
                report.AppendLine("Merge this example into the host configuration and match newVersion to the deployed runtime assembly version.")
                    .AppendLine()
                    .AppendLine("```")
                    .AppendLine(@"<configuration>
  <runtime>
    <assemblyBinding xmlns=""urn:schemas-microsoft-com:asm.v1"">
      <dependentAssembly>
        <assemblyIdentity name=""Telerik.Licensing.Runtime""
                          publicKeyToken=""98bb5b04e55c09ef""
                          culture=""neutral"" />
        <bindingRedirect oldVersion=""0.0.0.0-65535.65535.65535.65535""
                         newVersion=""1.12.2.0"" />
      </dependentAssembly>
    </assemblyBinding>
  </runtime>
</configuration>")
                    .AppendLine("```");
            }
        }
        return report.ToString();
    }

    private static string Describe(Assembly assembly) =>
        $"{assembly.FullName} | {(!assembly.IsDynamic && assembly.Location.Length > 0 ? assembly.Location : "(no file location)")}";
}
