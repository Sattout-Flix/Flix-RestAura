# Builds the test version and lets it test itself in a folder of its own.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
& (Join-Path $root 'build.ps1') -Test
$box = Join-Path $root 'obj\selftest'
$test = Start-Process (Join-Path $root 'obj\RestAura-test.exe') -ArgumentList '--selftest', "`"$box`"" -PassThru
if (-not $test.WaitForExit(600000)) { $test.Kill(); throw 'the self test did not end' }
$report = Get-Content (Join-Path $box 'report.txt') -Encoding UTF8
$report | Where-Object { $_ -match '^(PASS|FAIL)' }
if (-not ($report -match '^PASS') -or ($report -match '^FAIL')) { throw 'the self test failed' }
