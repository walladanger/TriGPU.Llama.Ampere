param(
    [Parameter(Mandatory=$true)] [string]$GuiExe,
    [Parameter(Mandatory=$true)] [string]$TerminalExe,
    [string]$Destination = [Environment]::GetFolderPath('Desktop')
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $Destination)) { New-Item -ItemType Directory -Path $Destination -Force | Out-Null }

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$assetsDir = Join-Path $scriptDir 'Assets'
$guiIcon = Join-Path $assetsDir 'app.ico'
$termIcon = Join-Path $assetsDir 'terminal.ico'

foreach ($f in @($guiIcon, $termIcon)) {
    if (-not (Test-Path -LiteralPath $f)) { throw "Required icon not found: $f" }
}

$wsh = New-Object -ComObject WScript.Shell

if ((Split-Path -Leaf $TerminalExe) -ne 'llamAmpere.Cli.exe') { throw 'Expected llamAmpere.Cli.exe' }
$null = Resolve-Path -LiteralPath $TerminalExe
foreach ($link in 'llamAmpere GUI.lnk','llamAmpere Terminal.lnk') {
    $existing = Join-Path $Destination $link
    if ((Test-Path -LiteralPath $existing) -and ($wsh.CreateShortcut($existing).Description -ne 'llamAmpere Windows preview')) { throw "Shortcut already exists: $existing" }
}
# GUI shortcut - only touch our named link, preserve everything else
$guiLnk = Join-Path $Destination 'llamAmpere GUI.lnk'
$s = $wsh.CreateShortcut($guiLnk)
$s.TargetPath = (Resolve-Path -LiteralPath $GuiExe).Path
$s.IconLocation = "$guiIcon,0"
$s.WorkingDirectory = Split-Path -Parent (Resolve-Path -LiteralPath $GuiExe).Path
$s.WindowStyle = 1
$s.Description = 'llamAmpere Windows preview'
$s.Save()

# Terminal shortcut - opens cmd.exe /d /k in CLI directory
$cliExe = (Resolve-Path -LiteralPath $TerminalExe).Path
$cliDir = Split-Path -Parent $cliExe
$termLnk = Join-Path $Destination 'llamAmpere Terminal.lnk'
$s = $wsh.CreateShortcut($termLnk)
$s.TargetPath = "$env:SystemRoot\System32\cmd.exe"
$s.Arguments = '/d /k .\llamAmpere.Cli.exe --help'
$s.WorkingDirectory = $cliDir
$s.IconLocation = "$termIcon,0"
$s.WindowStyle = 1
$s.Description = 'llamAmpere Windows preview'
$s.Save()

Write-Host "Shortcuts created in $Destination"
