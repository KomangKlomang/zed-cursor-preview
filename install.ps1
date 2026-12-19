$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '.')).Path
$panelProject = Join-Path $repoRoot '.zed\panel\ZedLocalPreview.csproj'
$installRoot = Join-Path $env:LOCALAPPDATA 'ZedLocalPreview'
$previewExe = Join-Path $installRoot 'tabs\ZedLocalPreview.exe'
$zedConfig = Join-Path $env:APPDATA 'Zed'
$zedExe = Join-Path $env:LOCALAPPDATA 'Programs\Zed\Zed.exe'

if (!(Test-Path -LiteralPath $panelProject)) { throw "Panel project tidak ditemukan: $panelProject" }
if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'dotnet SDK belum terpasang. Pasang .NET SDK 8 atau yang lebih baru.' }
if (!(Test-Path -LiteralPath $zedExe)) {
    $zedCommand = Get-Command zed -ErrorAction SilentlyContinue
    if ($zedCommand) { $zedExe = $zedCommand.Source }
}
if (!(Test-Path -LiteralPath $zedExe)) { throw 'Zed tidak ditemukan. Pasang Zed terlebih dahulu.' }

New-Item -ItemType Directory -Force -Path $installRoot,$zedConfig | Out-Null
Get-Process -Name ZedLocalPreview -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -eq $previewExe } |
    Stop-Process -Force
dotnet restore $panelProject --source https://api.nuget.org/v3/index.json
if ($LASTEXITCODE -ne 0) { throw 'dotnet restore gagal.' }
dotnet publish $panelProject -c Release --no-restore -o (Join-Path $installRoot 'tabs')
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish gagal. Tutup preview lalu jalankan installer lagi.' }
if (!(Test-Path -LiteralPath $previewExe)) { throw "Build panel gagal: $previewExe" }

function Read-JsonArray($path) {
    if (!(Test-Path -LiteralPath $path)) { return @() }
    $raw = Get-Content -LiteralPath $path -Raw
    if ([string]::IsNullOrWhiteSpace($raw)) { return @() }
    return @($raw | ConvertFrom-Json)
}

function Write-Json($path,$value) {
    ConvertTo-Json -InputObject $value -Depth 30 | Set-Content -LiteralPath $path -Encoding UTF8
}

$tasksPath = Join-Path $zedConfig 'tasks.json'
$tasks = @(Read-JsonArray $tasksPath)
$tasks = [System.Collections.ArrayList]@($tasks | Where-Object { $_.label -ne 'Zed Preview - Pilih elemen' })
[void]$tasks.Add([pscustomobject]@{
    label = 'Zed Preview - Pilih elemen'
    command = $previewExe
    args = @('--toggle')
    save = 'current'
    reveal = 'never'
    allow_concurrent_runs = $true
    show_command = $false
    show_summary = $false
})
Write-Json $tasksPath $tasks

$keymapPath = Join-Path $zedConfig 'keymap.json'
$keymap = [System.Collections.ArrayList]@(Read-JsonArray $keymapPath)
$workspace = @($keymap | Where-Object { $_.context -eq 'Workspace' }) | Select-Object -First 1
if (!$workspace) {
    $workspace = [pscustomobject]@{ context = 'Workspace'; bindings = [pscustomobject]@{} }
    [void]$keymap.Add($workspace)
}
if (!$workspace.bindings) { $workspace | Add-Member -NotePropertyName bindings -NotePropertyValue ([pscustomobject]@{}) }
$workspace.bindings | Add-Member -Force -NotePropertyName 'ctrl-alt-p' -NotePropertyValue @('task::Spawn', [pscustomobject]@{ task_name = 'Zed Preview - Pilih elemen' })
$workspace.bindings | Add-Member -Force -NotePropertyName f16 -NotePropertyValue 'agent::FocusAgent'
$workspace.bindings | Add-Member -Force -NotePropertyName f19 -NotePropertyValue 'project_panel::ToggleFocus'
$workspace.bindings | Add-Member -Force -NotePropertyName f20 -NotePropertyValue 'workspace::ResetOpenDocksSize'
$workspace.bindings | Add-Member -Force -NotePropertyName 'ctrl-alt-a' -NotePropertyValue 'agent::FocusAgent'
$agent = @($keymap | Where-Object { $_.context -eq 'AcpThread > Editor' }) | Select-Object -First 1
if (!$agent) {
    $agent = [pscustomobject]@{ context = 'AcpThread > Editor'; bindings = [pscustomobject]@{} }
    [void]$keymap.Add($agent)
}
$agent.bindings | Add-Member -Force -NotePropertyName f17 -NotePropertyValue 'editor::MoveToEnd'
$agent.bindings | Add-Member -Force -NotePropertyName f18 -NotePropertyValue 'editor::Paste'
Write-Json $keymapPath $keymap

$settingsPath = Join-Path $zedConfig 'settings.json'
$settings = if (Test-Path -LiteralPath $settingsPath) {
    Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
} else {
    [pscustomobject]@{}
}
$settings | Add-Member -Force -NotePropertyName base_keymap -NotePropertyValue 'Cursor'
$settings | Add-Member -Force -NotePropertyName restore_on_startup -NotePropertyValue 'last_workspace'
$settings | Add-Member -Force -NotePropertyName bottom_dock_layout -NotePropertyValue 'right_aligned'
foreach ($panelName in @('agent','project_panel')) {
    if (!$settings.$panelName) {
        $settings | Add-Member -Force -NotePropertyName $panelName -NotePropertyValue ([pscustomobject]@{})
    }
    $settings.$panelName | Add-Member -Force -NotePropertyName button -NotePropertyValue $true
}
$settings.agent | Add-Member -Force -NotePropertyName enabled -NotePropertyValue $true
$settings.agent | Add-Member -Force -NotePropertyName dock -NotePropertyValue 'left'
$settings.agent | Add-Member -Force -NotePropertyName flexible -NotePropertyValue $false
$settings.agent | Add-Member -Force -NotePropertyName default_width -NotePropertyValue 400
$settings.project_panel | Add-Member -Force -NotePropertyName dock -NotePropertyValue 'right'
$settings.project_panel | Add-Member -Force -NotePropertyName default_width -NotePropertyValue 240
$settings | Add-Member -Force -NotePropertyName theme -NotePropertyValue ([pscustomobject]@{
    mode = 'dark'
    dark = 'One Dark'
    light = 'One Light'
})
if (!$settings.theme_overrides) {
    $settings | Add-Member -Force -NotePropertyName theme_overrides -NotePropertyValue ([pscustomobject]@{})
}
if (!$settings.theme_overrides.'One Dark') {
    $settings.theme_overrides | Add-Member -Force -NotePropertyName 'One Dark' -NotePropertyValue ([pscustomobject]@{})
}
$palette = @{
        'editor.background' = '#300a24'
        'editor.foreground' = '#eeeeec'
        'editor.gutter.background' = '#3c0d2d'
        'editor.active_line.background' = '#5e2750'
        'panel.background' = '#3c0d2d'
        'tab_bar.background' = '#300a24'
        'status_bar.background' = '#5e2750'
        'toolbar.background' = '#3c0d2d'
        'terminal.background' = '#300a24'
        'terminal.foreground' = '#eeeeec'
}
foreach ($color in $palette.GetEnumerator()) {
    $settings.theme_overrides.'One Dark' | Add-Member -Force -NotePropertyName $color.Key -NotePropertyValue $color.Value
}
Write-Json $settingsPath $settings

$shell = New-Object -ComObject WScript.Shell
$startMenu = Join-Path ([Environment]::GetFolderPath('Programs')) 'Zed + Browser Preview.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Zed + Browser Preview.lnk'
foreach ($linkPath in @($startMenu,$desktop)) {
    $shortcut = $shell.CreateShortcut($linkPath)
    $shortcut.TargetPath = $previewExe
    $shortcut.Arguments = '--launch'
    $shortcut.WorkingDirectory = $repoRoot
    $shortcut.IconLocation = "$zedExe,0"
    $shortcut.Description = 'Zed dengan Browser Preview dan element selector'
    $shortcut.Save()
}

Write-Host ''
Write-Host 'Instalasi selesai.' -ForegroundColor Green
Write-Host "Shortcut Desktop: $desktop"
Write-Host "Shortcut Start Menu: $startMenu"
Write-Host 'Buka shortcut tersebut untuk menjalankan Zed lengkap dengan preview.'
