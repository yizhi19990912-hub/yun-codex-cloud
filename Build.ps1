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
    $graphics.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::Half
    # Six rounded lobes around (128,128), with the highest point left of center.
    # Both the animation renderer and the Windows icon use this silhouette.
    $outline.AddBezier(57, 57, 68, 13, 122, -1, 154, 30)
    $outline.AddBezier(154, 30, 198, 19, 237, 58, 226, 102)
    $outline.AddBezier(226, 102, 257, 134, 243, 188, 199, 199)
    $outline.AddBezier(199, 199, 188, 243, 134, 257, 102, 226)
    $outline.AddBezier(102, 226, 58, 237, 19, 198, 30, 154)
    $outline.AddBezier(30, 154, -1, 122, 13, 68, 57, 57)
    $outline.CloseFigure()
    $bounds = $outline.GetBounds()
    if ([Math]::Abs($bounds.Width - $bounds.Height) -gt 1) {
        throw 'The cloud silhouette must have a square aspect ratio.'
    }
    $graphics.FillPath($lavender, $outline)
    $mask.Save($maskPath, [Drawing.Imaging.ImageFormat]::Png)

    $graphics.FillRectangle([Drawing.Brushes]::White, 71, 105, 23, 34)
    $graphics.FillRectangle([Drawing.Brushes]::White, 151, 105, 23, 34)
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
        "/win32icon:$iconPath",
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
