[CmdletBinding()]
param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'))

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'Building Yun Cloud requires Windows x64 with .NET Framework 4.8 or newer.'
}

Add-Type -AssemblyName System.Drawing
$null = New-Item -ItemType Directory -Path $OutputDirectory -Force
$output = Join-Path (Resolve-Path -LiteralPath $OutputDirectory).Path 'YunCloud-Windows-x64.exe'
$maskPath = [IO.Path]::GetTempFileName()
$iconPath = [IO.Path]::GetTempFileName()
$mask = [Drawing.Bitmap]::new(256, 256)
$graphics = [Drawing.Graphics]::FromImage($mask)
$outline = [Drawing.Drawing2D.GraphicsPath]::new()
$lavender = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(175, 165, 255))
try {
    $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.ScaleTransform(2, 2)
    $outline.AddBezier(19, 91, 5, 89, 0, 65, 17, 55)
    $outline.AddBezier(17, 55, 13, 38, 32, 24, 48, 29)
    $outline.AddBezier(48, 29, 64, 8, 92, 17, 97, 39)
    $outline.AddBezier(97, 39, 118, 41, 127, 59, 116, 74)
    $outline.AddBezier(116, 74, 120, 96, 99, 106, 81, 101)
    $outline.AddBezier(81, 101, 71, 116, 42, 114, 33, 100)
    $outline.AddBezier(33, 100, 26, 100, 21, 97, 19, 91)
    $outline.CloseFigure()
    $graphics.FillPath($lavender, $outline)
    $mask.Save($maskPath, [Drawing.Imaging.ImageFormat]::Png)

    $graphics.FillRectangle([Drawing.Brushes]::White, 47, 62, 9, 13)
    $graphics.FillRectangle([Drawing.Brushes]::White, 73, 62, 9, 13)
    $png = [IO.MemoryStream]::new()
    $writer = [IO.BinaryWriter]::new([IO.File]::Create($iconPath))
    try {
        $mask.Save($png, [Drawing.Imaging.ImageFormat]::Png)
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]1)
        $writer.Write([uint32]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$png.Length)
        $writer.Write([uint32]22)
        $writer.Write($png.ToArray())
    }
    finally {
        $writer.Dispose()
        $png.Dispose()
    }

    $compilerOptions = @(
        '/nologo', '/optimize+', '/platform:x64', '/target:winexe', '/codepage:65001',
        '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll', '/reference:System.Web.Extensions.dll',
        "/reference:$framework\WPF\WindowsBase.dll", "/reference:$framework\WPF\UIAutomationClient.dll",
        "/reference:$framework\WPF\UIAutomationTypes.dll", "/win32icon:$iconPath",
        "/resource:$maskPath,CodexCloudLogo", "/out:$output"
    )
    $sources = @('PixelCloud.cs', 'CloudActivity.cs', 'CloudArt.cs', 'AssemblyInfo.cs') |
        ForEach-Object { Join-Path (Join-Path $PSScriptRoot 'src') $_ }
    & $compiler @compilerOptions @sources
    if ($LASTEXITCODE -ne 0) { throw "C# compiler exited with code $LASTEXITCODE." }
    $checksum = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant()
    "$checksum  YunCloud-Windows-x64.exe" | Set-Content -LiteralPath (Join-Path $OutputDirectory 'SHA256SUMS.txt') -Encoding ascii
    Get-Item -LiteralPath $output
}
finally {
    $lavender.Dispose()
    $outline.Dispose()
    $graphics.Dispose()
    $mask.Dispose()
    Remove-Item -LiteralPath $maskPath, $iconPath
}
