#Requires -Version 7
# release.ps1 - releases the KillerSetup version named in KillerSetup.csproj.
#
#   .\release.ps1                      # the release
#   .\release.ps1 -DryRun              # a rehearsal: everything up to step 9, signed
#   .\release.ps1 -DryRun -SkipSign    # the same without signing
#
# The steps, their messages, the signing and the publishing come from build\kit\ReleaseSteps.ps1, which is the same in
# every Killer app. This file holds what only KillerSetup needs. Everything has to be committed and on origin first, and
# nothing leaves this PC before step 10.
#
# The step numbers are the same in every Killer app, so three are missing here and step 1 says which: 8 (KillerSetup's page
# belongs to killertools.net, not to this repository), 13 (thekiller.net doesn't list it yet) and 14 (no Microsoft Store
# listing yet). It is not on WinGet or Chocolatey, and never will be.
#
# When step 12 fails, the GitHub release is already public with every download, the DEB, RPM and AppImage included. Only
# apt, dnf and zypper don't have the new version yet. Steps 12 and 15 print the one command that finishes it. It can be
# run again as often as needed, until bin\Release is built again.
#
# No tests run here. test.ps1 does that, and step 2 reads the result it saved.

[CmdletBinding()]
param(
    [switch]$DryRun,
    # SHA1 thumbprint of the code-signing certificate (40 hex characters). Without it the certificate is found by name.
    [string]$CertThumbprint = '',
    [string]$CertName = 'Open Source Developer Stephen Riley',
    [switch]$SkipSign
)

$ErrorActionPreference = 'Stop'
Set-Location -Path $PSScriptRoot
. (Join-Path $PSScriptRoot 'build\kit\ReleaseSteps.ps1')

# ---------------------------------------------------------------------------------------------------------------------
Step 1    # Reading the version and options
Assert-ReleaseOptions -DryRun:$DryRun -SkipSign:$SkipSign
$csproj = Get-Content -Path 'KillerSetup.csproj' -Raw
if ($csproj -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') { Fail 'KillerSetup.csproj has no <Version>x.y.z</Version>.' }
$Version = $Matches[1]
$Tag = "v$Version"
if ($csproj -notmatch '<ReleaseDate>([0-9]{4}-[0-9]{2}-[0-9]{2})</ReleaseDate>') { Fail 'KillerSetup.csproj has no <ReleaseDate>yyyy-MM-dd</ReleaseDate>.' }
$projectDate = $Matches[1]
Write-Host "    KillerSetup $Tag"
Write-Host '    Not in this release: step 8 (no landing page here), step 13 (not on thekiller.net yet), step 14 (not in the Store yet)'

# ---------------------------------------------------------------------------------------------------------------------
Step 2    # Quick checks
$repo = Assert-ReleaseRepository -Version $Version -FactFiles @()
Assert-TestPass -Repository $PSScriptRoot -Helper (Join-Path $PSScriptRoot 'build\docs-only-tests.ps1') -HowToTest (
    "Run .\test.ps1 first. After a run in a Git clone on a VM, copy that clone's .git\killer-test-pass into .git here.")
if (-not $SkipSign) { Assert-SimplySign }
if (-not (Get-Command wsl -ErrorAction SilentlyContinue)) { Fail 'WSL is needed to build the Linux packages.' }

# The packages are published after the release is public, so that login and key are checked now.
$packageRepo = Join-Path (Split-Path $PSScriptRoot -Parent) 'killertools-apt'
try { & (Join-Path $packageRepo 'Test-PublishReady.ps1') }
catch { Fail "packages.killertools.net could not be published: $($_.Exception.Message)" }

# ---------------------------------------------------------------------------------------------------------------------
Step 3    # Text and package checks
Assert-ReleaseDate -Version $Version -ReleaseDate $projectDate | Out-Null
$notesFile = Join-Path $env:TEMP "KillerSetup-$Version-notes.md"
Save-ReleaseNotes -Version $Version -Path $notesFile
Assert-Translations 'Strings'
Assert-NoLongDashes

foreach ($project in 'KillerSetup.csproj', 'Linux\KillerSetup.Linux.csproj') {
    dotnet restore $project | Out-Null
    if ($LASTEXITCODE -ne 0) { Fail "The package restore of $project failed." }
    # The listing exits 0 even when it finds something, so its report is read instead.
    $scan = dotnet list $project package --vulnerable --include-transitive --format json | Out-String
    if ($LASTEXITCODE -ne 0) { Fail "The package vulnerability check of $project could not run." }
    try { $audit = $scan | ConvertFrom-Json }
    catch { Fail "The package vulnerability report of $project could not be read: $($_.Exception.Message)" }
    $vulnerable = @(foreach ($framework in @($audit.projects.frameworks)) {
        foreach ($package in @($framework.topLevelPackages) + @($framework.transitivePackages)) {
            if ($package -and @($package.vulnerabilities).Count) { "$($package.id) $($package.resolvedVersion)" }
        }
    })
    if ($vulnerable.Count) { Fail "$project has packages with a known vulnerability:`n$($vulnerable -join "`n")" }
}
Write-Host '    Packages: none has a known vulnerability'

# ---------------------------------------------------------------------------------------------------------------------
Step 4    # Building the Windows app
if (Test-Path 'bin\Release') { Remove-Item 'bin\Release' -Recurse -Force }
dotnet build KillerSetup.csproj -c Release --nologo -v quiet
if ($LASTEXITCODE -ne 0) { Fail 'The build failed.' }
$built = Join-Path $PSScriptRoot 'bin\Release\net48\KillerSetup.exe'
if (-not (Test-Path $built)) { Fail "The build made no $built." }
$fileVersion = (Get-Item $built).VersionInfo.FileVersion
if ($fileVersion -ne "$Version.0") { Fail "KillerSetup.exe says it is version $fileVersion, not $Version.0." }
# People download this one file, so its libraries have to be inside it. Costura names each one it packs.
if (-not [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($built)).Contains('costura.system.text.json.dll')) {
    Fail 'KillerSetup.exe does not carry its libraries. Check FodyWeavers.xml.'
}
Write-Host ('    KillerSetup.exe {0}, {1:N1} MB before signing' -f $fileVersion, ((Get-Item $built).Length / 1MB))

$outDir = Join-Path $PSScriptRoot 'bin\Release\net48\publish'
New-Item -ItemType Directory -Force $outDir | Out-Null
$exe = Join-Path $outDir 'KillerSetup.exe'
Copy-Item -LiteralPath $built -Destination $exe

# ---------------------------------------------------------------------------------------------------------------------
Step 5    # Signing and verifying
if ($SkipSign) { Write-Host '    -SkipSign: KillerSetup.exe is NOT signed. Do not release this build.' -ForegroundColor Red }
else { Invoke-CodeSign -Path $exe -Description 'KillerSetup' -Url 'https://killertools.net' -CertThumbprint $CertThumbprint -CertName $CertName }

# The same signed file under the names that tick an app, or all of them (Features/Wizard/StartChoice.cs). The apps come
# from the program's own list, so a new one gets its download too.
$apps = @([regex]::Matches((Get-Content -Path 'Features\Catalog\KillerApps.cs' -Raw), '(?m)^\s*new\("([A-Za-z]+)", "') | ForEach-Object { $_.Groups[1].Value })
if (-not $apps.Count) { Fail 'No app was found in Features\Catalog\KillerApps.cs, so the named downloads can''t be made.' }
$named = foreach ($name in @('All') + $apps) {
    $copy = Join-Path $outDir "KillerSetup-$name.exe"
    Copy-Item -LiteralPath $exe -Destination $copy
    $copy
}
Write-Host "    The same file is there $($named.Count) more times, for All and for $($apps -join ', ')"

# ---------------------------------------------------------------------------------------------------------------------
Step 6    # Building the other packages
# Their names carry no version, so download links never go stale.
Substep 'Linux'
try { & (Join-Path $PSScriptRoot 'build\package-linux.ps1') -Version $Version -OutputDir $outDir }
catch { Fail $_.Exception.Message }
$deb = Join-Path $outDir 'KillerSetup-linux-amd64.deb'
$rpm = Join-Path $outDir 'KillerSetup-linux-x86_64.rpm'
$appImage = Join-Path $outDir 'KillerSetup-x86_64.AppImage'
foreach ($file in $deb, $rpm, $appImage) { if (-not (Test-Path $file)) { Fail "This package was not made: $file" } }

# ---------------------------------------------------------------------------------------------------------------------
Step 7    # Source zip and checksums
# GitHub adds the source of the tag to every release by itself. The first line names the release, so an older signed list
# can't pass for a new one (Linux/Kit/LinuxUpdateRules.cs, SignedReleaseIsNewer).
$downloads = @($exe) + $named + @($deb, $rpm, $appImage)
$sumsLines = @("Version  $Version") + @(foreach ($file in $downloads) {
    '{0}  {1}' -f (Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path $file -Leaf)
})
$sumsFile = Join-Path $outDir 'SHA256SUMS.txt'
Set-Content -Path $sumsFile -Encoding ascii -Value ($sumsLines -join "`r`n")
Write-Host "    $($sumsLines -join "`n    ")"
$assets = $downloads + @(Save-SumsSignature $sumsFile -SkipSign:$SkipSign)

# ---------------------------------------------------------------------------------------------------------------------
Step 9    # Last stop before publishing
Stop-Rehearsal -Name 'KillerSetup' -Version $Version -Assets $assets -DryRun:$DryRun

# ---------------------------------------------------------------------------------------------------------------------
Step 10    # Pushing the commits and the tag
Publish-Commits -Name 'KillerSetup' -Version $Version -Branch $repo.Branch -Commit $repo.Commit

# ---------------------------------------------------------------------------------------------------------------------
Step 11    # Creating the GitHub release
New-GitHubRelease -Name 'KillerSetup' -Version $Version -NotesFile $notesFile -Assets $assets

# ---------------------------------------------------------------------------------------------------------------------
Step 12    # Adding the Linux packages to packages.killertools.net
$publishPackages = Join-Path $packageRepo 'Publish-Release.ps1'
Invoke-AfterRelease -What 'packages.killertools.net' -Retry "& '$publishPackages' -Repo KillerSetup -Tag $Tag -Deb '$deb' -Rpm '$rpm'" -Action {
    & $publishPackages -Repo KillerSetup -Tag $Tag -Deb $deb -Rpm $rpm
}

# ---------------------------------------------------------------------------------------------------------------------
Step 15    # What is live, and what is left
Show-ReleaseResult -Name 'KillerSetup' -Version $Version -Url "https://github.com/SteveTheKiller/KillerSetup/releases/tag/$Tag"
