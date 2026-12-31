$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$kit=(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
$rc=Get-ChildItem "$kit\bin\*\x64\rc.exe" | Sort-Object FullName -Descending | Select-Object -First 1
New-Item -ItemType Directory -Force target | Out-Null
& $rc.FullName /nologo /fo target/Lentive.res Lentive.rc
if ($LASTEXITCODE) {throw 'Resource build failed'}
cargo rustc --release --locked -- -C "link-arg=$PSScriptRoot\target\Lentive.res"
if ($LASTEXITCODE) {throw 'Rust build failed'}
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /nologo /r:System.Net.Http.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:brand/favicon.ico /resource:brand/lentive-logo-dark.png,logo.png /out:target/release/Lentive.Editor.exe /r:$f\WPF\PresentationFramework.dll /r:$f\WPF\PresentationCore.dll /r:$f\WPF\WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll Glass.cs Updates.cs
if ($LASTEXITCODE) {throw 'UI build failed'}

