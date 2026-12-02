# Multi-App WinForms Setup

## Add Diagnostics to a Client App

Copy [LicensingDebug](LicensingDebug/) into your solution and reference the [C#](LicensingDebug/LicensingDebug.CSharp.csproj) or [VB.NET](LicensingDebug/LicensingDebug.VisualBasic.vbproj) project. Neither requires a Telerik package.

After the failing control checks its license, call `Show` on the UI thread in the **same AppDomain**. Replace `MyTelerikControl` with the control type:

```csharp
LicensingDebug.Show(typeof(MyTelerikControl));
```

```vb
Telerik.Diagnostics.VisualBasic.LicensingDebug.Show(GetType(MyTelerikControl))
```

The report shows requested and loaded runtimes, active configuration, and licensing attribute names, not values. Review paths before sharing it with Telerik Support. Remove the diagnostic reference before shipping.

## How Telerik Licensing Works

### Standard Setup

At build time, the `Telerik.Licensing` NuGet package adds a build task, that reads your license (for example, `telerik-license.txt`) and generates attributes for detected Telerik products.

At runtime, `Telerik.Licensing.Runtime` checks those attributes in the current AppDomain's entry assembly.

### Exceptions

- **No CLR entry assembly** (for example, in a plugin or native host): [Register the assembly with the licensing attributes](#when-there-is-no-entry-assembly).
- **No build task:** [Add the script key manually](#add-a-script-key-manually).

## What to Check First

1. **Entry assembly:** If it lacks licensing attributes, add `Telerik.Licensing` to its project and rebuild with a valid license. If the report shows `(none)`, register the assembly with the attributes.
2. **Runtime versions:** Compare **Requested runtime** with **Loaded Telerik.Licensing.Runtime**. [Configure a redirect](#align-multiple-loaded-runtime-versions) if multiple versions load or a control requests an undeployed version. To inspect manually, use `AppDomain.CurrentDomain.GetAssemblies()` in the affected AppDomain and check the version and `Location` of each `Telerik.Licensing.Runtime` assembly.
3. **Deployment:** Ship `Telerik.Licensing.Runtime.dll` and the configuration containing the redirect (ship MyApp.exe.config along MyApp.exe). The developer machine's Global Assembly Cache (GAC) or local configuration can mask missing files.

## Add a Script Key Manually

Without the build task, add `EvidenceAttribute` to the entry assembly or the assembly you register in its place. Reference and deploy the runtime that defines the attribute.

**C#**

```csharp
[assembly: global::Telerik.Licensing.EvidenceAttribute("eyJhbGc...")]
```

**VB.NET**

```vb
Imports Telerik.Licensing
<Assembly: Telerik.Licensing.EvidenceAttribute("eyJhbGc...")>
```

Replace `eyJhbGc...` with your script key. Do not commit it or share it in support attachments.

## Align Multiple Loaded Runtime Versions

On .NET Framework, a binding redirect makes controls that request different runtimes use one compatible version. Merge the redirect into the host executable project's `App.config`, not a class library's. If needed, add an **Application Configuration File** in Visual Studio. Verify the redirect in `<HostName>.exe.config` and deploy it beside the executable.

```xml
<configuration>
  <runtime>
    <assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1">
      <dependentAssembly>
        <assemblyIdentity name="Telerik.Licensing.Runtime"
                          publicKeyToken="98bb5b04e55c09ef"
                          culture="neutral" />
        <bindingRedirect oldVersion="0.0.0.0-999.999.999.999"
                         newVersion="1.12.2.0" />
      </dependentAssembly>
    </assemblyBinding>
  </runtime>
</configuration>
```

Set `newVersion` to the deployed runtime's **assembly version** and `oldVersion` to a range that covers the requested versions. A redirect does not supply a license.

## Examples

From the demo folder on Windows, run the quoted commands with .NET SDK 8 or later. Or set the matching startup project in Visual Studio and press **F5**.

When sharing the full demo as a ZIP, include `Debug.snk` from the demo folder. It signs the demo assemblies and is not a Telerik license key.

### Project Layout

The .NET Framework 4.8 demo runs in one process.

```text
Launcher.exe                       entry assembly in the default AppDomain
├── App_1.dll                      Telerik_WF 1.0.0.0 → licensing runtime 1.8.2.0
├── App_2.exe                      entry assembly in a separate AppDomain
│   ├── App_2_1.dll                Telerik_WF 1.0.0.0 → licensing runtime 1.8.2.0
│   └── App_2_2.dll                Telerik_WF 2.0.0.0 → licensing runtime 1.9.3.0
└── App_3                          reuses the App_2 views in an AppDomain with no entry assembly
```

Both mock builds are `Telerik_WF.dll`. The redirect changes the licensing runtime, not the mock versions.

### When a Child App Is Its Own Entry Assembly

The [launcher](Projects/ClientApp/Launcher/Program.cs) runs `App_2.exe` in a separate AppDomain with `AppDomain.ExecuteAssembly`. `App_2.exe` is the entry assembly for `App_2_1`. A library loaded in the launcher's AppDomain instead uses `Launcher.exe`.

Add the `Telerik.Licensing` NuGet package reference or the manual licensing attribute to `App_2`, not `App_2_1`. The child does not inherit the launcher's redirect. Put its redirect in `App_2`'s `App.config` and have the launcher use `App_2.exe.config` for that domain. Verify **Entry assembly** and **Configuration** in the report.

### When There Is No Entry Assembly

`App_3` starts a bootstrap class instead of running `Main`, so `Assembly.GetEntryAssembly()` returns `null`. The demo supplies no key and registers no substitute.

Use a package version that supports `RegisterEntryAssembly`. In the child AppDomain, register the assembly with the attributes **before creating Telerik controls**. Replace `ChildBootstrap` with a type from that assembly:

```csharp
if (System.Reflection.Assembly.GetEntryAssembly() == null)
{
    global::Telerik.Licensing.TelerikLicensing.RegisterEntryAssembly(typeof(ChildBootstrap).Assembly);
}
```

Registration does not change the CLR entry assembly, so the report still shows `(none)`. Use a redirect in that AppDomain so registration and the controls share the same runtime.

### Without redirects: two versions in the same AppDomain

```powershell
dotnet run --project ".\Projects\ClientApp\Launcher\Launcher.csproj"
```

1. In the launcher, click **Open App_2 in a new AppDomain**.
2. Click **Open App_2_1**, then **Open App_2_2** in the same child window.
3. Click **Show licensing diagnostics**. The [baseline report](Snapshots/Baseline.log) shows `App_2` as the entry assembly and loads `1.8.2.0` and `1.9.3.0`.

### With redirects: the child app uses the newer runtime

```powershell
dotnet run --project ".\Projects\ClientApp\Launcher_And_App_2_BindingRedirect\Launcher_And_App_2_BindingRedirect.csproj"
```

Repeat the baseline steps. The [redirected report](Snapshots/Aligned.log) shows `App_2_BindingRedirect` as the entry assembly and loads only `1.12.2.0`, even though `App_2_2` requests `1.9.3.0`.

The [launcher-only variant](Snapshots/LauncherOnly.log) still loads both older versions in the child:

```powershell
dotnet run --project ".\Projects\ClientApp\Launcher_BindingRedirect\Launcher_BindingRedirect.csproj"
```

### Without an entry assembly: register in the child AppDomain

1. Start the baseline launcher. Click **Open App_3 without an entry assembly**, open both views as above, and show diagnostics.
2. **Entry assembly** shows `(none)`. The report recommends `RegisterEntryAssembly` and a redirect, even before the second runtime loads.
3. Repeat with redirects enabled in both hosts. **Entry assembly** still shows `(none)`, but only `1.12.2.0` loads. Keep the existing redirect.
