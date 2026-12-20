$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
New-Item -ItemType Directory -Path build -Force | Out-Null
# Render the same vector mark used in the app at each native Windows icon size.
Add-Type -AssemblyName PresentationFramework
[xml]$markup = Get-Content -LiteralPath 'src\MyVoice\Main.xaml' -Encoding UTF8 -Raw
$mark = $markup.SelectSingleNode("//*[local-name()='DrawingImage' and @*[local-name()='Key']='Logo']")
$mark.RemoveAttribute('Key','http://schemas.microsoft.com/winfx/2006/xaml')
$logo = [Windows.Markup.XamlReader]::Parse($mark.OuterXml)
$icon = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $root "build\MyVoice.ico")))
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$icon.Write([int16]0)
$icon.Write([int16]1)
$icon.Write([int16]$sizes.Length)
$images = [IO.MemoryStream]::new()
foreach ($size in $sizes) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    $context.DrawImage($logo, [Windows.Rect]::new(0,0,$size,$size))
    $context.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $png = [IO.MemoryStream]::new()
    $encoder.Save($png)
    $icon.Write([byte]($size%256))
    $icon.Write([byte]($size%256))
    $icon.Write([int16]0)
    $icon.Write([int16]1)
    $icon.Write([int16]32)
    $icon.Write([int]$png.Length)
    $icon.Write([int](6+16*$sizes.Length+$images.Length))
    $png.WriteTo($images)
    $png.Dispose()
}
$icon.Write($images.ToArray())
$icon.Dispose()
$images.Dispose()
