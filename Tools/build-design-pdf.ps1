<#
    Builds one PDF from one design document in Design, etc.

        <Source>.md -> pandoc -> standalone HTML with the corpus report's stylesheet
                    -> headless Edge -> <Source>.pdf beside the source

    The same two-program route as Tools\PalestrinaCorpus\Report\build-report-pdf.ps1,
    and for the same reason: pandoc parses the markdown, Edge lays out the pages.
    Requires pandoc (winget install JohnMacFarlane.Pandoc) and Microsoft Edge.

    Usage:  powershell -File Tools\build-design-pdf.ps1 -Source "Design, etc\X.md" -Title "X" [-Subtitle "..."]
#>
param(
    [Parameter(Mandatory)] [string]$Source,
    [Parameter(Mandatory)] [string]$Title,
    [string]$Subtitle = '',
    [switch]$KeepIntermediate
)
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path $PSScriptRoot -Parent
$src = if ([System.IO.Path]::IsPathRooted($Source)) { $Source } else { Join-Path $repoRoot $Source }
if (-not (Test-Path $src)) { throw "Missing source document: $src" }
$outPdf = [System.IO.Path]::ChangeExtension($src, '.pdf')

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

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$stem      = [System.IO.Path]::GetFileNameWithoutExtension($src)
$tmpMd     = Join-Path $env:TEMP "$stem.md"
$tmpHtml   = Join-Path $env:TEMP "$stem.html"
$tmpHeader = Join-Path $env:TEMP "$stem.header.html"
$tmpBefore = Join-Path $env:TEMP "$stem.title.html"

$lines = [System.IO.File]::ReadAllLines($src, [System.Text.Encoding]::UTF8)
if ($lines.Count -gt 0) { $lines[0] = $lines[0].TrimStart([char]0xFEFF) }
[System.IO.File]::WriteAllLines($tmpMd, $lines, $utf8NoBom)

$generated = Get-Date -Format 'yyyy-MM-dd'
$sub = if ($Subtitle) { "<div class=""subtitle"">$Subtitle</div>" } else { '' }
$titlePage = @"
<div class="titlepage">
  <div class="maintitle">$Title</div>
  $sub
  <div class="rule"></div>
  <div class="meta"><div><span class="label">Built</span> &nbsp; $generated</div></div>
  <div class="provenance">Generated from <code>Design, etc\$stem.md</code> by <code>Tools\build-design-pdf.ps1</code>. The Markdown is the source; edit it, not the PDF.</div>
</div>
"@
[System.IO.File]::WriteAllText($tmpBefore, $titlePage, $utf8NoBom)

$cssPath = Join-Path $repoRoot 'Tools\PalestrinaCorpus\Report\report.css'
if (-not (Test-Path $cssPath)) { throw "Missing stylesheet: $cssPath" }
$css = [System.IO.File]::ReadAllText($cssPath, [System.Text.Encoding]::UTF8)
[System.IO.File]::WriteAllText($tmpHeader, "<style>`n$css`n</style>", $utf8NoBom)

$pandocArgs = @(
    $tmpMd, '--from=gfm+raw_html', '--to=html5', '--standalone', '--toc', '--toc-depth=2',
    "--include-in-header=$tmpHeader", "--include-before-body=$tmpBefore",
    '--metadata', "title=$Title", "--output=$tmpHtml"
)
& $pandoc @pandocArgs
if ($LASTEXITCODE -ne 0) { throw "pandoc failed with exit code $LASTEXITCODE" }

if (Test-Path $outPdf) { Remove-Item $outPdf -Force }
$uri = ([System.Uri]$tmpHtml).AbsoluteUri
$edgeLog = Join-Path $env:TEMP "$stem.edge.log"
$proc = Start-Process -FilePath $edge -Wait -PassThru -NoNewWindow `
    -RedirectStandardError $edgeLog -RedirectStandardOutput "$edgeLog.out" `
    -ArgumentList @('--headless=new', '--disable-gpu', '--no-pdf-header-footer', "--print-to-pdf=`"$outPdf`"", "`"$uri`"")
if ($proc.ExitCode -ne 0) { throw "Edge exited with code $($proc.ExitCode). See $edgeLog" }
$deadline = (Get-Date).AddSeconds(60)
while (-not (Test-Path $outPdf) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
if (-not (Test-Path $outPdf)) { throw "Edge did not produce $outPdf" }

if ($KeepIntermediate) { Write-Host "kept: $tmpMd`nkept: $tmpHtml" }
else { Remove-Item $tmpMd, $tmpHtml, $tmpHeader, $tmpBefore -ErrorAction SilentlyContinue }
Remove-Item $edgeLog, "$edgeLog.out" -ErrorAction SilentlyContinue
$kb = [Math]::Round((Get-Item $outPdf).Length / 1KB)
Write-Host "Written: $outPdf  ($kb KB)"
