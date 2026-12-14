# Builds the project, and the engine it uses, from the command line: .\build.ps1 [--Debug | --Release] (Debug when neither is given).
$ErrorActionPreference = 'Stop'

$configuration = 'Debug'
foreach ($argument in $args) {
    switch -Regex ($argument) {
        '^--?debug$' { $configuration = 'Debug' }
        '^--?release$' { $configuration = 'Release' }
        default {
            Write-Error 'Usage: .\build.ps1 [--Debug | --Release]'
            exit 2
        }
    }
}

if (-not $env:FLICKERVOID_ENGINE) {
    Write-Error "Set FLICKERVOID_ENGINE to the engine's folder (the FlickerVoidNGN clone) first."
    exit 1
}

$solution = Get-ChildItem -Path $PSScriptRoot -Filter '*.slnx' | Where-Object { $_.Name -notlike '*.Local.slnx' } | Select-Object -First 1
dotnet build $solution.FullName --configuration $configuration --nologo --verbosity minimal
exit $LASTEXITCODE
