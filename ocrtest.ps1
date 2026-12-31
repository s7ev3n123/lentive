Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force integration | Out-Null
Copy-Item target/release/Lentive.exe integration
$cs=(Get-Content Glass.cs -Raw).Replace("app.Run(g);",(Get-Content ocrprobe.txt -Raw))
$cs|Set-Content integration\Probe.cs
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /resource:brand/lentive-logo-dark.png,logo.png /nologo /r:System.Net.Http.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:integration\Lentive.Editor.exe /r:$f\WPF\PresentationFramework.dll /r:$f\WPF\PresentationCore.dll /r:$f\WPF\WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll integration\Probe.cs Updates.cs
if(!$LASTEXITCODE){$p=Start-Process ./integration/Lentive.exe -WindowStyle Hidden -ArgumentList '--region' -PassThru; $p.WaitForExit(6000); $p.ExitCode; Get-Content ocr.log -ErrorAction SilentlyContinue | Select-Object -First 14}



