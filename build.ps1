param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
# The setup is the program itself: under this name it installs instead of opening.
$out = if ($Test) { Join-Path $root 'obj\RestAura-test.exe' } else { Join-Path $root 'Flix-RestAura-Setup.exe' }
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

# The font, the logo and the English words travel inside the program.
$assets = Get-ChildItem (Join-Path $root 'src\Ui\assets') -Include *.ttf, *.png -Recurse | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }

& "$fw\csc.exe" $assets "/resource:$root\src\Core\en.json,en.json" "/resource:$root\src\Core\ar.json,ar.json" "/resource:$root\src\Core\news.json,news.json" /nologo /codepage:65001 /target:winexe /optimize+ /warn:3 `
    "/out:$out" "/win32manifest:$manifest" "/win32icon:$root\RestAura.ico" "/resource:$root\src\Ui\UI.xaml,UI.xaml" $refs $src
if ($LASTEXITCODE -ne 0) { throw "build failed" }
"built $out"
if (-not $Test) {
    try { Copy-Item $out (Join-Path $root 'RestAura.exe') -Force; "built $(Join-Path $root 'RestAura.exe')" }
    catch { "RestAura.exe is open, so it was left as it is" }
}
