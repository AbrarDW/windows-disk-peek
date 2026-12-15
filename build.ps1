<#
.SYNOPSIS
  Builds dist\DiskPeek.exe. Needs only the C# compiler that ships with Windows.
.EXAMPLE
  .\build.ps1
  .\build.ps1 -Version 1.2.0
#>
param([ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version = '1.0.0')

$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'The .NET Framework C# compiler (csc.exe) was not found.' }

$dist = Join-Path $PSScriptRoot 'dist'
$exe = Join-Path $dist 'DiskPeek.exe'
$versionFile = Join-Path $dist 'Version.g.cs'
New-Item -ItemType Directory -Force $dist | Out-Null
Set-Content $versionFile "[assembly: System.Reflection.AssemblyVersion(`"$Version.0`")]" -Encoding utf8

try {
    & $csc /nologo /optimize+ /warnaserror+ /codepage:65001 /target:exe /platform:anycpu "/out:$exe" `
        "/win32icon:$PSScriptRoot\assets\icon.ico" "/win32manifest:$PSScriptRoot\src\app.manifest" `
        "/resource:$PSScriptRoot\index.html,index.html" `
        "$PSScriptRoot\src\Program.cs" "$PSScriptRoot\src\Scanner.cs" $versionFile
    if ($LASTEXITCODE -ne 0) { throw "Build failed (csc exit code $LASTEXITCODE)." }
} finally {
    Remove-Item $versionFile
}
Write-Host ("Built {0} ({1:N0} KB)" -f $exe, ((Get-Item $exe).Length / 1KB))
Write-Host "SHA-256 $((Get-FileHash $exe).Hash)"
