Option Strict On

Imports System
Imports System.Drawing
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Text
Imports System.Windows.Forms

Public Module LicensingDebug
    Private Const RuntimeName As String = "Telerik.Licensing.Runtime"

    Public Sub Show(controlType As Type)
        Using dialog As New Form With {
            .Text = "Licensing Debug",
            .ClientSize = New Size(950, 450),
            .StartPosition = FormStartPosition.CenterScreen
        }
            Dim report As New TextBox With {
                .Dock = DockStyle.Fill,
                .Multiline = True,
                .ReadOnly = True,
                .WordWrap = False,
                .ScrollBars = ScrollBars.Both,
                .Text = Capture(controlType)
            }
            Dim close As New Button With {.Text = "Close", .Dock = DockStyle.Bottom, .DialogResult = DialogResult.Cancel}
            dialog.Controls.Add(report)
            dialog.Controls.Add(close)
            dialog.CancelButton = close
            dialog.ActiveControl = report
            dialog.ShowDialog()
        End Using
    End Sub

    Public Function Capture(controlType As Type) As String
        Dim domain = AppDomain.CurrentDomain
        Dim control = controlType.Assembly
        Dim report = New StringBuilder().
            AppendLine($"Domain: {domain.FriendlyName} (ID {domain.Id})").
            AppendLine($"Configuration: {domain.SetupInformation.ConfigurationFile}").
            AppendLine($"Control: {controlType.FullName}").
            AppendLine($"Control assembly: {Describe(control)}")
        Dim requested = control.GetReferencedAssemblies().Where(Function(name) name.Name = RuntimeName).ToArray()
        For Each reference In requested
            report.AppendLine($"Requested runtime: {reference.FullName}")
        Next
        If requested.Length = 0 Then
            report.AppendLine("Requested runtime: (no direct reference)")
        End If

        Dim assemblies = domain.GetAssemblies().
            Where(Function(assembly) assembly.GetName().Name = RuntimeName).
            ToArray()
        report.AppendLine($"Loaded {RuntimeName}:")
        For Each assembly In assemblies.Select(AddressOf Describe).OrderBy(Function(value) value, StringComparer.Ordinal)
            report.AppendLine($" - {assembly}")
        Next
        If assemblies.Length = 0 Then
            report.AppendLine(" - (none)")
        End If

        Dim entry = Assembly.GetEntryAssembly()
        Dim entryName = entry?.GetName().Name
        Dim missingAttributes = False
        report.AppendLine($"Entry assembly: {If(entry Is Nothing, "(none)", Describe(entry))}")
        Try
            Dim names = entry?.GetCustomAttributesData().
                Select(Function(attribute) attribute.AttributeType).
                Where(Function(attributeType) attributeType.Namespace = "Telerik.Licensing").
                Select(Function(attributeType) attributeType.Name).
                OrderBy(Function(name) name, StringComparer.Ordinal).
                ToArray()
            report.AppendLine($"Entry licensing attributes: {If(names Is Nothing OrElse names.Length = 0, "(none)", String.Join(", ", names))}")
            missingAttributes = names IsNot Nothing AndAlso names.Length = 0
        Catch ex As Exception When TypeOf ex Is FileNotFoundException OrElse TypeOf ex Is FileLoadException OrElse
            TypeOf ex Is BadImageFormatException OrElse TypeOf ex Is TypeLoadException
            report.AppendLine($"Entry attribute inspection failed: {ex.GetType().Name} (0x{ex.HResult:X8})")
        End Try

        Dim multipleVersions = assemblies.Select(Function(assembly) assembly.GetName().Version).Distinct().Skip(1).Any()
        report.AppendLine().AppendLine("RECOMMENDATIONS")
        If entry IsNot Nothing AndAlso Not missingAttributes AndAlso Not multipleVersions Then
            report.AppendLine("(none)")
        Else
            If entry Is Nothing Then
                report.AppendLine("No entry assembly was found. Before creating Telerik controls, call TelerikLicensing.RegisterEntryAssembly(assembly) in this AppDomain with the assembly that contains the licensing attributes.")
            ElseIf missingAttributes Then
                report.AppendLine($"Add Telerik.Licensing script key attributes to: {entryName}.").
                    AppendLine("Use the example for your project language and replace eyJhbGc... with your script key.").
                    AppendLine().
                    AppendLine("C#:").
                    AppendLine("```").
                    AppendLine("[assembly: global::Telerik.Licensing.EvidenceAttribute(""eyJhbGc..."")]").
                    AppendLine("```").
                    AppendLine().
                    AppendLine("VB.NET:").
                    AppendLine("```").
                    AppendLine("Imports Telerik.Licensing").
                    AppendLine("<Assembly: Telerik.Licensing.EvidenceAttribute(""eyJhbGc..."")>").
                    AppendLine("```")
            End If
            If entry Is Nothing OrElse multipleVersions Then
                If entry Is Nothing OrElse missingAttributes Then
                    report.AppendLine()
                End If
                report.AppendLine(If(entry Is Nothing,
                    "Ensure the current AppDomain configuration has a binding redirect so the controls and registration use the same licensing runtime.",
                    $"Add a binding redirect to pin the licensing version in: {entryName}."))
                report.AppendLine("Merge this example into the host configuration and match newVersion to the deployed runtime assembly version.").
                    AppendLine().
                    AppendLine("```").
                    AppendLine("<configuration>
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
</configuration>").
                    AppendLine("```")
            End If
        End If
        Return report.ToString()
    End Function

    Private Function Describe(assembly As Assembly) As String
        Return $"{assembly.FullName} | {If(Not assembly.IsDynamic AndAlso assembly.Location.Length > 0, assembly.Location, "(no file location)")}"
    End Function
End Module
