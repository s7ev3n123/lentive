param([switch]$Real)
Set-Location $PSScriptRoot
$cs=(Get-Content Glass.cs -Raw).Replace('app.Run(g);',(Get-Content dragtest.txt -Raw)).Replace('e.GetPosition(root)','testPoint').Replace('Point start, end;', 'Point start, end, testPoint;').Replace('var bytes = input.ReadBytes(w * h * 4);','var bytes=new byte[w*h*4];for(int i=0;i<bytes.Length;i++)bytes[i]=204;').Replace('MessageBox.Show(e.Exception.Message, "Линза");','File.WriteAllText("bad.txt",e.Exception.ToString());Environment.Exit(1);')
if(!$Real){$cs=$cs.Replace('root.CaptureMouse()', 'InjectMove()').Replace('void MoveTo(Point p)','bool InjectMove(){root.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseMoveEvent});return true;} void MoveTo(Point p)')}
$cs|Set-Content Drag.cs
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /resource:brand/lentive-logo-dark.png,logo.png /nologo /r:System.Net.Http.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll /target:exe /platform:x64 /debug /codepage:65001 /out:Drag.exe /r:$f\WPF\PresentationFramework.dll /r:$f\WPF\PresentationCore.dll /r:$f\WPF\WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll Drag.cs Updates.cs
if(!$LASTEXITCODE){./Drag.exe 0 0 1000 600;Get-Content drag.log -First 5}


