Set-Location $PSScriptRoot
$cs=(Get-Content Glass.cs -Raw).Replace('app.Run(g);','g.Opacity=0;g.Topmost=false;g.Loaded+=delegate{File.WriteAllText("hang.log","blocked");System.Threading.Thread.Sleep(4500);Environment.Exit(5);};app.Run(g);').Replace('var bytes = input.ReadBytes(w * h * 4);','var bytes=new byte[w*h*4];').Replace('static void EmergencyExit()', '[DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();[DllImport("user32.dll")]static extern bool PostThreadMessageW(uint thread,uint message,UIntPtr wp,IntPtr lp);static void EmergencyExit()').Replace('MSG msg;', 'uint id=GetCurrentThreadId();System.Threading.Tasks.Task.Run(()=>{System.Threading.Thread.Sleep(900);PostThreadMessageW(id,0x312,(UIntPtr)91,IntPtr.Zero);}); MSG msg;')
$cs|Set-Content ExitTest.cs
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /nologo /r:System.Net.Http.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll /target:exe /platform:x64 /debug /codepage:65001 /out:ExitTest.exe /r:$f\WPF\PresentationFramework.dll /r:$f\WPF\PresentationCore.dll /r:$f\WPF\WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ExitTest.cs Updates.cs
if(!$LASTEXITCODE){$time=Measure-Command {./ExitTest.exe 0 0 600 400}; $LASTEXITCODE;$time.TotalSeconds;Get-Content hang.log}

