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
$told = @()
for ($i = 0; $i -lt 18 -and $told.Count -eq 0; $i++) {
    Start-Sleep 10
    try {
        $dte = [System.Runtime.InteropServices.Marshal]::GetActiveObject("VisualStudio.DTE.$version.0")
        $list = $dte.ToolWindows.ErrorList
        $list.Parent.Activate()
        $list.ShowErrors = $true
        $items = $list.ErrorItems
        for ($item = 1; $item -le $items.Count; $item++) { $told += "$($items.Item($item).Line): $($items.Item($item).Description)" }
    }
    catch { "Visual Studio is busy: $($_.Exception.Message)" }
}

"The document: $($dte.ActiveDocument.FullName), $($dte.ActiveDocument.Language)"
foreach ($pane in $dte.ToolWindows.OutputWindow.OutputWindowPanes) {
    $document = $pane.TextDocument
    "== $($pane.Name)"
    $document.StartPoint.CreateEditPoint().GetText($document.EndPoint)
}
Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" | ForEach-Object { "$($_.ProcessId) $($_.CreationDate) $($_.CommandLine)" }
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$picture = New-Object System.Drawing.Bitmap $screen.Width, $screen.Height
[System.Drawing.Graphics]::FromImage($picture).CopyFromScreen(0, 0, 0, 0, $picture.Size)
$picture.Save("$try\out\Visual Studio.png")
$studio | Stop-Process -Force
"Visual Studio $version tells:"
$told
if (-not ($told -match "r\.Vsink")) { throw "Visual Studio does not tell of the misspelt name." }
