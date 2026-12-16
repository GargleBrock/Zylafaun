<#
    Builds one PDF holding the Palestrina analyses.

        Results\PALESTRINA_ANALYSIS.md + Results\TENSION_ANALYSIS.md + Results\SONORITY_SEQUENCE_ANALYSIS.md
            -> pandoc -> a single standalone HTML with report.css embedded
            -> headless Edge -> Results\PALESTRINA_ANALYSIS_REPORT.pdf

    Why two programs rather than one: pandoc parses the markdown correctly, including
    the tension document's pipe tables, but its PDF writers need a LaTeX or Typst
    install. Edge is already on the machine and lays the pages out from report.css,
    which is also where the table page-breaking rules live. So pandoc stops at HTML.

    Requires pandoc (winget install JohnMacFarlane.Pandoc) and Microsoft Edge.
    Run it after the analyzers, so the .md files hold current numbers.
#>

param(
    # Leave the combined markdown and the generated HTML in TEMP instead of deleting
    # them. Use when the PDF looks wrong and you need to see what Edge was given.
    [switch]$KeepIntermediate
)

$ErrorActionPreference = 'Stop'

$reportDir  = $PSScriptRoot
$toolRoot   = Split-Path $reportDir -Parent
$resultsDir = Join-Path $toolRoot 'Results'
$outPdf     = Join-Path $resultsDir 'PALESTRINA_ANALYSIS_REPORT.pdf'

$sources = @(
    (Join-Path $resultsDir 'PALESTRINA_ANALYSIS.md'),
    (Join-Path $resultsDir 'TENSION_ANALYSIS.md'),
    (Join-Path $resultsDir 'SONORITY_SEQUENCE_ANALYSIS.md')
)

# ── locate the two programs ───────────────────────────────────────────────────
function Find-First($candidates, $name, $hint) {
    foreach ($c in $candidates) { if ($c -and (Test-Path $c)) { return $c } }
    throw "$name not found. $hint"
}

$pandoc = Find-First @(
    (Get-Command pandoc -ErrorAction SilentlyContinue).Source,
    "$env:LOCALAPPDATA\Pandoc\pandoc.exe",
    "$env:ProgramFiles\Pandoc\pandoc.exe"
) 'pandoc' 'Install it with:  winget install --id JohnMacFarlane.Pandoc'

$edge = Find-First @(
    "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe"
) 'Microsoft Edge' 'Edge renders the PDF; install it or adapt this script to Chrome.'

Write-Host "pandoc: $pandoc"
Write-Host "edge:   $edge"

# ── charts ────────────────────────────────────────────────────────────────────
# ReportCharts draws the report's charts from the three documents as they stand now (2026-10-29,
# his order: "wherever possible, add graphs, histograms, etc. to clarify the numeric data"), so a
# chart can never show other numbers than the text beside it. It writes one SVG per chart and a
# manifest naming the document and the exact heading line each goes under; a chart whose section
# has changed shape is skipped with a message, never the build.
$chartDir  = Join-Path $env:TEMP 'palestrina_report_charts'
$chartProj = Join-Path $toolRoot 'ReportCharts'
& dotnet run --project $chartProj -c Release -- $resultsDir $chartDir
if ($LASTEXITCODE -ne 0) { throw "ReportCharts failed with exit code $LASTEXITCODE" }
$charts = @{}
foreach ($row in [System.IO.File]::ReadAllLines((Join-Path $chartDir 'manifest.tsv'), [System.Text.Encoding]::UTF8)) {
    $f = $row -split "`t"
    if ($f.Count -lt 3) { continue }
    $key = $f[0] + "`t" + $f[1]
    if (-not $charts.ContainsKey($key)) { $charts[$key] = New-Object System.Collections.Generic.List[string] }
    $charts[$key].Add((Join-Path $chartDir $f[2]))
}

# ── preprocess ────────────────────────────────────────────────────────────────
# The corpus analyzer writes space-aligned numeric columns indented by two spaces.
# Markdown treats a 2-space indent as ordinary text and collapses the runs of spaces,
# which destroys the alignment. Wrap those runs in fences so they survive as <pre>.
# Only runs that actually contain aligned columns are fenced: the tension document
# indents a few genuine list continuations the same way, and those must stay prose.
function Convert-AlignedBlocksToFences([string[]]$lines) {
    $out = New-Object System.Collections.Generic.List[string]
    $i = 0
    while ($i -lt $lines.Count) {
        if ($lines[$i] -match '^ {2,}\S') {
            $run = New-Object System.Collections.Generic.List[string]
            while ($i -lt $lines.Count -and $lines[$i] -match '^ {2,}\S') {
                $run.Add($lines[$i]); $i++
            }
            # "aligned" = some line has two or more spaces between two non-space runs
            $aligned = @($run | Where-Object { $_ -match '^ +\S.*\S {2,}\S' }).Count -gt 0
            if ($aligned) {
                # strip the shared indent so the block is no wider than it must be
                $minIndent = ($run | ForEach-Object { ($_ -replace '^( *).*$', '$1').Length } |
                              Measure-Object -Minimum).Minimum
                $out.Add('```text')
                foreach ($l in $run) { $out.Add($l.Substring([Math]::Min($minIndent, $l.Length))) }
                $out.Add('```')
            }
            else { foreach ($l in $run) { $out.Add($l) } }
        }
        else { $out.Add($lines[$i]); $i++ }
    }
    return $out.ToArray()
}

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$combined  = New-Object System.Collections.Generic.List[string]

$generated = Get-Date -Format 'yyyy-MM-dd HH:mm'

# The corpus line and the counts come from the corpus analyzer's own report, so the title
# page cannot outlive the corpus it describes. (Until 2026-10-25 they were typed in here,
# and the PDFs built after the 2026-08-15 enlargement still said 37 movements.)
$analysis = [System.IO.File]::ReadAllLines($sources[0], [System.Text.Encoding]::UTF8)
$check = $analysis | Where-Object { $_ -match '^- files: (\d+) .*sounding voices: (\d+) .*notes: (\d+) ' } |
         Select-Object -First 1
if (-not $check) { throw "No verification line (files / sounding voices / notes) in $($sources[0])" }
$null = $check -match '^- files: (\d+) .*sounding voices: (\d+) .*notes: (\d+) '
$movements, $voices, $notes = [int]$Matches[1], [int]$Matches[2], [int]$Matches[3]
$bySource = @($analysis | Where-Object { $_ -match '^- (\S+): (\d+) movements \(([^)]*)\)' } | ForEach-Object {
    $null = $_ -match '^- (\S+): (\d+) movements \(([^)]*)\)'
    '{0:N0} from {1} ({2})' -f [int]$Matches[2], $Matches[1], $Matches[3]
}) -join ' &middot; '

# The title page goes in via --include-before-body, not in the markdown: pandoc's
# default template emits the table of contents ABOVE the document body, so a title
# page written into the body would end up behind the contents page.
$titlePage = @"
<div class="titlepage">
  <div class="maintitle">Palestrina Corpus Analysis</div>
  <div class="subtitle">Structural measurement, harmonic tension and the sonority sequence</div>
  <div class="rule"></div>
  <div class="meta">
    <div><span class="label">Corpus</span> &nbsp; $('{0:N0}' -f $movements) movements &middot; $bySource</div>
    <div><span class="label">Measured</span> &nbsp; $('{0:N0}' -f $voices) voices &middot; $('{0:N0}' -f $notes) notes</div>
    <div><span class="label">Report built</span> &nbsp; $generated</div>
  </div>
  <div class="provenance">
    Generated from <code>Tools\PalestrinaCorpus\Results\</code> by <code>Report\build-report-pdf.ps1</code>.
    All three analyses regenerate deterministically from the corpus; see
    <code>Tools\PalestrinaCorpus\README.md</code> for provenance, the corpus caveats and
    the licensing position. The kern and MIDI files are third parties' encodings and are
    not distributed with this project &mdash; the measurements are, the files measured are not.
  </div>
</div>
"@

foreach ($src in $sources) {
    if (-not (Test-Path $src)) { throw "Missing source document: $src" }
    $lines = [System.IO.File]::ReadAllLines($src, [System.Text.Encoding]::UTF8)
    if ($lines.Count -gt 0) { $lines[0] = $lines[0].TrimStart([char]0xFEFF) }   # strip BOM
    $docName = Split-Path $src -Leaf
    $placed = @{}
    foreach ($l in (Convert-AlignedBlocksToFences $lines)) {
        $combined.Add($l)
        # Each chart goes straight under its heading, above the numbers it draws. The SVG holds no
        # blank line, so pandoc passes the whole <figure> through as one raw HTML block.
        $key = $docName + "`t" + $l
        if ($l.StartsWith('#') -and $charts.ContainsKey($key) -and -not $placed.ContainsKey($key)) {
            $placed[$key] = $true
            foreach ($svgFile in $charts[$key]) {
                $combined.Add('')
                $combined.Add('<figure class="chart">' + [System.IO.File]::ReadAllText($svgFile, [System.Text.Encoding]::UTF8) + '</figure>')
                $combined.Add('')
            }
        }
    }
    $combined.Add('')
}

$tmpMd     = Join-Path $env:TEMP 'palestrina_report_combined.md'
$tmpHtml   = Join-Path $env:TEMP 'palestrina_report.html'
$tmpHeader = Join-Path $env:TEMP 'palestrina_report_header.html'
$tmpBefore = Join-Path $env:TEMP 'palestrina_report_titlepage.html'

[System.IO.File]::WriteAllLines($tmpMd, $combined.ToArray(), $utf8NoBom)
[System.IO.File]::WriteAllText($tmpBefore, $titlePage, $utf8NoBom)

# The stylesheet is inlined into a <style> block rather than passed with --css. --css
# only emits a <link>, which then depends on --embed-resources resolving the path;
# writing the style block outright removes that dependency and keeps report.css the
# single place the layout is edited.
$cssPath = Join-Path $reportDir 'report.css'
if (-not (Test-Path $cssPath)) { throw "Missing stylesheet: $cssPath" }
$css = [System.IO.File]::ReadAllText($cssPath, [System.Text.Encoding]::UTF8)
[System.IO.File]::WriteAllText($tmpHeader, "<style>`n$css`n</style>", $utf8NoBom)

# ── markdown -> standalone HTML ───────────────────────────────────────────────
$pandocArgs = @(
    $tmpMd
    '--from=gfm+raw_html'
    '--to=html5'
    '--standalone'
    '--toc'
    '--toc-depth=2'
    "--include-in-header=$tmpHeader"
    "--include-before-body=$tmpBefore"
    '--metadata', 'title=Palestrina Corpus Analysis'
    "--output=$tmpHtml"
)
& $pandoc @pandocArgs
if ($LASTEXITCODE -ne 0) { throw "pandoc failed with exit code $LASTEXITCODE" }

# ── HTML -> PDF ───────────────────────────────────────────────────────────────
if (Test-Path $outPdf) { Remove-Item $outPdf -Force }
$uri = ([System.Uri]$tmpHtml).AbsoluteUri

# Start-Process rather than a direct call: Edge writes routine chatter to stderr, and
# Windows PowerShell 5.1 turns a native program's stderr into terminating ErrorRecords
# under $ErrorActionPreference = 'Stop'. Redirecting to files keeps that away from us.
$edgeLog = Join-Path $env:TEMP 'palestrina_report_edge.log'
$proc = Start-Process -FilePath $edge -Wait -PassThru -NoNewWindow `
    -RedirectStandardError $edgeLog -RedirectStandardOutput "$edgeLog.out" `
    -ArgumentList @(
        '--headless=new', '--disable-gpu', '--no-pdf-header-footer',
        "--print-to-pdf=$outPdf", $uri
    )
if ($proc.ExitCode -ne 0) {
    throw "Edge exited with code $($proc.ExitCode). See $edgeLog"
}

# Edge returns before the file is flushed; wait briefly for it to appear.
$deadline = (Get-Date).AddSeconds(60)
while (-not (Test-Path $outPdf) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
if (-not (Test-Path $outPdf)) { throw "Edge did not produce $outPdf" }

if ($KeepIntermediate) { Write-Host "kept: $tmpMd`nkept: $tmpHtml" }
else { Remove-Item $tmpMd, $tmpHtml, $tmpHeader, $tmpBefore -ErrorAction SilentlyContinue; Remove-Item $chartDir -Recurse -ErrorAction SilentlyContinue }
Remove-Item $edgeLog, "$edgeLog.out" -ErrorAction SilentlyContinue

$kb = [Math]::Round((Get-Item $outPdf).Length / 1KB)
Write-Host ""
Write-Host "Written: $outPdf  ($kb KB)"
