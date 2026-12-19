<#
.SYNOPSIS
    Sends a command to the open Unity Editor through the ClaudeBridge and prints the result,
    plus any new Console output.

.EXAMPLE
    ./tools/unity.ps1 ping
    ./tools/unity.ps1 exec HazardPay.EditorTools.TestRangeBuilder.BuildFromBridge
    ./tools/unity.ps1 screenshot overview
    ./tools/unity.ps1 play

.NOTES
    Commands: ping, status, refresh, menu <path>, play, stop, save, open <scene path>,
              exec <Namespace.Type.Method> [arg], screenshot [main|overview|scene] [file name]
#>
param(
    [Parameter(Mandatory = $true, Position = 0, ValueFromRemainingArguments = $true)]
    [string[]]$Command,
    [int]$TimeoutSec = 180
)

$ErrorActionPreference = 'Stop'
$bridge = Join-Path $PSScriptRoot '..\HazardPay\My project\ClaudeBridge'
$inbox = Join-Path $bridge 'inbox'
$outbox = Join-Path $bridge 'outbox'
$log = Join-Path $bridge 'console.log'

if (-not (Test-Path $inbox)) {
    Write-Output "Bridge folder not found at $bridge. Is Unity open with the project, and has ClaudeBridge.cs compiled?"
    exit 2
}

$text = ($Command -join ' ')
$id = (Get-Date).ToString('yyyyMMdd-HHmmss-fff')
$logStart = 0
if (Test-Path $log) { $logStart = (Get-Item $log).Length }

# Write to a temp name first, then rename, so Unity never reads a half-written command.
$tmp = Join-Path $inbox "$id.tmp"
[IO.File]::WriteAllText($tmp, $text)
Move-Item $tmp (Join-Path $inbox "$id.cmd")

$resultFile = Join-Path $outbox "$id.result"
$deadline = (Get-Date).AddSeconds($TimeoutSec)
while (-not (Test-Path $resultFile)) {
    if ((Get-Date) -gt $deadline) {
        Write-Output "TIMEOUT: Unity did not answer within $TimeoutSec s (it may be compiling, paused on a dialog, or closed)."
        exit 1
    }
    Start-Sleep -Milliseconds 250
}

Write-Output ("RESULT: " + [IO.File]::ReadAllText($resultFile))
Remove-Item $resultFile

if (Test-Path $log) {
    $fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite')
    try {
        if ($fs.Length -lt $logStart) { $logStart = 0 }
        [void]$fs.Seek($logStart, 'Begin')
        $reader = New-Object IO.StreamReader($fs)
        $new = $reader.ReadToEnd()
    }
    finally { $fs.Close() }
    if ($new.Trim()) {
        Write-Output "--- console ---"
        Write-Output $new.TrimEnd()
    }
}
