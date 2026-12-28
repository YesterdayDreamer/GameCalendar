$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $MyInvocation.MyCommand.Path
$bin = Join-Path $project 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null

function New-MultiSizeIcon([string]$sourcePng, [string]$destinationIco) {
    Add-Type -AssemblyName System.Drawing
    $sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
    $payloads = @()
    $source = [System.Drawing.Image]::FromFile($sourcePng)
    try {
        foreach ($size in $sizes) {
            $bitmap = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
            try {
                $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
                try {
                    $graphics.Clear([System.Drawing.Color]::Transparent)
                    $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
                    $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
                    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
                    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                    $graphics.DrawImage($source, 0, 0, $size, $size)
                }
                finally { $graphics.Dispose() }
                $memory = New-Object System.IO.MemoryStream
                $bitmap.Save($memory, [System.Drawing.Imaging.ImageFormat]::Png)
                $payloads += ,$memory.ToArray()
                $memory.Dispose()
            }
            finally { $bitmap.Dispose() }
        }
    }
    finally { $source.Dispose() }

    $stream = [System.IO.File]::Create($destinationIco)
    $writer = New-Object System.IO.BinaryWriter($stream)
    try {
        $writer.Write([UInt16]0)
        $writer.Write([UInt16]1)
        $writer.Write([UInt16]$sizes.Count)
        $offset = 6 + (16 * $sizes.Count)
        for ($index = 0; $index -lt $sizes.Count; $index++) {
            $size = $sizes[$index]
            $writer.Write([Byte]$(if ($size -eq 256) { 0 } else { $size }))
            $writer.Write([Byte]$(if ($size -eq 256) { 0 } else { $size }))
            $writer.Write([Byte]0)
            $writer.Write([Byte]0)
            $writer.Write([UInt16]1)
            $writer.Write([UInt16]32)
            $writer.Write([UInt32]$payloads[$index].Length)
            $writer.Write([UInt32]$offset)
            $offset += $payloads[$index].Length
        }
        foreach ($payload in $payloads) { $writer.Write($payload) }
    }
    finally {
        $writer.Dispose()
        $stream.Dispose()
    }
}

$logoPng = Join-Path $project 'app-logo.png'
$iconFile = Join-Path $project 'app.ico'
New-MultiSizeIcon $logoPng $iconFile

$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$presentationCore = (Get-ChildItem -LiteralPath 'C:\Windows\Microsoft.NET\assembly\GAC_64\PresentationCore' -Filter 'PresentationCore.dll' -Recurse | Select-Object -First 1 -ExpandProperty FullName)
$presentationFramework = (Get-ChildItem -LiteralPath 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL\PresentationFramework' -Filter 'PresentationFramework.dll' -Recurse | Select-Object -First 1 -ExpandProperty FullName)
$windowsBase = (Get-ChildItem -LiteralPath 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL\WindowsBase' -Filter 'WindowsBase.dll' -Recurse | Select-Object -First 1 -ExpandProperty FullName)
$systemXaml = (Get-ChildItem -LiteralPath 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL\System.Xaml' -Filter 'System.Xaml.dll' -Recurse | Select-Object -First 1 -ExpandProperty FullName)
$references = @(
    $presentationCore,
    $presentationFramework,
    $windowsBase,
    $systemXaml,
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Core.dll',
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.dll',
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Drawing.dll',
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.Serialization.dll',
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Windows.Forms.dll',
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Web.Extensions.dll'
)
$sources = Get-ChildItem -LiteralPath $project -Filter '*.cs' | Where-Object { $_.Name -notin 'MainWindow.cs','Models.cs' } | Select-Object -ExpandProperty FullName
$arguments = @('/nologo', '/codepage:65001', '/target:winexe', '/platform:x64', '/optimize+', '/warn:4',
    ('/out:' + (Join-Path $bin 'GameCalendar.exe')),
    ('/win32manifest:' + (Join-Path $project 'app.manifest')))
$arguments += '/win32icon:' + $iconFile
# A release is tied to a specific public owner. Local source builds can stay unbound.
$ownerFile = Join-Path $project 'GitHubOwner.txt'
if (Test-Path -LiteralPath $ownerFile -PathType Leaf) {
    $owner = [IO.File]::ReadAllText($ownerFile).Trim()
} elseif ($env:GITHUB_REPOSITORY -match '^([^/]+)/GameCalendar$') {
    $owner = $Matches[1]
} else {
    $owner = ''
}
if ($owner) {
    if ($owner.Length -gt 39 -or $owner.Contains('--') -or $owner -notmatch '^[a-zA-Z0-9](?:[a-zA-Z0-9-]*[a-zA-Z0-9])?$') {
        throw 'Invalid GitHub owner.'
    }
    $stamp = Join-Path $bin 'release-owner.resource'
    [IO.File]::WriteAllText($stamp, $owner, [Text.Encoding]::ASCII)
    $arguments += '/resource:' + $stamp + ',GitHubOwner'
}
$arguments += '/resource:' + $iconFile + ',TileIcon'
$arguments += '/resource:' + (Join-Path $project 'community.json') + ',CommunityCatalog.json'
foreach ($reference in $references) { $arguments += '/reference:' + $reference }
$gameIcons = Join-Path $project 'GameIcons'
if (Test-Path -LiteralPath $gameIcons -PathType Container) {
    Get-ChildItem -LiteralPath $gameIcons -File | Where-Object {
        $_.Extension -in '.png', '.jpg', '.jpeg' -and $_.BaseName -match '^[a-z0-9_-]+$'
    } | ForEach-Object {
        $arguments += '/resource:' + $_.FullName + ',GameFilter.' + $_.BaseName
    }
}
$arguments += $sources

& $compiler $arguments
if ($LASTEXITCODE -ne 0) { throw "Compiler exited with code $LASTEXITCODE" }
Copy-Item -LiteralPath (Join-Path $project 'GameCalendar.exe.config') -Destination (Join-Path $bin 'GameCalendar.exe.config') -Force
if (Test-Path -LiteralPath $logoPng) { Copy-Item -LiteralPath $logoPng -Destination (Join-Path $bin 'app-logo.png') -Force }
Write-Output (Join-Path $bin 'GameCalendar.exe')
