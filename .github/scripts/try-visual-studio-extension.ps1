# Installs the extension into this machine's Visual Studio and opens a settings file with a misspelt name; fails when Visual Studio's
# error list does not tell of it. A picture of the window goes to the "out" folder.
$ErrorActionPreference = "Stop"
$try = "$env:RUNNER_TEMP\try"
New-Item -ItemType Directory -Force "$try\game\.schemas", "$try\out" | Out-Null
Set-Content "$try\game\.schemas\settings.schema.json" '{ "type": "object", "additionalProperties": false, "properties": { "r.VSync": { "type": "boolean" } } }'
Set-Content "$try\game\Try.slsettings" "{`n  // The game's settings.`n  `"r.VSync`": true,`n  `"r.Vsink`": 12`n}"

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$ide = "$(& $vswhere -latest -property installationPath)\Common7\IDE"
$version = (& $vswhere -latest -property installationVersion).Split(".")[0]
$vsix = Get-ChildItem artifacts\bin\Straylight.Tools.VisualStudio\release\*.vsix | Select-Object -First 1
$install = Start-Process "$ide\VSIXInstaller.exe" -ArgumentList "/quiet", "/logFile:install.log", "`"$($vsix.FullName)`"" -Wait -PassThru
if ($install.ExitCode -ne 0) { Get-Content "$env:TEMP\install.log"; throw "The extension was not installed: $($install.ExitCode)." }

# The first start asks for settings and an account, so one goes before that sets them and ends by itself.
$first = Start-Process "$ide\devenv.exe" -ArgumentList "/resetsettings", "General.vssettings", "/command", "File.Exit" -PassThru
if (-not $first.WaitForExit(240000)) { $first | Stop-Process -Force; throw "The first start did not end." }
$studio = Start-Process "$ide\devenv.exe" -ArgumentList "`"$try\game\Try.slsettings`"" -PassThru

# The error list is reached by Visual Studio's own interfaces alone, which PowerShell can't call by itself.
$interop = "$ide\PublicAssemblies\Microsoft.VisualStudio.Interop.dll"
[System.Reflection.Assembly]::LoadFrom($interop) | Out-Null
Add-Type -ReferencedAssemblies $interop -TypeDefinition @"
public static class ErrorListText
{
    public static string Read(string program)
    {
        EnvDTE80.DTE2 studio = (EnvDTE80.DTE2)System.Runtime.InteropServices.Marshal.GetActiveObject(program);
        EnvDTE80.ErrorItems items = studio.ToolWindows.ErrorList.ErrorItems;
        string text = "";
        for (int i = 1; i <= items.Count; i++)
        {
            text += items.Item(i).Line + ": " + items.Item(i).Description + "\n";
        }
        return text;
    }
}
"@
$told = ""
for ($i = 0; $i -lt 18 -and -not $told; $i++) {
    Start-Sleep 10
    try { $told = [ErrorListText]::Read("VisualStudio.DTE.$version.0") } catch { "Not yet: $($_.Exception.Message)" }
}

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$of = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $studio.Id
foreach ($window in [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $of)) {
    "== $($window.Current.Name) ($($window.Current.ClassName))"
    foreach ($inner in $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $of) | Select-Object -First 150) {
        if ($inner.Current.Name) { "  $($inner.Current.ControlType.ProgrammaticName): $($inner.Current.Name)" }
    }
}
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$picture = New-Object System.Drawing.Bitmap $screen.Width, $screen.Height
[System.Drawing.Graphics]::FromImage($picture).CopyFromScreen(0, 0, 0, 0, $picture.Size)
$picture.Save("$try\out\Visual Studio.png")
$studio | Stop-Process -Force
"Visual Studio $version tells:"
$told
if (-not ($told -match "r\.Vsink")) { throw "Visual Studio does not tell of the misspelt name." }
