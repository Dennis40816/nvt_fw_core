# Copyright (c) 2026 Dennis Liu. All rights reserved.
param([string]$Wrapper, [string]$Fixture)
$ErrorActionPreference = 'Stop'
$root = Join-Path $Fixture 'wrapper'
New-Item -ItemType Directory -Path $root | Out-Null
$prompt = Join-Path $root 'prompt.md'
Set-Content -LiteralPath $prompt -Value 'Synthetic read-only fixture' -Encoding utf8
function global:codex {
    # Consume input without emitting it; no installed CLI is invoked.
    $null = $input | Out-String
    $global:CodexArgs = @($args)
    $global:LASTEXITCODE = 0
}
function Assert-Tier([string]$Tier) {
    # Exactly one tier argument, given as a -c override.
    $tierArgs = @($global:CodexArgs | Where-Object { $_ -clike 'service_tier=*' })
    if ($tierArgs.Count -ne 1 -or $tierArgs[0] -cne "service_tier=`"$Tier`"") { throw "expected one $Tier service tier argument" }
    $index = [array]::IndexOf($global:CodexArgs, $tierArgs[0])
    if ($index -lt 1 -or $global:CodexArgs[$index - 1] -cne '-c') { throw "missing -c before the $Tier service tier" }
}
function Assert-LogLine([string]$LogPath, [string]$Line) {
    if (-not @(Get-Content -LiteralPath $LogPath -Encoding utf8).Contains($Line)) { throw "missing log line: $Line" }
}
# The sandbox can leave pytest's temp root with an access list that denies this account even listing it. This rule
# rebuilds that state, and the finally block removes it so the fixture stays deletable.
$deny = [Security.AccessControl.FileSystemAccessRule]::new(
    [Security.Principal.WindowsIdentity]::GetCurrent().Name, 'ListDirectory', 'Deny')
$lockedFolders = @()
try {
    foreach ($mode in 'read-only', 'workspace-write') {
        $dir = Join-Path $root $mode
        $cache = Join-Path $dir '.pytest_cache'
        New-Item -ItemType Directory -Path $cache -Force | Out-Null
        $sentinel = Join-Path $cache 'sentinel.txt'
        Set-Content -LiteralPath $sentinel -Value 'preserve existing cache' -Encoding utf8
        $before = (Get-FileHash -LiteralPath $sentinel -Algorithm SHA256).Hash
        $pytestTemp = Join-Path $dir 'pytest-of-tester'
        New-Item -ItemType Directory -Path (Join-Path $pytestTemp 'pytest-0') -Force | Out-Null
        $acl = Get-Acl -LiteralPath $pytestTemp
        $acl.AddAccessRule($deny)
        Set-Acl -LiteralPath $pytestTemp -AclObject $acl
        $lockedFolders += $pytestTemp
        $log = Join-Path $dir 'wrapper.log'
        & $Wrapper -PromptFile $prompt -Out (Join-Path $dir 'out.md') -Log $log -Sandbox $mode -Dir $dir
        if ((Get-FileHash -LiteralPath $sentinel -Algorithm SHA256).Hash -ne $before) { throw 'cache changed' }
        Assert-LogLine $log 'cache-residue-count=2'
        Assert-LogLine $log 'unreadable-count=1'
        Assert-LogLine $log "unreadable=$pytestTemp"
        Assert-Tier 'standard'
    }
}
finally {
    foreach ($folder in $lockedFolders) {
        $acl = Get-Acl -LiteralPath $folder
        $null = $acl.RemoveAccessRule($deny)
        Set-Acl -LiteralPath $folder -AclObject $acl
    }
}
$dir = Join-Path $root 'fast'
New-Item -ItemType Directory -Path $dir | Out-Null
$log = Join-Path $dir 'wrapper.log'
& $Wrapper -PromptFile $prompt -Out (Join-Path $dir 'out.md') -Log $log -Dir $dir -Fast
Assert-Tier 'fast'
if (Select-String -LiteralPath $log -Pattern '^(cache-residue|unreadable)' -Quiet) { throw 'clean folder reported residue' }
Remove-Item Function:\codex
Remove-Variable -Name CodexArgs -Scope Global
Write-Output 'PASS wrapper keeps caches, reports pytest residue and unreadable folders, standard tier by default, fast with -Fast'
