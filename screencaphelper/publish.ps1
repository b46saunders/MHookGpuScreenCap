[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$locationPushed = $false
$scriptExitCode = 0

function Invoke-DotNet {
    param(
        [Parameter(Mandatory)]
        [string] $Stage,

        [Parameter(Mandatory)]
        [string[]] $Arguments
    )

    Write-Host "==> $Stage"
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Stage failed with exit code $LASTEXITCODE."
    }
}

try {
    $directorySeparators = [char[]]@(
        [System.IO.Path]::DirectorySeparatorChar,
        [System.IO.Path]::AltDirectorySeparatorChar
    )
    $scriptDirectory = [System.IO.Path]::GetFullPath($PSScriptRoot).TrimEnd($directorySeparators)
    $solutionPath = [System.IO.Path]::GetFullPath((Join-Path $scriptDirectory 'ScreenCapHelper.sln'))
    $projectPath = [System.IO.Path]::GetFullPath((Join-Path $scriptDirectory 'src\ScreenCapHelper\ScreenCapHelper.csproj'))
    $unitTestProjectPath = [System.IO.Path]::GetFullPath((Join-Path $scriptDirectory 'tests\ScreenCapHelper.Tests\ScreenCapHelper.Tests.csproj'))
    $appSettingsSource = [System.IO.Path]::GetFullPath((Join-Path $scriptDirectory 'src\ScreenCapHelper\appsettings.json'))
    $nugetConfigPath = [System.IO.Path]::GetFullPath((Join-Path $scriptDirectory '..\NuGet.Config'))
    $publishDirectory = [System.IO.Path]::GetFullPath((Join-Path $scriptDirectory 'publish')).TrimEnd($directorySeparators)
    $expectedPublishDirectory = [System.IO.Path]::GetFullPath("$scriptDirectory$([System.IO.Path]::DirectorySeparatorChar)publish").TrimEnd($directorySeparators)

    if (-not [string]::Equals(
        [System.IO.Path]::GetFileName($scriptDirectory),
        'screencaphelper',
        [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "The script directory is not the expected screencaphelper directory: $scriptDirectory"
    }

    $publishParent = [System.IO.Directory]::GetParent($publishDirectory)
    if ($null -eq $publishParent -or
        -not [string]::Equals($publishDirectory, $expectedPublishDirectory, [System.StringComparison]::OrdinalIgnoreCase) -or
        -not [string]::Equals($publishParent.FullName.TrimEnd($directorySeparators), $scriptDirectory, [System.StringComparison]::OrdinalIgnoreCase) -or
        -not [string]::Equals([System.IO.Path]::GetFileName($publishDirectory), 'publish', [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to use unexpected publish directory: $publishDirectory"
    }

    foreach ($requiredFile in @($solutionPath, $projectPath, $unitTestProjectPath, $appSettingsSource, $nugetConfigPath)) {
        if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
            throw "Required file was not found: $requiredFile"
        }
    }

    Push-Location -LiteralPath $scriptDirectory
    $locationPushed = $true

    Invoke-DotNet -Stage 'Restore solution' -Arguments @(
        'restore', $solutionPath,
        '--configfile', $nugetConfigPath
    )
    Invoke-DotNet -Stage 'Build Release' -Arguments @(
        'build', $solutionPath,
        '--no-restore',
        '--configuration', 'Release'
    )
    Invoke-DotNet -Stage 'Test Release' -Arguments @(
        'test', $unitTestProjectPath,
        '--no-restore',
        '--no-build',
        '--configuration', 'Release'
    )
    Invoke-DotNet -Stage 'Restore win-x64 publish assets' -Arguments @(
        'restore', $projectPath,
        '--configfile', $nugetConfigPath,
        '--runtime', 'win-x64'
    )

    Write-Host '==> Recreate publish directory'
    if (Test-Path -LiteralPath $publishDirectory) {
        $existingPublishItem = Get-Item -LiteralPath $publishDirectory -Force
        if (-not $existingPublishItem.PSIsContainer) {
            throw "The publish target exists but is not a directory: $publishDirectory"
        }
        if (($existingPublishItem.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw "Refusing to recursively remove a publish directory reparse point: $publishDirectory"
        }

        Remove-Item -LiteralPath $publishDirectory -Recurse -Force
    }
    $null = New-Item -ItemType Directory -Path $publishDirectory

    Invoke-DotNet -Stage 'Publish win-x64 self-contained single-file executable' -Arguments @(
        'publish', $projectPath,
        '--no-restore',
        '--configuration', 'Release',
        '--runtime', 'win-x64',
        '--self-contained', 'true',
        '--output', $publishDirectory,
        '-p:PublishSingleFile=true',
        '-p:DebugSymbols=false',
        '-p:DebugType=None'
    )

    Write-Host '==> Copy appsettings.json'
    $appSettingsDestination = Join-Path $publishDirectory 'appsettings.json'
    Copy-Item -LiteralPath $appSettingsSource -Destination $appSettingsDestination -Force

    $executablePath = Join-Path $publishDirectory 'ScreenCapHelper.exe'
    foreach ($artifact in @($executablePath, $appSettingsDestination)) {
        if (-not (Test-Path -LiteralPath $artifact -PathType Leaf)) {
            throw "Required publish artifact was not found: $artifact"
        }
    }

    $sourceSettingsHash = (Get-FileHash -LiteralPath $appSettingsSource -Algorithm SHA256).Hash
    $publishedSettingsHash = (Get-FileHash -LiteralPath $appSettingsDestination -Algorithm SHA256).Hash
    if (-not [string]::Equals($sourceSettingsHash, $publishedSettingsHash, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw 'Published appsettings.json does not match the committed source file.'
    }

    Write-Host '==> Publish artifacts'
    Get-ChildItem -LiteralPath $publishDirectory -File |
        Sort-Object Name |
        ForEach-Object { Write-Host ("{0} ({1} bytes)" -f $_.Name, $_.Length) }

    Write-Host "Publish completed: $publishDirectory"
}
catch {
    [Console]::Error.WriteLine("Publish failed: $($_.Exception.Message)")
    $scriptExitCode = 1
}
finally {
    if ($locationPushed) {
        Pop-Location
    }
}

if ($scriptExitCode -ne 0) {
    exit $scriptExitCode
}
