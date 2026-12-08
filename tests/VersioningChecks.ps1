$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $root 'version-tools.ps1')

$fixture = Join-Path $root ('artifacts\version-tests-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path (Join-Path $fixture 'releases') | Out-Null
$utf8 = New-Object Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $fixture 'VERSION'), "0.1.0`n", $utf8)
[IO.File]::WriteAllText(
    (Join-Path $fixture 'CHANGELOG.md'),
    "# Changelog`n`n## [Unreleased]`n`n## [0.1.0] - 2026-12-07`n`nOriginal notes.`n",
    $utf8
)
[IO.File]::WriteAllText(
    (Join-Path $fixture 'releases\0.1.0.md'),
    'Original version notes must remain unchanged.',
    $utf8
)
$notes = Join-Path $fixture 'next-notes.md'
[IO.File]::WriteAllText($notes, '- Improved version history and safe release preparation.', $utf8)
$original = (Get-FileHash -LiteralPath (Join-Path $fixture 'releases\0.1.0.md')).Hash

function Expect-GuardFailure([scriptblock]$Action, [string]$Name)
{
    $failed = $false
    try
    {
        & $Action | Out-Null
    }
    catch
    {
        $failed = $true
    }

    if (-not $failed)
    {
        throw "FAIL: $Name"
    }

    Write-Output "PASS: $Name"
}

& (Join-Path $root 'prepare-release.ps1') -Version 0.1.1 -NotesFile $notes -ProjectRoot $fixture
if ((Get-GuardVersion -ProjectRoot $fixture) -ne '0.1.1')
{
    throw 'New version was not prepared.'
}

& (Join-Path $root 'validate-release.ps1') -Tag v0.1.1 -ProjectRoot $fixture
if ((Get-FileHash -LiteralPath (Join-Path $fixture 'releases\0.1.0.md')).Hash -ne $original)
{
    throw 'Old release notes changed.'
}

Write-Output 'PASS: version preparation validates and preserves old notes'
Expect-GuardFailure {
    & (Join-Path $root 'validate-release.ps1') -Tag v0.1.2 -ProjectRoot $fixture
} 'tag/version mismatch rejected'
Expect-GuardFailure {
    & (Join-Path $root 'prepare-release.ps1') -Version 0.1.1 -NotesFile $notes -ProjectRoot $fixture
} 'duplicate version rejected'
Expect-GuardFailure {
    & (Join-Path $root 'prepare-release.ps1') -Version 0.0.9 -NotesFile $notes -ProjectRoot $fixture
} 'version downgrade rejected'
Expect-GuardFailure {
    & (Join-Path $root 'prepare-release.ps1') -Version 0.01.2 -NotesFile $notes -ProjectRoot $fixture
} 'ambiguous version syntax rejected'
Expect-GuardFailure {
    & (Join-Path $root 'package.ps1') -Version 99.0.0
} 'package cannot relabel a different binary version'
Write-Output 'All 6 version history checks passed.'
