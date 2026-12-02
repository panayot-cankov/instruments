[CmdletBinding()]
param(
    [ValidateSet('Baseline', 'LauncherOnly', 'Aligned')]
    [string] $Mode = 'Baseline',
    [string] $HostLicensingVersion
)

$ErrorActionPreference = 'Stop'
$runtimeFile = 'Telerik.Licensing.Runtime.dll'
$launcherName = switch ($Mode) {
    'Baseline' { 'Launcher' }
    'LauncherOnly' { 'Launcher_BindingRedirect' }
    'Aligned' { 'Launcher_And_App_2_BindingRedirect' }
}
$app2Name = if ($Mode -eq 'Aligned') { 'App_2_BindingRedirect' } else { 'App_2' }
$artifacts = Join-Path $PSScriptRoot "artifacts\$Mode"
$buildArgs = @('build', (Join-Path $PSScriptRoot "Projects\ClientApp\$launcherName\$launcherName.csproj"),
    '--artifacts-path', $artifacts, '--nologo')
if ($HostLicensingVersion) {
    $buildArgs += "-p:HostLicensingVersion=$HostLicensingVersion"
}
& dotnet @buildArgs
if ($LASTEXITCODE -ne 0) {
    throw "Fixture build failed (exit code $LASTEXITCODE)."
}

function Get-RuntimeIdentity([string] $Path) {
    [Reflection.AssemblyName]::GetAssemblyName((Join-Path $Path $runtimeFile))
}

function Get-Token([Reflection.AssemblyName] $Identity) {
    [BitConverter]::ToString($Identity.GetPublicKeyToken()).Replace('-', '').ToLowerInvariant()
}

function Confirm-HostBindings([string] $Folder, [string] $HostName, [string[]] $PluginFolders, [bool] $Align) {
    $config = Join-Path $Folder "$HostName.exe.config"
    [xml] $document = Get-Content -LiteralPath $config -Raw
    $namespaces = New-Object System.Xml.XmlNamespaceManager($document.NameTable)
    $namespaces.AddNamespace('asm', 'urn:schemas-microsoft-com:asm.v1')
    $binding = $document.SelectSingleNode(
        "/configuration/runtime/asm:assemblyBinding/asm:dependentAssembly[asm:assemblyIdentity/@name='Telerik.Licensing.Runtime']",
        $namespaces)
    $redirect = $binding.SelectSingleNode('asm:bindingRedirect', $namespaces)
    if (-not $Align) {
        if ($redirect) { throw "Unexpected licensing redirect in '$config'." }
        return
    }

    if (-not $redirect) { throw "Missing licensing redirect in '$config'." }
    $hostRuntime = Get-RuntimeIdentity $Folder
    $token = Get-Token $hostRuntime
    if ($binding.assemblyIdentity.publicKeyToken -ne $token) {
        throw "The licensing runtime token in '$config' does not match $($hostRuntime.FullName)."
    }
    foreach ($pluginFolder in $PluginFolders) {
        $dependency = Get-RuntimeIdentity $pluginFolder
        if ($dependency.Version -gt $hostRuntime.Version -or (Get-Token $dependency) -ne $token) {
            throw "Cannot align $($dependency.FullName) to $($hostRuntime.FullName)."
        }
    }

    $version = $hostRuntime.Version.ToString()
    $range = "0.0.0.0-$version"
    if ($HostLicensingVersion) {
        $redirect.SetAttribute('oldVersion', $range)
        $redirect.SetAttribute('newVersion', $version)
        $document.Save($config)
    } elseif ($redirect.oldVersion -ne $range -or $redirect.newVersion -ne $version) {
        throw "The licensing redirect in '$config' does not match $($hostRuntime.FullName)."
    }
    Write-Host "${HostName}.exe.config: $($redirect.OuterXml)"
}

# Keep reports and any config overrides separate from normal build output.
$run = Join-Path $artifacts ('run\' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $run
Get-ChildItem -LiteralPath (Join-Path $artifacts "bin\$launcherName\debug") |
    Copy-Item -Destination $run -Recurse
$app1 = Join-Path $run 'App_1'
$app2 = Join-Path $run 'App_2'
$app21 = Join-Path $app2 'App_2_1'
$app22 = Join-Path $app2 'App_2_2'
Confirm-HostBindings $run $launcherName @($app1) ($Mode -ne 'Baseline')
Confirm-HostBindings $app2 $app2Name @($app21, $app22) ($Mode -eq 'Aligned')

$launcher = Join-Path $run "$launcherName.exe"
Write-Host "Launcher: $launcher"
Write-Host "Standalone App_2: $(Join-Path $app2 "$app2Name.exe")"

function Invoke-FixtureSmoke {
    $control1 = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $app21 'Telerik_WF.dll'))
    $control2 = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $app22 'Telerik_WF.dll'))
    if ($control1.Name -ne 'Telerik_WF' -or $control2.Name -ne $control1.Name -or
        $control1.Version -ne [version]'1.0.0.0' -or $control2.Version -ne [version]'2.0.0.0' -or
        -not (Get-Token $control1) -or (Get-Token $control1) -ne (Get-Token $control2)) {
        throw 'Expected Telerik_WF versions 1.0.0.0 and 2.0.0.0 signed with the same key.'
    }
    $reports = Join-Path $run 'reports'
    $null = New-Item -ItemType Directory -Path $reports
    $errors = Join-Path $reports 'errors.txt'
    $process = Start-Process -FilePath $launcher -ArgumentList "--smoke `"$reports`"" -Wait -PassThru -RedirectStandardError $errors
    if ($process.ExitCode -ne 0) {
        throw "Launcher smoke run failed (exit code $($process.ExitCode)). See '$errors'."
    }

    function Assert-Line([string] $Report, [string] $Prefix) {
        if (-not (Select-String -LiteralPath $Report -Pattern ('^' + [regex]::Escape($Prefix)) -Quiet)) {
            throw "Expected a line beginning with '$Prefix' in '$Report'."
        }
    }

    function Test-Report([string] $App, [string] $Entry, [string] $PluginPath, [string] $RuntimePath, [bool] $HasPackage, [bool] $MultipleVersions = $false) {
        $report = Join-Path $reports "$App.txt"
        $requested = Get-RuntimeIdentity $PluginPath
        $actual = Get-RuntimeIdentity $RuntimePath
        $control = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $PluginPath 'Telerik_WF.dll'))
        if ($Entry) {
            Assert-Line $report "Entry assembly: $Entry,"
        } else {
            Assert-Line $report 'Entry assembly: (none)'
        }
        Assert-Line $report "Control assembly: $($control.FullName)"
        Assert-Line $report "Requested runtime: $($requested.FullName)"
        Assert-Line $report 'Loaded Telerik.Licensing.Runtime:'
        Assert-Line $report " - $($actual.FullName) | $(Join-Path $RuntimePath $runtimeFile)"
        if ($HasPackage) {
            if (-not (Select-String -LiteralPath $report -Pattern '^Entry licensing attributes: .*LicenseUsedDateAttribute' -Quiet)) {
                throw "Expected build-generated license metadata in '$report'."
            }
        } else {
            Assert-Line $report 'Entry licensing attributes: (none)'
        }
        $text = Get-Content -LiteralPath $report -Raw
        $recommendations = @('RECOMMENDATIONS')
        if (-not $Entry) {
            $recommendations += 'No entry assembly was found. Before creating Telerik controls, call TelerikLicensing.RegisterEntryAssembly(assembly) in this AppDomain with the assembly that contains the licensing attributes.'
        } elseif (-not $HasPackage) {
            $recommendations += "Add Telerik.Licensing script key attributes to: $Entry."
            $recommendations += @'
Use the example for your project language and replace eyJhbGc... with your script key.

C#:
```
[assembly: global::Telerik.Licensing.EvidenceAttribute("eyJhbGc...")]
```

VB.NET:
```
Imports Telerik.Licensing
<Assembly: Telerik.Licensing.EvidenceAttribute("eyJhbGc...")>
```
'@ -split '\r?\n'
        }
        if (-not $Entry -or $MultipleVersions) {
            if (-not $HasPackage) {
                $recommendations += ''
            }
            if ($Entry) {
                $recommendations += "Add a binding redirect to pin the licensing version in: $Entry."
            } else {
                $recommendations += 'Ensure the current AppDomain configuration has a binding redirect so the controls and registration use the same licensing runtime.'
            }
            $recommendations += 'Merge this example into the host configuration and match newVersion to the deployed runtime assembly version.'
            $recommendations += ''
            $recommendations += @'
```
<configuration>
  <runtime>
    <assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1">
      <dependentAssembly>
        <assemblyIdentity name="Telerik.Licensing.Runtime"
                          publicKeyToken="98bb5b04e55c09ef"
                          culture="neutral" />
        <bindingRedirect oldVersion="0.0.0.0-65535.65535.65535.65535"
                         newVersion="1.12.2.0" />
      </dependentAssembly>
    </assemblyBinding>
  </runtime>
</configuration>
```
'@ -split '\r?\n'
        }
        if ($recommendations.Count -eq 1) {
            $recommendations += '(none)'
        }
        $expectedEnding = "`n`n" + ($recommendations -join "`n") + "`n"
        if (-not $text.Replace("`r`n", "`n").EndsWith($expectedEnding, [StringComparison]::Ordinal)) {
            throw "Unexpected recommendations in '$report'."
        }
    }

    $launcherRuntime = if ($Mode -eq 'Baseline') { $app1 } else { $run }
    $app21Runtime = if ($Mode -eq 'Aligned') { $app2 } else { $app21 }
    $app22Runtime = if ($Mode -eq 'Aligned') { $app2 } else { $app22 }
    Test-Report 'App_1' $launcherName $app1 $launcherRuntime ($Mode -ne 'Baseline')
    Test-Report 'App_2_1' $app2Name $app21 $app21Runtime ($Mode -eq 'Aligned')
    Test-Report 'App_2_2' $app2Name $app22 $app22Runtime ($Mode -eq 'Aligned') ($Mode -ne 'Aligned')
    Test-Report 'App_3_App_2_1' '' $app21 $app21Runtime $false
    Test-Report 'App_3_App_2_2' '' $app22 $app22Runtime $false ($Mode -ne 'Aligned')
    $expectedCounts = if ($Mode -eq 'Aligned') { 1 } else { 2 }
    foreach ($domainName in @('App_2', 'App_3')) {
        $reportName = if ($domainName -eq 'App_2') { 'App_2_2' } else { 'App_3_App_2_2' }
        $lastReport = Join-Path $reports "$reportName.txt"
        Assert-Line $lastReport "Domain: $domainName (ID "
        Assert-Line $lastReport " - $((Get-RuntimeIdentity $app21Runtime).FullName)"
        Assert-Line $lastReport " - $((Get-RuntimeIdentity $app22Runtime).FullName)"
        if (@(Select-String -LiteralPath $lastReport -Pattern '^ - Telerik\.Licensing\.Runtime,').Count -ne $expectedCounts) {
            throw "Expected $expectedCounts loaded licensing runtime(s) in '$lastReport'."
        }
    }

    $snapshotFolder = Join-Path $PSScriptRoot 'Snapshots'
    $null = New-Item -ItemType Directory -Path $snapshotFolder -Force
    $snapshot = Join-Path $snapshotFolder "$Mode.log"
    $lines = @("Smoke checks passed ($Mode).")
    foreach ($app in @('App_1', 'App_2_1', 'App_2_2', 'App_3_App_2_1', 'App_3_App_2_2')) {
        $lines += '', "=== $app ==="
        $lines += (Get-Content -LiteralPath (Join-Path $reports "$app.txt")).Replace($run, '<run>')
    }
    [IO.File]::WriteAllLines($snapshot, $lines)

    Write-Host "Smoke checks passed ($Mode). Snapshot: $snapshot"
    Write-Host "Raw reports: $reports"
}

Invoke-FixtureSmoke
