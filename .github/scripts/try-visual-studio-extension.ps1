# Installs the extension into this machine's Visual Studio, opens a settings file with a misspelt name and takes a picture; fails when
# the language server was not started.
$ErrorActionPreference = "Stop"
$try = "$env:RUNNER_TEMP\try"
$out = "$try\out"
New-Item -ItemType Directory -Force "$try\game\.schemas", $out | Out-Null
Set-Content "$try\game\.schemas\settings.schema.json" '{ "type": "object", "additionalProperties": false, "properties": { "r.VSync": { "type": "boolean", "description": "Waits for the screen." } } }'
Set-Content "$try\game\Try.slsettings" "{`n  // The game's settings.`n  `"r.VSync`": true,`n  `"r.Vsink`": 12`n}"
Set-Content "$try\game\Try.slscene" "{`n  // A scene.`n  `"entities`": [ { `"name`": `"Lamp`", `"at`": 1.5 } ]`n}"

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$studio = & $vswhere -latest -property installationPath
& $vswhere -latest -property catalog_productDisplayVersion
$vsix = Get-ChildItem artifacts\bin\Straylight.Tools.VisualStudio\release\*.vsix | Select-Object -First 1
$install = Start-Process "$studio\Common7\IDE\VSIXInstaller.exe" -ArgumentList "/quiet", "/logFile:install.log", "`"$($vsix.FullName)`"" -Wait -PassThru
Copy-Item "$env:TEMP\install.log" $out -ErrorAction SilentlyContinue
if ($install.ExitCode -ne 0) { throw "The extension was not installed: $($install.ExitCode)." }

$ide = Start-Process "$studio\Common7\IDE\devenv.exe" -ArgumentList "/log", "$out\ActivityLog.xml", "`"$try\game\Try.slscene`"", "`"$try\game\Try.slsettings`"" -PassThru
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$started = $false
for ($i = 0; $i -lt 12; $i++) {
    Start-Sleep 15
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = New-Object System.Drawing.Bitmap $screen.Width, $screen.Height
    [System.Drawing.Graphics]::FromImage($picture).CopyFromScreen(0, 0, 0, 0, $picture.Size)
    $picture.Save("$out\screen$i.png")
    $server = Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" | Where-Object { $_.CommandLine -like "*Straylight.Tools.Language*" }
    if ($server -and -not $started) { $started = $true; "The server runs after $(15 * ($i + 1)) s."; $i = [Math]::Max($i, 9) }
}
Get-ChildItem "$env:LOCALAPPDATA\Microsoft\VisualStudio\*\ComponentModelCache\*.err" -ErrorAction SilentlyContinue | Copy-Item -Destination $out
$ide | Stop-Process -Force
if (-not $started) { throw "Visual Studio did not start the language server." }
