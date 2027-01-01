param([int]$S = 3, [string]$Out = (Join-Path $PSScriptRoot 'generated/character_parts_hd'))
# Body-part sprite generator. Base design grid = 32x64 character; $S = scale (3 -> character ~192 px tall).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null

function C($hex) { [System.Drawing.ColorTranslator]::FromHtml($hex) }
$pal = @{
  skin  = @{ O = (C '#3e241c'); D = (C '#a8674a'); S = (C '#c98a64'); B = (C '#e6ae88'); H = (C '#f6d0ad') }
  cloth = @{ O = (C '#24272c'); D = (C '#454951'); S = (C '#5d626c'); B = (C '#7e848f'); H = (C '#a3a9b3') }
}

function Lerp-Points($pts, $t) {
  if ($t -le $pts[0][0]) { return ,$pts[0] }
  for ($i = 1; $i -lt $pts.Count; $i++) {
    if ($t -le $pts[$i][0]) {
      $a = $pts[$i-1]; $b = $pts[$i]; $k = ($t - $a[0]) / ($b[0] - $a[0])
      $k = $k * $k * (3 - 2 * $k)
      $res = @($t); for ($j = 1; $j -lt $a.Count; $j++) { $res += $a[$j] + ($b[$j] - $a[$j]) * $k }
      return ,$res
    }
  }
  ,$pts[$pts.Count-1]
}

# Render a part. pts: @(t, left, right) in base units. canvasW/len in base units. xShift: base units added to x.
# matFn(xb, t) -> 'skin'/'cloth'; shadeFn(xb, l, r, t) -> char; detailFn(xb, t, mat, ch) -> char
function Render-Part($lenB, $canvasWB, $xShift, $pts, $matFn, $shadeFn, $detailFn, [switch]$OpenTop) {
  $W = [int][math]::Ceiling(($canvasWB) * $S) + 2; $H = [int]($lenB * $S)
  $fill = New-Object 'bool[,]' $W, $H
  $info = @{}
  for ($y = 0; $y -lt $H; $y++) {
    $t = ($y + 0.5) / $H
    $p = Lerp-Points $pts $t
    $l = ($p[1] + $xShift) * $S + 1; $r = ($p[2] + $xShift) * $S + 1
    for ($x = 0; $x -lt $W; $x++) {
      $cx = $x + 0.5
      if ($cx -ge $l -and $cx -le $r) {
        $fill[$x, $y] = $true
        $xb = ($cx - 1) / $S - $xShift
        $mat = & $matFn $xb $t
        $ch = & $shadeFn $xb ($p[1]) ($p[2]) $t
        if ($detailFn) { $ch = & $detailFn $xb $t $mat $ch }
        $info["$x,$y"] = @($mat, $ch)
      }
    }
  }
  $bmp = New-Object System.Drawing.Bitmap $W, $H, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  for ($y = 0; $y -lt $H; $y++) { for ($x = 0; $x -lt $W; $x++) {
    if (-not $fill[$x, $y]) { continue }
    $edge = ($x -eq 0) -or (($y -eq 0) -and -not $OpenTop) -or ($x -eq $W-1) -or ($y -eq $H-1) -or (-not $fill[($x-1), $y]) -or (-not $fill[($x+1), $y]) -or ((-not $fill[$x, ($y-1)]) -and -not ($OpenTop -and $y -lt $H * 0.12)) -or (-not $fill[$x, ($y+1)])
    $v = $info["$x,$y"]
    $ch = if ($edge) { 'O' } else { $v[1] }
    $bmp.SetPixel($x, $y, $pal[$v[0]][$ch])
  } }
  $bmp
}

$limbShade = { param($xb, $l, $r, $t) $u = ($xb - $l) / [math]::Max(0.01, ($r - $l)); if ($u -lt 0.18) { 'D' } elseif ($u -lt 0.34) { 'S' } elseif ($u -gt 0.58 -and $u -lt 0.78) { 'H' } else { 'B' } }
$torsoShade = { param($xb, $l, $r, $t) $d = $xb - $l; if ($d -lt 0.9) { 'D' } elseif ($d -lt 2.0) { 'S' } elseif ($d -lt 2.7) { 'H' } elseif (($r - $xb) -lt 1.1) { 'S' } else { 'B' } }

function Darker($ch) { switch ($ch) { 'H' { 'B' } 'B' { 'S' } 'S' { 'D' } default { 'D' } } }

# ---------- limb definitions (t, width) -> converted to (t, l, r) centred on 4 ----------
function LR($pts) { $o = @(); foreach ($p in $pts) { $o += ,@($p[0], (4 - $p[1] / 2), (4 + $p[1] / 2)) }; ,$o }
$upperArmP = LR @(@(0,2.6),@(0.07,4.4),@(0.25,4.9),@(0.6,4.1),@(0.92,3.7),@(1,2.6))
$foreArmP  = LR @(@(0,2.6),@(0.06,3.8),@(0.25,4.0),@(0.56,3.1),@(0.64,3.5),@(0.72,4.3),@(0.9,4.4),@(1,2.8))
$thighP    = LR @(@(0,4.2),@(0.05,5.9),@(0.3,6.0),@(0.7,4.9),@(0.94,4.3),@(1,3.2))
$shinP     = LR @(@(0,3.4),@(0.06,4.4),@(0.28,5.2),@(0.6,4.0),@(0.9,3.3),@(1,3.0))
$footFrontP = @(@(0,0.4,3.6),@(0.3,0.1,4.6),@(0.55,0,6.6),@(0.8,0,7.6),@(1,0.2,7.5))
$footBackP  = @(@(0,0.8,4.4),@(0.3,0.3,5.1),@(0.7,0.1,5.3),@(1,0.4,5.0))

$torsoP = @{
  male   = @(@(0,6.2,9.8),@(0.12,6.0,10.0),@(0.16,3.4,12.6),@(0.21,1.2,14.7),@(0.33,1.4,14.6),@(0.46,2.4,13.8),@(0.6,3.2,12.9),@(0.7,3.0,13.0),@(0.78,2.2,13.8),@(0.95,2.2,13.8),@(1,3.0,13.0))
  female = @(@(0,6.4,9.6),@(0.12,6.2,9.8),@(0.16,4.0,12.0),@(0.22,2.4,13.6),@(0.34,2.4,13.6),@(0.43,3.0,13.0),@(0.56,4.2,11.8),@(0.68,4.0,12.0),@(0.79,2.0,14.0),@(0.95,2.0,14.0),@(1,3.0,13.0))
}

function Torso-Mat($sex, $view) {
  if ($sex -eq 'male') { return { param($xb, $t) if ($t -ge 0.72) { 'cloth' } else { 'skin' } } }
  if ($view -eq 'front') { return { param($xb, $t) if (($t -ge 0.27 -and $t -le 0.47) -or $t -ge 0.77 -or (($t -ge 0.13 -and $t -lt 0.27) -and ([math]::Abs($xb - 5.3) -lt 0.55 -or [math]::Abs($xb - 10.7) -lt 0.55))) { 'cloth' } else { 'skin' } } }
  return { param($xb, $t) if (($t -ge 0.31 -and $t -le 0.40) -or $t -ge 0.77 -or (($t -ge 0.13 -and $t -lt 0.31) -and ([math]::Abs($xb - 5.3) -lt 0.55 -or [math]::Abs($xb - 10.7) -lt 0.55))) { 'cloth' } else { 'skin' } }
}
function Torso-Detail($sex, $view) {
  if ($view -eq 'front' -and $sex -eq 'male') {
    return { param($xb, $t, $mat, $ch)
      if ($mat -eq 'cloth' -and $t -lt 0.755) { return 'D' }
      if ([math]::Abs($t - 0.425) -lt 0.012 -and (($xb -gt 3.8 -and $xb -lt 7.6) -or ($xb -gt 8.6 -and $xb -lt 12.2))) { return (Darker $ch) }
      if ([math]::Abs($xb - 8.1) -lt 0.25 -and $t -gt 0.46 -and $t -lt 0.66) { return (Darker $ch) }
      if ([math]::Abs($xb - 8.1) -lt 0.35 -and [math]::Abs($t - 0.62) -lt 0.012) { return 'D' }
      $ch }
  }
  if ($view -eq 'front') {
    return { param($xb, $t, $mat, $ch)
      if ($mat -eq 'cloth' -and $t -ge 0.77 -and $t -lt 0.80) { return 'D' }
      if ($mat -eq 'cloth' -and [math]::Abs($t - 0.46) -lt 0.012) { return 'D' }
      if ($mat -eq 'cloth' -and [math]::Abs($xb - 8.1) -lt 0.25 -and $t -gt 0.28 -and $t -lt 0.38) { return 'D' }
      if ([math]::Abs($xb - 8.1) -lt 0.35 -and [math]::Abs($t - 0.64) -lt 0.012) { return 'D' }
      $ch }
  }
  if ($sex -eq 'male') {
    return { param($xb, $t, $mat, $ch)
      if ($mat -eq 'cloth' -and $t -lt 0.755) { return 'D' }
      if ([math]::Abs($xb - 8.0) -lt 0.22 -and $t -gt 0.22 -and $t -lt 0.68) { return (Darker $ch) }
      if ($t -gt 0.3 -and $t -lt 0.4 -and ([math]::Abs($xb - 5.2) -lt 0.9 -or [math]::Abs($xb - 11.0) -lt 0.9) -and [math]::Abs(($t - 0.3) * 22 - [math]::Abs($xb - 8.1) + 2.2) -lt 0.35) { return (Darker $ch) }
      $ch }
  }
  return { param($xb, $t, $mat, $ch)
    if ($mat -eq 'cloth' -and $t -ge 0.77 -and $t -lt 0.80) { return 'D' }
    if ($mat -eq 'skin' -and [math]::Abs($xb - 8.0) -lt 0.22 -and $t -gt 0.42 -and $t -lt 0.7) { return (Darker $ch) }
    $ch }
}

# ---------- build all parts ----------
$parts = @{}
foreach ($sex in 'male','female') { foreach ($view in 'front','back') {
  $k = "${sex}_${view}34"
  $torsoBmp = Render-Part 22 16 0 $torsoP[$sex] (Torso-Mat $sex $view) $torsoShade (Torso-Detail $sex $view)
  $sh = if ($sex -eq 'male') { @(2.6, 13.4) } else { @(3.6, 12.4) }
  $bx = { param($b) [int][math]::Round($b * $S + 1) }
  $by = { param($b) [int][math]::Round($b * $S) }
  $p = @{}
  $p.torso = @{ Bmp = $torsoBmp; Pivot = @((& $bx 8), 0); Joints = @{ neck = @((& $bx 8), 0); shoulder_near = @((& $bx $sh[0]), (& $by 5.2)); shoulder_far = @((& $bx $sh[1]), (& $by 5.2)); hip_near = @((& $bx 5.3), (& $by 19.4)); hip_far = @((& $bx 10.7), (& $by 19.4)) } }
  $clothThigh = if ($sex -eq 'male') { 0.26 } else { -1 }
  $thighMat = { param($xb, $t) if ($t -lt $clothThigh) { 'cloth' } else { 'skin' } }.GetNewClosure()
  $thighDet = { param($xb, $t, $mat, $ch) if ($mat -eq 'cloth' -and $t -gt ($clothThigh - 0.04)) { 'D' } else { $ch } }.GetNewClosure()
  $skin = { param($xb, $t) 'skin' }
  foreach ($def in @(@('upperarm', 13, $upperArmP, $skin, $null), @('forearm', 15, $foreArmP, $skin, $null), @('thigh', 16, $thighP, $thighMat, $thighDet), @('shin', 15, $shinP, $skin, $null))) {
    $len = $def[1]
    $b = Render-Part $len 8 0 $def[2] $def[3] $limbShade $def[4] -OpenTop
    $p[$def[0]] = @{ Bmp = $b; Pivot = @((& $bx 4), (& $by 1)); Joints = @{ end = @((& $bx 4), (& $by ($len - 1.6))) } }
  }
  if ($view -eq 'front') { $fb = Render-Part 5 8.4 0.4 $footFrontP $skin $limbShade $null; $p.foot = @{ Bmp = $fb; Pivot = @([int][math]::Round(2.4 * $S + 1), [int][math]::Round(0.6 * $S)); Joints = @{} } }
  else { $fb = Render-Part 5 6 0.2 $footBackP $skin $limbShade $null; $p.foot = @{ Bmp = $fb; Pivot = @([int][math]::Round(2.8 * $S + 1), [int][math]::Round(0.6 * $S)); Joints = @{} } }
  $parts[$k] = $p
} }

# ---------- export + json (Unity-friendly) ----------
$entries = @()
foreach ($k in ($parts.Keys | Sort-Object)) { foreach ($pn in 'torso','upperarm','forearm','thigh','shin','foot') {
  $p = $parts[$k][$pn]; $name = "${k}_$pn"
  $p.Bmp.Save("$Out\$name.png", [System.Drawing.Imaging.ImageFormat]::Png)
  $js = @(); foreach ($jn in $p.Joints.Keys) { $js += @{ name = $jn; x = $p.Joints[$jn][0]; y = $p.Joints[$jn][1] } }
  $entries += @{ name = $name; w = $p.Bmp.Width; h = $p.Bmp.Height; pivotX = $p.Pivot[0]; pivotY = $p.Pivot[1]; joints = $js }
} }
(@{ scale = $S; parts = $entries } | ConvertTo-Json -Depth 6) | Set-Content "$Out\parts_pivots.json" -Encoding UTF8

# ---------- preview compositing ----------
function Draw-Part($canvas, $part, $dx, $dy, $deg, $tint) {
  $src = $part.Bmp; $px = $part.Pivot[0]; $py = $part.Pivot[1]
  $a = $deg * [math]::PI / 180; $ca = [math]::Cos($a); $sa = [math]::Sin($a)
  $R = [math]::Ceiling([math]::Sqrt($src.Width * $src.Width + $src.Height * $src.Height)) + 1
  for ($y = -$R; $y -le $R; $y++) { for ($x = -$R; $x -le $R; $x++) {
    $sx = [math]::Round($ca * $x + $sa * $y + $px); $sy = [math]::Round(-$sa * $x + $ca * $y + $py)
    if ($sx -ge 0 -and $sy -ge 0 -and $sx -lt $src.Width -and $sy -lt $src.Height) {
      $c = $src.GetPixel($sx, $sy)
      if ($c.A -gt 0) { $tx = $dx + $x; $ty = $dy + $y
        if ($tx -ge 0 -and $ty -ge 0 -and $tx -lt $canvas.Width -and $ty -lt $canvas.Height) { $canvas.SetPixel($tx, $ty, [System.Drawing.Color]::FromArgb(255, [int]($c.R * $tint), [int]($c.G * $tint), [int]($c.B * $tint))) } }
    }
  } }
}
function Joint-Pos($part, $name, $dx, $dy, $deg) {
  $j = $part.Joints[$name]; $vx = $j[0] - $part.Pivot[0]; $vy = $j[1] - $part.Pivot[1]; $a = $deg * [math]::PI / 180
  @([int][math]::Round($dx + [math]::Cos($a) * $vx - [math]::Sin($a) * $vy), [int][math]::Round($dy + [math]::Sin($a) * $vx + [math]::Cos($a) * $vy))
}
function Draw-Body($canvas, $set, $ox, $oy, $pose) {
  $t = $set.torso; $tdx = $ox + 16 * $S; $tdy = $oy + 12 * $S; $far = 0.78
  $shN = Joint-Pos $t 'shoulder_near' $tdx $tdy 0; $shF = Joint-Pos $t 'shoulder_far' $tdx $tdy 0
  $hpN = Joint-Pos $t 'hip_near' $tdx $tdy 0; $hpF = Joint-Pos $t 'hip_far' $tdx $tdy 0
  Draw-Part $canvas $set.upperarm $shF[0] $shF[1] $pose.uaF $far
  $e = Joint-Pos $set.upperarm 'end' $shF[0] $shF[1] $pose.uaF
  Draw-Part $canvas $set.forearm $e[0] $e[1] ($pose.uaF + $pose.faF) $far
  foreach ($side in @(@($hpF, $pose.thF, $pose.shF, $far), @($hpN, $pose.thN, $pose.shN, 1.0))) {
    $hp = $side[0]
    Draw-Part $canvas $set.thigh $hp[0] $hp[1] $side[1] $side[3]
    $k = Joint-Pos $set.thigh 'end' $hp[0] $hp[1] $side[1]
    Draw-Part $canvas $set.shin $k[0] $k[1] ($side[1] + $side[2]) $side[3]
    $an = Joint-Pos $set.shin 'end' $k[0] $k[1] ($side[1] + $side[2])
    Draw-Part $canvas $set.foot $an[0] $an[1] 0 $side[3]
  }
  Draw-Part $canvas $t $tdx $tdy 0 1.0
  Draw-Part $canvas $set.upperarm $shN[0] $shN[1] $pose.uaN 1.0
  $e = Joint-Pos $set.upperarm 'end' $shN[0] $shN[1] $pose.uaN
  Draw-Part $canvas $set.forearm $e[0] $e[1] ($pose.uaN + $pose.faN) 1.0
}
function Save-Scaled($bmp, $path, $scale, $bg) {
  $big = New-Object System.Drawing.Bitmap ($bmp.Width * $scale), ($bmp.Height * $scale)
  $gr = [System.Drawing.Graphics]::FromImage($big); $gr.Clear($bg)
  $gr.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
  $gr.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
  $gr.DrawImage($bmp, 0, 0, $big.Width, $big.Height); $gr.Dispose()
  $big.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $big.Dispose()
}
$bg = C '#9fb0a0'
$order = @('male_front34','male_back34','female_front34','female_back34')
$idle = @{ uaN = 4; faN = -2; uaF = -4; faF = 2; thN = 0; shN = 0; thF = 0; shF = 0 }
$walk = @(
  @{ uaN = -22; faN = -15; uaF = 22; faF = -10; thN = 22; shN = -5; thF = -22; shF = 25 },
  @{ uaN = 0; faN = -8; uaF = 0; faF = -8; thN = 0; shN = 10; thF = 0; shF = 5 },
  @{ uaN = 22; faN = -10; uaF = -22; faF = -15; thN = -22; shN = 25; thF = 22; shF = -5 },
  @{ uaN = 0; faN = -8; uaF = 0; faF = -8; thN = 0; shN = 5; thF = 0; shF = 10 })
$cellW = 40 * $S; $cellH = 68 * $S
$cv = New-Object System.Drawing.Bitmap ($cellW * 4), $cellH
$i = 0; foreach ($k in $order) { Draw-Body $cv $parts[$k] ($i * $cellW + 4 * $S) (2 * $S) $idle; $i++ }
Save-Scaled $cv "$Out\preview_assembled_x2.png" 2 $bg
$cv = New-Object System.Drawing.Bitmap ($cellW * 4), ($cellH * 2)
$r = 0; foreach ($k in @('male_front34','female_back34')) { $c = 0; foreach ($p in $walk) { Draw-Body $cv $parts[$k] ($c * $cellW + 4 * $S) ($r * $cellH + 2 * $S) $p; $c++ }; $r++ }
Save-Scaled $cv "$Out\preview_walk_test_x2.png" 2 $bg
"done S=$S"
