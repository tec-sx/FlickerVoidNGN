# Installs the extension into this machine's Visual Studio and opens a settings file with a misspelt name; fails when the language
# server was not started. Pictures and logs go to the "out" folder.
$ErrorActionPreference = "Stop"
$try = "$env:RUNNER_TEMP\try"
$out = "$try\out"
New-Item -ItemType Directory -Force "$try\game\.schemas", $out | Out-Null
Set-Content "$try\game\.schemas\settings.schema.json" '{ "type": "object", "additionalProperties": false, "properties": { "r.VSync": { "type": "boolean", "description": "Waits for the screen." } } }'
Set-Content "$try\game\Try.slsettings" "{`n  // The game's settings.`n  `"r.VSync`": true,`n  `"r.Vsink`": 12`n}"

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$ide = "$(& $vswhere -latest -property installationPath)\Common7\IDE"
$vsix = Get-ChildItem artifacts\bin\Straylight.Tools.VisualStudio\release\*.vsix | Select-Object -First 1
Add-Type -AssemblyName System.IO.Compression.FileSystem, System.Windows.Forms, System.Drawing
"== The extension holds"
[System.IO.Compression.ZipFile]::OpenRead($vsix.FullName).Entries.FullName
$install = Start-Process "$ide\VSIXInstaller.exe" -ArgumentList "/quiet", "/logFile:install.log", "`"$($vsix.FullName)`"" -Wait -PassThru
if ($install.ExitCode -ne 0) { Get-Content "$env:TEMP\install.log"; throw "The extension was not installed: $($install.ExitCode)." }

# The first start asks for settings and an account, so one goes before that sets them and ends by itself.
$first = Start-Process "$ide\devenv.exe" -ArgumentList "/resetsettings", "General.vssettings", "/command", "File.Exit" -PassThru
if (-not $first.WaitForExit(240000)) { "The first start did not end: '$($first.MainWindowTitle)'."; $first | Stop-Process -Force }
$studio = Start-Process "$ide\devenv.exe" -ArgumentList "/log", "$out\ActivityLog.xml", "`"$try\game\Try.slsettings`"" -PassThru
$server = $null
for ($i = 0; $i -lt 16 -and -not $server; $i++) {
    Start-Sleep 10
    $server = Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" | Where-Object { $_.CommandLine -like "*Straylight.Tools.Language*" }
}

Start-Sleep 15
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$picture = New-Object System.Drawing.Bitmap $screen.Width, $screen.Height
[System.Drawing.Graphics]::FromImage($picture).CopyFromScreen(0, 0, 0, 0, $picture.Size)
$picture.Save("$out\Visual Studio.png")
"== Windows"
Get-Process | Where-Object { $_.MainWindowTitle } | ForEach-Object { "$($_.ProcessName): $($_.MainWindowTitle)" }
$studio | Stop-Process -Force
Get-ChildItem "$env:TEMP\VSLogs" -Recurse -Filter "*Straylight*" -ErrorAction SilentlyContinue | Copy-Item -Destination $out
Get-ChildItem "$env:LOCALAPPDATA\Microsoft\VisualStudio\*\ComponentModelCache\*.err" -ErrorAction SilentlyContinue | Copy-Item -Destination $out
"== What the logs tell of it"
Get-ChildItem $out -File -Exclude *.png | ForEach-Object { "$($_.Name) $($_.Length)" }
Get-ChildItem $out -File -Exclude *.png | Select-String "Straylight" -Context 0, 4 | Select-Object -First 40 | Out-String -Width 400
if (-not $server) { throw "Visual Studio did not start the language server." }
"The server runs: $($server.CommandLine)"
