# Builds dist\Seek.exe, and with -Setup the installer that carries it, SeekBrowser-Setup.exe beside dist. Needs nothing installed: the compiler and the WebView2
# library come from Microsoft's packages on nuget.org, kept in your temp folder
# (a short path: the compiler does not run from a very long one).
param([string]$Packages = "$env:TEMP\seek-packages", [string]$Out = "$PSScriptRoot\dist", [switch]$Setup)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
function Get-Package1($id, $version) {
  $to = Join-Path $Packages $id
  if (Test-Path $to) { return $to }
  New-Item -ItemType Directory -Force $Packages | Out-Null
  $zip = "$to.zip"
  Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$id/$version/$id.$version.nupkg" -OutFile $zip -UseBasicParsing
  Expand-Archive $zip $to
  Remove-Item $zip
  $to
}
$wv = Get-Package1 'microsoft.web.webview2' '1.0.4443.33'
$cs = Get-Package1 'microsoft.net.compilers.toolset' '5.13.0'
New-Item -ItemType Directory -Force $Out | Out-Null
$core = "$wv\lib\net462\Microsoft.Web.WebView2.Core.dll"
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.Net.Http','System.IO.Compression','System.IO.Compression.FileSystem' | ForEach-Object { "/r:$fx\$_.dll" }
$res = Get-ChildItem "$PSScriptRoot\ui" -File | ForEach-Object { "/res:$($_.FullName),$($_.Name)" }
$src = Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object FullName
& "$cs\tasks\net472\csc.exe" /nologo /noconfig /nostdlib /target:winexe /platform:x64 /optimize+ /debug- /langversion:latest /nowarn:0108,0114,1998,4014,1701,1702 "/out:$Out\Seek.exe" "/win32manifest:$PSScriptRoot\src\app.manifest" "/win32icon:$PSScriptRoot\src\seek.ico" "/r:$core" $refs $res $src
if ($LASTEXITCODE) { exit $LASTEXITCODE }
Copy-Item $core, "$wv\runtimes\win-x64\native\WebView2Loader.dll", "$PSScriptRoot\src\Seek.exe.config", "$PSScriptRoot\LICENSE" $Out -Force
Copy-Item "$wv\LICENSE.txt" "$Out\WebView2-LICENSE.txt" -Force
'{0:n2} MB in {1}' -f ((Get-ChildItem $Out -File | Measure-Object Length -Sum).Sum / 1MB), $Out
if ($Setup) {
  $parts = 'Seek.exe', 'Seek.exe.config', 'Microsoft.Web.WebView2.Core.dll', 'WebView2Loader.dll', 'LICENSE', 'WebView2-LICENSE.txt' | ForEach-Object { "/res:$Out\$_,app/$_" }
  $to = Join-Path (Split-Path $Out) 'SeekBrowser-Setup.exe'
  & "$cs\tasks\net472\csc.exe" /nologo /noconfig /nostdlib /target:winexe /platform:x64 /optimize+ /debug- /langversion:latest "/out:$to" "/win32manifest:$PSScriptRoot\src\app.manifest" "/win32icon:$PSScriptRoot\src\seek.ico" $refs $parts "$PSScriptRoot\src\Version.cs" "$PSScriptRoot\setup\Setup.cs"
  if ($LASTEXITCODE) { exit $LASTEXITCODE }
  '{0:n2} MB in {1}' -f ((Get-Item $to).Length / 1MB), $to
}
