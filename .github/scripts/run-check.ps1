<#
.SYNOPSIS
  Runs KlondikeDeluxe.exe --check and fails unless it passes.

.DESCRIPTION
  KlondikeDeluxe.exe is a Windows (GUI) program, so PowerShell would not wait for it on
  its own. This starts it from its own folder, waits (with a time limit), shows what it
  printed, and throws unless it exited 0 and reported "check ok".
#>
param(
    [Parameter(Mandatory)] [string] $Exe,
    [int] $TimeoutSeconds = 300
)
$ErrorActionPreference = 'Stop'

$Exe = (Resolve-Path $Exe).Path
$stdout = New-TemporaryFile
$stderr = New-TemporaryFile
try {
    Write-Host "Running $Exe --check"
    $process = Start-Process -FilePath $Exe -ArgumentList '--check' -WorkingDirectory (Split-Path $Exe) `
        -NoNewWindow -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    $null = $process.Handle   # keeps the exit code readable once the process has ended

    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        $process.Kill($true)
        throw "--check did not finish within $TimeoutSeconds s"
    }
    $process.WaitForExit()    # let the redirected output finish flushing

    $out = Get-Content $stdout -Raw -Encoding utf8
    $err = Get-Content $stderr -Raw -Encoding utf8
    if ($out) { Write-Host $out.TrimEnd() }
    if ($err) { Write-Host $err.TrimEnd() }

    if ($process.ExitCode -ne 0) { throw "--check exited with code $($process.ExitCode)" }
    if ($out -notmatch 'check ok') { throw '--check exited with 0 but did not report "check ok"' }
}
finally {
    Remove-Item $stdout, $stderr -ErrorAction SilentlyContinue
}
