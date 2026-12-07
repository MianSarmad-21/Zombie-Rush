param([string]$doc, [string]$json, [string]$pdf)
$w = New-Object -ComObject Word.Application; $w.Visible = $false; $w.DisplayAlerts = 0
try {
  $d = $w.Documents.Open($doc)
  $d.Repaginate()
  $map = @{}; $h1 = ""
  foreach ($p in $d.Paragraphs) {
    $s = $p.Style.NameLocal
    if ($s -eq "Heading 1" -or $s -eq "Heading 2") {
      $t = $p.Range.Text.Trim(); $pg = $p.Range.Information(3)
      if ($s -eq "Heading 1") { $h1 = $t; $map["H1:" + $t] = $pg } else { $map[$h1 + "/" + $t] = $pg }
    }
  }
  $map | ConvertTo-Json | Out-File -Encoding utf8 $json
  if ($pdf) { $d.ExportAsFixedFormat($pdf, 17) }
  "pages " + $d.ComputeStatistics(2)
  $d.Close($false)
} finally { $w.Quit() }
