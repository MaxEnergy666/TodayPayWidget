param([switch]$Test,[switch]$Release,[switch]$Demo)
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$common=@("/nologo","/codepage:65001","/optimize+","/warn:4","/r:System.Xaml.dll","/r:System.Windows.Forms.dll","/r:System.Xml.Linq.dll")
$common+=@("WindowsBase","PresentationCore","PresentationFramework") | ForEach-Object {"/r:$fx\WPF\$_.dll"}
if ($Release) {
    & "$fx\csc.exe" @common /target:exe /out:makeicon.exe Icon.cs
    if ($LASTEXITCODE -ne 0) {exit 1}
    .\makeicon.exe
    if ($LASTEXITCODE -ne 0) {exit 1}
}
$common+=@("/win32manifest:app.manifest","/r:Microsoft.CSharp.dll","Payroll.cs","View.cs","Editor.cs","Widget.cs","MiniResize.cs","Wheels.cs","VisibilityKey.cs","SharedF8.cs","SignIn.cs","Program.cs")
$common+=@("Theme","Fields","Widget","Editor") | ForEach-Object {"/resource:$_.xaml,$_.xaml"}
if (Test-Path .\widget.ico) {$common+="/win32icon:widget.ico"}
if ($Demo) {
    & "$fx\csc.exe" /target:exe /out:demo.exe /main:TodayPay.Demo @common Demo.cs
    if ($LASTEXITCODE -ne 0) {exit 1}
    .\demo.exe
    exit $LASTEXITCODE
}
if ($Test) {
    & "$fx\csc.exe" /target:exe /out:verify.exe @common /main:TodayPay.Verify Verify.cs
    if ($LASTEXITCODE -ne 0) {exit 1}
    .\verify.exe
    if ($LASTEXITCODE -ne 0) {exit 1}
    & "$fx\csc.exe" /target:exe /out:check.exe /main:TodayPay.Check @common Check.cs
    if ($LASTEXITCODE -ne 0) {exit 1}
    .\check.exe
    exit $LASTEXITCODE
}
if ($Release) {$out="..\outputs\实时工资.exe"} else {$out="preview.exe"}
& "$fx\csc.exe" /target:winexe /out:$out @common
exit $LASTEXITCODE
