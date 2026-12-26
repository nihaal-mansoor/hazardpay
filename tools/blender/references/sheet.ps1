# Labelled contact sheet of renders (the _overview.png next to each batch's renders).
#   powershell -File tools\blender\contact_sheet.ps1 -Dir docs\art\renders\crew\contractor -Names turnaround,poses,... -Wide turnaround,poses
# Images listed in -Wide take a full row; the rest go 4 to a row. Each cell gets a dark label bar with its name.
param(
    [Parameter(Mandatory = $true)][string]$Dir,
    [Parameter(Mandatory = $true)][string[]]$Names,
    [string[]]$Wide = @(),
    [int]$Width = 1920,
    [int]$Cols = 3,
    [string]$Out = "_overview.png"
)
Add-Type -AssemblyName System.Drawing
# With -File, a list arrives as one comma-separated string; .NET needs an absolute folder.
$Names = @($Names | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$Wide = @($Wide | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$Dir = (Resolve-Path $Dir).Path

$bar = 30
$cols = $Cols
$cellW = [int]($Width / $cols)
$rows = @()
$row = @()
foreach ($n in $Names) {
    if ($Wide -contains $n) {
        if ($row.Count) { $rows += , $row; $row = @() }
        $rows += , @($n)
    } else {
        $row += $n
        if ($row.Count -eq $cols) { $rows += , $row; $row = @() }
    }
}
if ($row.Count) { $rows += , $row }

# Row heights from the images' aspect ratios (every cell in a row is the same height).
$layout = @()
$total = 0
foreach ($r in $rows) {
    $w = if ($r.Count -eq 1 -and ($Wide -contains $r[0])) { $Width } else { $cellW }
    $h = 0
    foreach ($n in $r) {
        $img = [System.Drawing.Image]::FromFile((Join-Path $Dir "$n.png"))
        $h = [Math]::Max($h, [int]($img.Height * $w / $img.Width))
        $img.Dispose()
    }
    $layout += , @($r, $w, $h)
    $total += $h + $bar
}

$sheet = New-Object System.Drawing.Bitmap $Width, $total
$g = [System.Drawing.Graphics]::FromImage($sheet)
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$g.Clear([System.Drawing.Color]::FromArgb(46, 36, 32))
$font = New-Object System.Drawing.Font("Segoe UI Semibold", 12)
$ink = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(237, 230, 218))
$barBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(46, 36, 32))
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(70, 56, 48)), 2

$y = 0
foreach ($entry in $layout) {
    $r, $w, $h = $entry
    $x = 0
    foreach ($n in $r) {
        $img = [System.Drawing.Image]::FromFile((Join-Path $Dir "$n.png"))
        $ih = [int]($img.Height * $w / $img.Width)
        $g.DrawImage($img, $x, $y + [int](($h - $ih) / 2), $w, $ih)
        $img.Dispose()
        $g.FillRectangle($barBrush, $x, $y + $h, $w, $bar)
        $g.DrawString($n, $font, $ink, $x + 10, $y + $h + 5)
        $g.DrawRectangle($pen, $x, $y, $w, $h + $bar)
        $x += $w
    }
    $y += $h + $bar
}
$path = Join-Path $Dir $Out
$sheet.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$sheet.Dispose()
"saved $path ($Width x $total)"
