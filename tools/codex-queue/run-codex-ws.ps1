# Copyright (c) 2026 Dennis Liu. All rights reserved.
param(
    [Parameter(Mandatory)][string]$PromptFile,
    [Parameter(Mandatory)][string]$Out,
    [Parameter(Mandatory)][string]$Log,
    [string]$Model = '',
    [string]$Effort = '',
    [string]$Sandbox = 'read-only', [string]$AddDirs = '', [Parameter(Mandatory)][string]$Dir,
    [switch]$Fast
)
$OutputEncoding = [Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$prompt = Get-Content -Raw -Encoding utf8 -LiteralPath $PromptFile; if (-not $prompt) { throw "empty prompt: $PromptFile" }
# Owner decision (2026-10-03): no model or effort is hard-coded. Without -Model/-Effort Codex uses its own default
# (~/.codex/config.toml, adjusted by the owner/commander); a task that needs another model or effort passes it for that one run.
$modelArgs = @(); if ($Model) { $modelArgs += '-m'; $modelArgs += $Model }; if ($Effort) { $modelArgs += '-c'; $modelArgs += "model_reasoning_effort=`"$Effort`"" }
# Owner decision (2026-11-15): runs use the standard service tier. Only work that blocks the critical path passes -Fast.
# The per-run argument replaces any tier in ~/.codex/config.toml, which stays unchanged. Codex warns that "standard" is
# not an advertised tier and leaves it out of the request, so the service uses its standard tier.
$tier = if ($Fast) { 'fast' } else { 'standard' }
$modelArgs += '-c'; $modelArgs += "service_tier=`"$tier`""
$modelLabel = if ($Model) { $Model } else { 'codex-default' }; $effortLabel = if ($Effort) { $Effort } else { 'codex-default' }
"start $(Get-Date -Format o) model=$modelLabel effort=$effortLabel tier=$tier out=$Out" | Out-File -Encoding utf8 $Log
$extra = @(); foreach ($d in $AddDirs.Split(';', [StringSplitOptions]::RemoveEmptyEntries)) { $extra += '--add-dir'; $extra += $d }
# Owner request (2026-10-02): nothing the sandbox creates may be undeletable by the commander.
# The sandbox creates pytest's cache folder with an access list this account cannot remove, so pytest
# inside Codex never writes that cache, and Python writes no bytecode folders into the worktree.
$env:PYTEST_ADDOPTS = '-p no:cacheprovider'
$env:PYTHONDONTWRITEBYTECODE = '1'
# A git command in the Codex shell that opens a pager or asks for credentials waits for a person who never comes.
# A run stood still for three hours this way (2026-12-13). Only the environment changes; no check is relaxed.
$env:GIT_PAGER = 'cat'
$env:PAGER = 'cat'
$env:GIT_TERMINAL_PROMPT = '0'
$sandboxEnv = @(
    '-c', 'shell_environment_policy.set.GIT_PAGER="cat"',
    '-c', 'shell_environment_policy.set.PAGER="cat"',
    '-c', 'shell_environment_policy.set.GIT_TERMINAL_PROMPT="0"',
    '-c', 'shell_environment_policy.set.PYTEST_ADDOPTS="-p no:cacheprovider"',
    '-c', 'shell_environment_policy.set.PYTHONDONTWRITEBYTECODE="1"',
    '-c', 'shell_environment_policy.set.AVALONIA_TELEMETRY_OPTOUT="1"',
    '-c', 'shell_environment_policy.set.DOTNET_CLI_UI_LANGUAGE="en"',
    '-c', 'shell_environment_policy.set.DOTNET_CLI_TELEMETRY_OPTOUT="1"',
    '-c', 'shell_environment_policy.set.DOTNET_NOLOGO="1"'
)
$prompt | codex exec @modelArgs @sandboxEnv -s $Sandbox @extra -C $Dir --skip-git-repo-check -o $Out *>> $Log
$code = $LASTEXITCODE
# The service sometimes ends a run with "Selected model is at capacity" (three times on 2026-10-02). The run's
# edits stay in the working tree, so the same prompt is sent again with a note to continue from the present state.
$resume = "NOTE FROM THE COMMANDER: an earlier attempt at this exact task was cut off by a service capacity error. Its edits may already be in the working tree. First inspect the present state (git status, git diff), keep what is right, and continue until the task's stop rules are met; do not start over.`n`n"
for ($attempt = 2; $attempt -le 4 -and $code -ne 0 -and -not (Test-Path -LiteralPath $Out); $attempt++) {
    if (-not (Select-String -LiteralPath $Log -Pattern 'at capacity' -Quiet)) { break }
    "retry attempt=$attempt after capacity error $(Get-Date -Format o)" | Out-File -Encoding utf8 -Append $Log
    Start-Sleep -Seconds 120
    ($resume + $prompt) | codex exec @modelArgs @sandboxEnv -s $Sandbox @extra -C $Dir --skip-git-repo-check -o $Out *>> $Log
    $code = $LASTEXITCODE
}
# Report pytest residue and unreadable folders without changing them, including in read-only tasks. The sandbox can give
# a folder it creates (.pytest_cache, or pytest's temp root pytest-of-<user>) an access list that denies this account
# even read access. Such a folder blocks removing the worktree, so the log names it for the commander.
$denied = @()
$folders = @(Get-ChildItem -LiteralPath $Dir -Force -Recurse -Directory -ErrorAction SilentlyContinue -ErrorVariable denied)
$left = @($folders | Where-Object { $_.Name -eq '.pytest_cache' -or $_.Name -like 'pytest-of-*' })
if ($left.Count) { "cache-residue-count=$($left.Count)" | Out-File -Encoding utf8 -Append $Log }
$unreadable = @($denied | Where-Object { $_.Exception -is [UnauthorizedAccessException] } |
    ForEach-Object { [string]$_.TargetObject } | Sort-Object -Unique)
if ($unreadable.Count) {
    "unreadable-count=$($unreadable.Count)" | Out-File -Encoding utf8 -Append $Log
    $unreadable | ForEach-Object { "unreadable=$_" } | Out-File -Encoding utf8 -Append $Log
}
"exit=$code end $(Get-Date -Format o)" | Out-File -Encoding utf8 -Append $Log
