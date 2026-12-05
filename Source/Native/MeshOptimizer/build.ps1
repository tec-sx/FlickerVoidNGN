# Builds meshoptimizer (github.com/zeux/meshoptimizer, MIT), whose simplifier the builder makes characters' levels of detail with,
# for Windows into artifacts/native/win-x64, where the builder and its tests find it. Fetches its source into artifacts/native
# first; needs git, CMake and Visual Studio's C++ tools (the "Desktop development with C++" workload). Its C interface
# (meshoptimizer.h) is all the builder calls.
$ErrorActionPreference = 'Stop'
$meshoptimizerVersion = 'v1.2'

$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$native = Join-Path $root 'artifacts/native'
$source = Join-Path $native "meshoptimizer-$meshoptimizerVersion"
$build = Join-Path $native 'build-meshoptimizer-win-x64'
$output = Join-Path $native 'win-x64'

function Invoke-Native {
    param([string]$Command, [string[]]$Arguments)
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Command $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

# CMake from the path, else the one Visual Studio's C++ workload installs.
function Find-CMake {
    $onPath = Get-Command cmake -ErrorAction SilentlyContinue
    if ($onPath) {
        return $onPath.Source
    }

    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    if (Test-Path $vswhere) {
        $studio = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
        if ($studio) {
            $bundled = Join-Path $studio 'Common7/IDE/CommonExtensions/Microsoft/CMake/CMake/bin/cmake.exe'
            if (Test-Path $bundled) {
                return $bundled
            }
        }
    }

    throw 'CMake was not found: install Visual Studio''s "Desktop development with C++" workload, or CMake and the C++ build tools.'
}

if (-not (Test-Path $source)) {
    Invoke-Native git @('clone', '--depth', '1', '--branch', $meshoptimizerVersion, 'https://github.com/zeux/meshoptimizer.git', $source)
}

$cmake = Find-CMake
Invoke-Native $cmake @('-S', $source, '-B', $build, '-A', 'x64', '-DMESHOPT_BUILD_SHARED_LIBS=ON')
Invoke-Native $cmake @('--build', $build, '--config', 'Release', '--target', 'meshoptimizer', '--parallel')
New-Item -ItemType Directory -Force $output | Out-Null
Get-ChildItem -Path $build -Filter 'meshoptimizer.dll' -Recurse | Where-Object { $_.FullName -match 'Release' } | Copy-Item -Destination $output -Force
Write-Host "Built meshoptimizer into $output."
