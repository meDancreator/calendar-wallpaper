$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$fx  = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

& $csc `
  /target:winexe `
  /optimize+ `
  /out:"$PSScriptRoot\CalendarWallpaper.exe" `
  /reference:"$wpf\PresentationFramework.dll" `
  /reference:"$wpf\PresentationCore.dll" `
  /reference:"$wpf\WindowsBase.dll" `
  /reference:"$fx\System.Xaml.dll" `
  /reference:"$fx\System.Windows.Forms.dll" `
  /reference:"$fx\System.Drawing.dll" `
  /reference:"$fx\System.Runtime.Serialization.dll" `
  "$PSScriptRoot\CalendarWallpaper.cs"

if ($LASTEXITCODE -eq 0) {
    Write-Host "Build succeeded: $PSScriptRoot\CalendarWallpaper.exe"
} else {
    exit $LASTEXITCODE
}
