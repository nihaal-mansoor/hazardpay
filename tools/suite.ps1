param([string[]]$Suites,[int]$MaxSec=420,[switch]$Fresh)
$u="E:\Code\Game\tools\unity.ps1"; $ns="HazardPay.EditorTools."
function Send-Unity($c){ (& $u @c | Out-String) }
function Get-Res($t){ (($t -split '--- console ---')[0]) -replace '^RESULT: ','' }
if($Fresh){ [void](Send-Unity @('stop')); Start-Sleep 2; [void](Send-Unity @('refresh')); [void](Send-Unity @('play')); Start-Sleep 6; [void](Send-Unity @('exec',($ns+'PlaytestCommands.BeginAndLand'))) ; Start-Sleep 4 }
foreach($s in $Suites){
  $p=$s -split ':'; $cls=$p[0]; $arg= if($p.Count -gt 1){$p[1]}else{'all'}; $m= if($p.Count -gt 2){$p[2]}else{'Run'}
  $t=Get-Date; $c=@('exec',($ns+$cls+'.'+$m)); if($arg -ne '-'){$c+=$arg}
  $r=Get-Res (Send-Unity $c)
  if($r -match 'started'){ do{ Start-Sleep 4; $r=Get-Res (Send-Unity @('exec',($ns+$cls+'.Report'))) } while($r -match '^\W*running' -and ((Get-Date)-$t).TotalSeconds -lt $MaxSec) }
  $pass=([regex]::Matches($r,'(?m)^\s*(\[?)PASS')).Count
  "=== $s  $([int]((Get-Date)-$t).TotalSeconds)s  PASS=$pass"
  ($r -split "`n") | Where-Object { $_.Trim() -and $_ -notmatch '^\s*\[?PASS' } | ForEach-Object { if($_.Length -gt 420){$_.Substring(0,420)}else{$_} }
}

