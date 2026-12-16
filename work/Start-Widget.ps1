[CmdletBinding()]
param(
    [string]$Path
)

$ErrorActionPreference = 'Stop'
if (-not $Path) {
    # A release ZIP keeps the launcher beside the executable.
    $candidates = @(
        (Join-Path $PSScriptRoot '实时工资.exe')
        (Join-Path $PSScriptRoot 'TodayPayWidget.exe')
        (Join-Path $env:LOCALAPPDATA 'Programs\TodayPayWidget\实时工资.exe')
        (Join-Path $PSScriptRoot '..\outputs\实时工资.exe')
    )
    $Path = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    if (-not $Path) { throw '未找到实时工资程序，请解压完整的 ZIP 包，或用 -Path 指定程序路径。' }
}
$app = Get-Item -LiteralPath $Path
if ($app.PSIsContainer -or $app.Extension -ne '.exe' -or $app.VersionInfo.ProductName -ne '实时工资') {
    throw '请选择实时工资的可执行文件。'
}

# Leave a running instance alone, including one hidden with F8 or F9.
$session = (Get-Process -Id $PID).SessionId
function Get-RunningPayWidget {
    $names = @($app.BaseName, '实时工资', 'TodayPayWidget') | Select-Object -Unique
    Get-Process -Name $names -ErrorAction SilentlyContinue |
        Where-Object { $_.SessionId -eq $session -and $_.Product -eq '实时工资' } |
        Select-Object -First 1
}
$widget = Get-RunningPayWidget
if (-not $widget) {
    # Ask the interactive desktop to open the app, as when double-clicking it.
    # Starting the EXE directly ties its lifetime to a managed build terminal.
    Start-Process -FilePath (Join-Path $env:WINDIR 'explorer.exe') -ArgumentList ('"{0}"' -f $app.FullName)
    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    do {
        Start-Sleep -Milliseconds 150
        $widget = Get-RunningPayWidget
    } until ($widget -or [DateTime]::UtcNow -ge $deadline)
    if (-not $widget) { throw '未检测到实时工资进程，请在 Windows 桌面双击程序启动。' }
}
$widget | Select-Object Id, ProcessName, Path
