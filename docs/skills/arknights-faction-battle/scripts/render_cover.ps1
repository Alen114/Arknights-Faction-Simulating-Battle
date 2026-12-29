# Compose existing transparent artwork using WPF. Leave every input unchanged.
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$Poses,
 [Parameter(Mandatory)][string]$Background,
 [Parameter(Mandatory)][string]$Output,
 [ValidateSet('16x9','4x3')][string]$Aspect='16x9',
 [string]$Layout,
 [string]$TitlePlate
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
if(!$Layout){$Layout="$PSScriptRoot\..\assets\cover-$Aspect.csv"}
$plan=@(Import-Csv -LiteralPath $Layout -Encoding UTF8)
if($plan.Count -ne 8){throw "Expected 8 transparent layers in $Layout"}
$seen=@{}
foreach($line in $plan){
 if($line.png -notmatch '^([LR][1-4])-[\w.-]+\.png$'){throw "Invalid pose filename $($line.png)"}
 $slot=$Matches[1]
 if($seen[$slot]){throw "Duplicate slot $slot"}
 $seen[$slot]=$true
 if(!(Test-Path -LiteralPath (Join-Path $Poses $line.png) -PathType Leaf)){throw "Select an exported pose for $slot. Missing $($line.png)"}
}
$portrait=($Aspect -eq '4x3')
$extra=if($portrait){313.5}else{0}
$ch=940.5+$extra
$top=555+$extra
$pw=1920
$ph=if($portrait){1440}else{1080}
$Output=[IO.Path]::GetFullPath($Output)
foreach($ext in 'jpg','png'){if(Test-Path -LiteralPath "$Output.$ext"){throw "Use a fresh output stem. $Output.$ext already exists."}}
function New-PosterLayer {
 $canvas=[Windows.Controls.Canvas]::new()
 $canvas.Width=1672;$canvas.Height=$ch;$canvas.ClipToBounds=$true
 return $canvas
}
function New-PosterImage($src,[double]$x,[double]$y,[double]$height,[double]$angle){
 $item=[Windows.Controls.Image]::new()
 $item.Source=[Windows.Media.Imaging.BitmapImage]::new([uri]::new((Resolve-Path -LiteralPath $src).Path))
 $item.Height=$height
 $item.Width=$height*$item.Source.PixelWidth/$item.Source.PixelHeight
 [Windows.Media.RenderOptions]::SetBitmapScalingMode($item,[Windows.Media.BitmapScalingMode]::HighQuality)
 $item.RenderTransform=[Windows.Media.RotateTransform]::new($angle,$item.Width/2,$height/2)
 [Windows.Controls.Canvas]::SetLeft($item,$x)
 [Windows.Controls.Canvas]::SetTop($item,$y)
 return $item
}
function New-VerticalMask($from,$to,$a,$b){
 $grad=[Windows.Media.LinearGradientBrush]::new($a,$b,90)
 $grad.MappingMode=[Windows.Media.BrushMappingMode]::Absolute
 $grad.StartPoint=[Windows.Point]::new(0,$from);$grad.EndPoint=[Windows.Point]::new(0,$to)
 return $grad
}
$root=New-PosterLayer
$bg=New-PosterImage $Background 0 0 ($ch+1.5) 0
if([Math]::Abs($bg.Width-1672) -gt 18){throw "Background must match $Aspect"}
$bg.Width=1672;$bg.Height=$ch;$bg.Stretch='Fill'
[void]$root.Children.Add($bg)
if($TitlePlate){
 $title=New-PosterLayer
 $strip=New-PosterImage $TitlePlate 0 ($extra-1.5) 942 0
 if([Math]::Abs($strip.Width-1672) -gt 18){throw 'TitlePlate requires the 16:9 title background'}
 $strip.Width=1672;$strip.Stretch='Fill'
 [void]$title.Children.Add($strip)
 $title.OpacityMask=New-VerticalMask ($extra+610) ($extra+705) ([Windows.Media.Colors]::Transparent) ([Windows.Media.Colors]::White)
 [void]$root.Children.Add($title)
}
$cast=New-PosterLayer
$cast.Background=[Windows.Media.Brushes]::Transparent
$cast.OpacityMask=New-VerticalMask ($extra+689) ($extra+725) ([Windows.Media.Colors]::White) ([Windows.Media.Colors]::Transparent)
[void]$root.Children.Add($cast)
foreach($line in $plan){
 $pic=New-PosterImage (Join-Path $Poses $line.png) $line.x $line.y $line.height $line.angle
 $container=$cast
 $shadow=[Windows.Media.Effects.DropShadowEffect]::new()
 $shadow.ShadowDepth=1;$shadow.BlurRadius=12;$shadow.Opacity=.94;$shadow.Color=[Windows.Media.Color]::FromRgb(240,232,216)
 if($line.png -match '^[LR]4-'){
  $container=New-PosterLayer
  $edge=[Windows.Media.Effects.DropShadowEffect]::new()
  $edge.ShadowDepth=6;$edge.Direction=270;$edge.BlurRadius=32;$edge.Opacity=.97
  $container.Effect=$edge
  [void]$cast.Children.Add($container)
  $shadow.ShadowDepth=3;$shadow.BlurRadius=7;$shadow.Color=[Windows.Media.Color]::FromRgb(255,241,198)
  $shadow.Direction=if($line.png.StartsWith('L')){325}else{208}
 }
 $pic.Effect=$shadow
 [void]$container.Children.Add($pic)
}
$floor=[Windows.Shapes.Rectangle]::new()
$floor.Width=1672;$floor.Height=190
$clear=[Windows.Media.Color]::FromArgb(0,10,6,9)
$ink=New-VerticalMask 0 190 $clear $clear
$ink.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.Color]::FromArgb(55,10,6,9),.56))
$ink.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.Color]::FromArgb(235,10,6,9),.905))
$floor.Fill=$ink
[Windows.Controls.Canvas]::SetTop($floor,$top)
[void]$root.Children.Add($floor)
$root.LayoutTransform=[Windows.Media.ScaleTransform]::new($pw/1672,$pw/1672)
$root.Measure([Windows.Size]::new($pw,$ph))
$root.Arrange([Windows.Rect]::new(0,0,$pw,$ph))
$root.UpdateLayout()
$bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($pw,$ph,96,96,[Windows.Media.PixelFormats]::Pbgra32)
$bitmap.Render($root)
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Output))
foreach($ext in 'jpg','png'){
 if($ext -eq 'png'){$enc=[Windows.Media.Imaging.PngBitmapEncoder]::new()}
 else{$enc=[Windows.Media.Imaging.JpegBitmapEncoder]::new();$enc.QualityLevel=96}
 $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
 $f=[IO.File]::Open("$Output.$ext",[IO.FileMode]::CreateNew)
 try{$enc.Save($f)}finally{$f.Dispose()}
 Write-Output "$Output.$ext"
}
