$ErrorActionPreference = 'Stop'
$work = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$base = Join-Path $env:LOCALAPPDATA 'ZedLocalPreview'
$preview = Join-Path $base 'tabs\ZedLocalPreview.exe'
$zedExe = Join-Path $env:LOCALAPPDATA 'Programs\Zed\Zed.exe'
$start = Join-Path ([Environment]::GetFolderPath('Programs')) 'Zed\Zed.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Zed.lnk'
$backup = Join-Path $base 'Zed-original.lnk'
$shell = New-Object -ComObject WScript.Shell
if (!(Test-Path -LiteralPath $preview) -or !(Test-Path -LiteralPath $zedExe)) { throw 'Missing Zed or preview' }
foreach ($link in @($start,$desktop)) {
    $shortcut = $shell.CreateShortcut($link)
    if (Test-Path -LiteralPath $link) {
        if ($shortcut.TargetPath -notin @($zedExe,$preview)) { throw "Unexpected target for $link" }
        if ($shortcut.TargetPath -eq $zedExe -and $link -eq $start -and !(Test-Path -LiteralPath $backup)) {
            Copy-Item -LiteralPath $link -Destination $backup
        }
    }
    $shortcut.TargetPath = $preview
    $shortcut.Arguments = '--launch'
    $shortcut.WorkingDirectory = $work
    $shortcut.IconLocation = "$zedExe,0"
    $shortcut.Description = 'Zed dengan Browser Preview dan Buka Folder'
    $shortcut.Save()
    $shell.CreateShortcut($link) | Select-Object FullName, TargetPath, Arguments, WorkingDirectory
}
