param(
    [Parameter(Mandatory = $true)][string]$PublishDirectory,
    [Parameter(Mandatory = $true)][string]$ExecutableName
)

$ErrorActionPreference = 'Stop'
$publishPath = (Resolve-Path -LiteralPath $PublishDirectory).Path
$executablePath = Join-Path $publishPath $ExecutableName
if (-not (Test-Path -LiteralPath $executablePath -PathType Leaf)) {
    throw "Published executable was not found: $executablePath"
}

$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut((Join-Path $publishPath 'Schedule Creator V2.lnk'))
$shortcut.TargetPath = $executablePath
$shortcut.WorkingDirectory = $publishPath
$shortcut.Description = 'Schedule Creator V2'
$shortcut.IconLocation = "$executablePath,0"
$shortcut.Save()
