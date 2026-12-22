param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = if ($Test) { Join-Path $root 'obj\RestAura-test.exe' } else { Join-Path $root 'RestAura.exe' }
New-Item -ItemType Directory -Force (Join-Path $root 'obj') | Out-Null

# The released build asks for administrator rights (drivers and Wi-Fi need them).
$level = if ($Test) { 'asInvoker' } else { 'requireAdministrator' }
$manifest = Join-Path $root "obj\$level.manifest"
@"
<?xml version="1.0" encoding="utf-8"?>
<assembly xmlns="urn:schemas-microsoft-com:asm.v1" manifestVersion="1.0">
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v3">
    <security><requestedPrivileges><requestedExecutionLevel level="$level" uiAccess="false"/></requestedPrivileges></security>
  </trustInfo>
  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
    <application><supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}"/></application>
  </compatibility>
  <application xmlns="urn:schemas-microsoft-com:asm.v3">
    <windowsSettings><dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true/pm</dpiAware></windowsSettings>
  </application>
</assembly>
"@ | Set-Content -Encoding utf8 $manifest

$refs = @("$fw\WPF\PresentationFramework.dll", "$fw\WPF\PresentationCore.dll", "$fw\WPF\WindowsBase.dll",
          "$fw\System.Xaml.dll", "$fw\System.Management.dll", "$fw\System.Web.Extensions.dll",
          "$fw\System.Windows.Forms.dll", "$fw\System.Xml.dll", "$fw\System.Core.dll", "$fw\System.Drawing.dll", "$fw\Microsoft.CSharp.dll") | ForEach-Object { "/r:$_" }
$src = Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object FullName

$fonts = foreach ($w in 'REGULAR', 'MEDIUM', 'BOLD') {
    $f = "$env:WINDIR\Fonts\DUBAI-$w.TTF"
    if (Test-Path $f) { "/resource:$f,Dubai-$w.ttf" }
}

& "$fw\csc.exe" $fonts /nologo /codepage:65001 /target:winexe /optimize+ /warn:3 `
    "/out:$out" "/win32manifest:$manifest" "/win32icon:$root\RestAura.ico" "/resource:$root\src\Ui\UI.xaml,UI.xaml" $refs $src
if ($LASTEXITCODE -ne 0) { throw "build failed" }
"built $out"
