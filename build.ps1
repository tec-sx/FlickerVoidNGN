# Builds the engine's solution from the command line: .\build.ps1 [--Debug | --Release] (Debug when neither is given).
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

dotnet build (Join-Path $PSScriptRoot 'FlickerVoidNGN.slnx') --configuration $configuration --nologo --verbosity minimal
exit $LASTEXITCODE
