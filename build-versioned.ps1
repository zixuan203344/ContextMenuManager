#requires -Version 7.0
[CmdletBinding()]
param(
    [switch]$Publish,
    [switch]$UseReleaseTags,
    [string]$ReleaseVersion,
    [string]$StatePath = "$PSScriptRoot/.build-version/last-successful.txt"
)

$ErrorActionPreference = 'Stop'
if ($ReleaseVersion -and $UseReleaseTags) {
    throw 'Use either -ReleaseVersion or -UseReleaseTags.'
}
$StatePath = [IO.Path]::GetFullPath($StatePath)
$stateDir = [IO.Path]::GetDirectoryName($StatePath)
[void][IO.Directory]::CreateDirectory($stateDir)

function Get-NextVersion([version]$Previous) {
    $parts = @($Previous.Major, $Previous.Minor, $Previous.Build, $Previous.Revision)
    for ($index = 3; $index -gt 0; $index--) {
        $parts[$index]++
        if ($parts[$index] -lt 16) { return $parts -join '.' }
        $parts[$index] = 0
    }
    $parts[0]++
    if ($parts[0] -ge 65535) { throw 'The assembly version counter is exhausted.' }
    return $parts -join '.'
}

function Read-Version([string]$Value) {
    $parsed = $null
    if ($Value -notmatch '^\d+\.\d+\.\d+\.\d+$' -or ![version]::TryParse($Value, [ref]$parsed) -or
        $parsed.Major -lt 5 -or $parsed.Major -ge 65535 -or $parsed.Minor -ge 16 -or
        $parsed.Build -ge 16 -or $parsed.Revision -ge 16) {
        throw "Invalid build version: $Value"
    }
    return $parsed
}

# Keep the lock for the entire build so concurrent runs cannot issue the same version.
$stateLock = $null
for ($attempt = 0; $attempt -lt 240 -and !$stateLock; $attempt++) {
    try {
        $stateLock = [IO.File]::Open("$StatePath.lock", 'OpenOrCreate', 'ReadWrite', 'None')
    } catch [IO.IOException] {
        if ($attempt -eq 239) { throw }
        Start-Sleep -Milliseconds 250
    }
}

try {
    $previous = $null
    if ([IO.File]::Exists($StatePath)) {
        $previous = Read-Version ([IO.File]::ReadAllText($StatePath).Trim())
    }
    if ($UseReleaseTags) {
        $tags = git -C $PSScriptRoot tag --list
        if ($LASTEXITCODE -ne 0) { throw 'Could not read release tags.' }
        foreach ($tag in $tags) {
            if ($tag -notmatch '^\d+\.\d+\.\d+\.\d+$') { continue }
            try { $candidate = Read-Version $tag } catch { continue }
            if ($null -eq $previous -or $candidate -gt $previous) { $previous = $candidate }
        }
    }

    $version = if ($ReleaseVersion) { (Read-Version $ReleaseVersion).ToString() }
        elseif ($null -eq $previous) { '5.0.0.0' }
        else { Get-NextVersion $previous }
    if ($ReleaseVersion -and $ReleaseVersion -cne $version) {
        throw "Use the canonical version format: $version"
    }
    if ($Publish) {
        dotnet publish (Join-Path $PSScriptRoot 'ContextMenuManager/ContextMenuManager.csproj') -c Release -p:PublishProfile=Net10.0-Win64.pubxml "-p:Version=$version"
    } else {
        dotnet build (Join-Path $PSScriptRoot 'ContextMenuManager.sln') -c Release "-p:Version=$version"
    }
    if ($LASTEXITCODE -ne 0) { throw "Build failed for $version. The version counter was not advanced." }

    if ($null -eq $previous -or [version]$version -gt $previous) {
        $stateTemp = "$StatePath.$PID.tmp"
        try {
            [IO.File]::WriteAllText($stateTemp, "$version`n")
            [IO.File]::Move($stateTemp, $StatePath, $true)
        } finally {
            if ([IO.File]::Exists($stateTemp)) { [IO.File]::Delete($stateTemp) }
        }
    }
    if ($Publish -and $env:GITHUB_OUTPUT) {
        "version=$version" | Out-File -FilePath $env:GITHUB_OUTPUT -Encoding utf8 -Append
    }
    Write-Host "Built ContextMenuManager $version"
} finally {
    if ($stateLock) { $stateLock.Dispose() }
}
