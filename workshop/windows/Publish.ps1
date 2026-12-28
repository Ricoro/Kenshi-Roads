# Uploads the mod beside this script to the Steam Workshop: a new, private item the first time, an update of that item afterwards.
# Steam's own tool, SteamCMD, asks for the password and Steam Guard code; this script never sees them.
# SteamCMD, its saved login, the account name and the item's number stay in one folder on this PC (the default of -Data).
param(
    [string]$Data = (Join-Path $env:LOCALAPPDATA 'BuildableRoadsWorkshop'),
    [string]$SteamCmd = ''
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$mod = Join-Path $here 'BuildableRoads'
$itemFile = Join-Path $Data 'item.txt'
$userFile = Join-Path $Data 'account.txt'
$pageOf = 'https://steamcommunity.com/sharedfiles/filedetails/?id='

function Stop-With([string]$text) { Write-Host "`n$text" -ForegroundColor Red; exit 1 }
function Read-Saved([string]$file) { if (Test-Path $file) { (Get-Content $file -Raw).Trim() } else { '' } }
function Format-Vdf([string]$text) { $text.Replace('\', '/').Replace('"', "'") }

if (-not (Test-Path (Join-Path $mod 'BuildableRoads.dll'))) { Stop-With 'The mod is not beside this script. Extract the whole zip first, then run Publish.cmd from there.' }
$version = (Get-Content (Join-Path $mod 'meitou.json') -Raw | ConvertFrom-Json).version
New-Item -ItemType Directory -Force $Data | Out-Null

$item = Read-Saved $itemFile
if ($item -and $item -notmatch '^[1-9]\d+$') { Stop-With "$itemFile should hold only the item's number." }
if ($item) { Write-Host "Buildable Roads $version will update your Workshop item $item." }
else { Write-Host "Buildable Roads $version will become a new Workshop item, private until you change that." }

if (-not $SteamCmd) {
    $SteamCmd = Join-Path $Data 'steamcmd\steamcmd.exe'
    if (-not (Test-Path $SteamCmd)) {
        Write-Host 'Downloading SteamCMD from Valve...'
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $zip = Join-Path $Data 'steamcmd.zip'
        Invoke-WebRequest 'https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip' -OutFile $zip -UseBasicParsing
        Expand-Archive $zip (Join-Path $Data 'steamcmd') -Force
        Remove-Item $zip
        Write-Host 'SteamCMD is updating itself. This can take a minute...'
        & $SteamCmd +quit | Out-Null
    }
}

$user = Read-Saved $userFile
if (-not $user) { $user = (Read-Host 'Steam account name (the one you sign in with, not your profile name)').Trim() }
if ($user -notmatch '^[A-Za-z0-9_]+$') { Stop-With 'That is not a Steam account name.' }

Write-Host "`nSigning in to Steam as $user. If it asks, type your password (nothing shows while you type) and your Steam Guard code."
& $SteamCmd +login $user +quit
[IO.File]::WriteAllText($userFile, $user)

$fields = [ordered]@{
    appid = '233860'; publishedfileid = $(if ($item) { $item } else { '0' }); contentfolder = $mod
    previewfile = (Join-Path $here 'preview.png'); changenote = (Get-Content (Join-Path $here 'change-note.txt') -Raw).Trim()
    description = (Get-Content (Join-Path $here 'description.txt') -Raw).Trim()
}
if (-not $item) {
    $fields.visibility = '2'
    $fields.title = 'Buildable Roads (MeitouClient)'
}
$vdf = Join-Path $Data 'item.vdf'
$lines = @('"workshopitem"', '{') + @($fields.Keys | ForEach-Object { "  `"$_`" `"$(Format-Vdf $fields[$_])`"" }) + '}'
[IO.File]::WriteAllText($vdf, ($lines -join "`n") + "`n")   # UTF-8 without a byte order mark, which SteamCMD would not read
$run = Join-Path $Data 'run.txt'
[IO.File]::WriteAllText($run, (@('@ShutdownOnFailedCommand 1', '@NoPromptForPassword 1', "login $user",
    "workshop_build_item `"$(Format-Vdf $vdf)`"", 'quit') -join "`n") + "`n")

Write-Host "`nUploading. This can stand still for some minutes: keep this window open until it says Done..."
$log = @(& $SteamCmd +runscript $run | ForEach-Object { Write-Host $_; "$_" }) -join "`n"

# SteamCMD writes a new item's number into the file. Kept even when the upload then fails, so that the next try does not make a second item.
$made = [regex]::Match([IO.File]::ReadAllText($vdf), '"publishedfileid"\s+"([1-9]\d+)"').Groups[1].Value
if ($made) { $item = $made; [IO.File]::WriteAllText($itemFile, $item) }

if ($log -match 'ERROR!' -or $log -notmatch 'Success') {
    if ($log -match 'log ?in|password|credentials') { Remove-Item $userFile -ErrorAction SilentlyContinue }
    Stop-With 'The upload failed. The lines above say why; send them to Claude if they do not help (they hold no password). You can run this again.'
}
if (-not $item) { Stop-With 'Uploaded, but SteamCMD did not tell the item number. Do NOT run this again, it would make a second item. Look under Workshop items on your Steam profile.' }

Write-Host "`nDone. Version $version is on the Workshop: $pageOf$item" -ForegroundColor Green
if ($env:OS -eq 'Windows_NT') { Start-Process "$pageOf$item" }
