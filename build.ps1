$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Set-Location $PSScriptRoot
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /out:VidrioPC.exe `
    /lib:"$fw\WPF" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll `
    src\Native.cs src\Config.cs src\Engine.cs src\Decor.cs src\Settings.cs src\App.cs
if ($LASTEXITCODE -eq 0) { Write-Host "OK -> $PSScriptRoot\VidrioPC.exe" }
