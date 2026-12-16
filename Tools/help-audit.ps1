# help-audit.ps1 — reports help topics whose controls changed AFTER the help text
# was last touched, so the text can be re-read against the control.
#
# It cannot prove prose wrong; it points at exactly the pairs that need re-reading.
# Run from anywhere: powershell -File Tools\help-audit.ps1
#
# Pairing:
#   - Every HelpTopic="x" on a XAML element pairs topic x with that XAML file
#     (and its .xaml.cs, when present).
#   - Every HelpService.Show("x", ...) call in a .cs file pairs topic x with that file.
#   - $ExtraTopicFiles adds hand-maintained pairs for drawer content that lives in
#     OTHER files than the bar's declaring file. Extend it when a drawer gains a
#     hosted control in a new file.
#
# A file's "changed" time is its last commit time, or its on-disk write time when it
# carries uncommitted changes. Exit code: 1 when any topic looks stale or is missing
# its .md file, 0 otherwise.
#
# Once-a-day gate (his order 2026-09-06): a completed run stamps the calendar date,
# its exit code, and the time into a file in THIS worktree's own git directory (so
# the stamp is per tree and can never be tracked or merged). A same-day invocation
# prints one SKIPPED line and exits with the stamped run's exit code instead of
# scanning again. Pass -Force to run regardless (and restamp). A run that crashes
# writes no stamp, so the next invocation runs in full.

param([switch]$Force)

$Root = Split-Path $PSScriptRoot -Parent
$ContentDir = Join-Path $Root 'Help\Content'

# ------------------------------------------------------------ once-a-day gate
$gitDir = git -C $Root rev-parse --absolute-git-dir
if ([string]::IsNullOrWhiteSpace($gitDir)) { $gitDir = $Root }
$StampPath = Join-Path $gitDir 'help-audit-last-run.txt'

if (-not $Force -and (Test-Path $StampPath)) {
    $stamp = @(Get-Content $StampPath)
    if ($stamp.Count -ge 1 -and $stamp[0] -eq (Get-Date).ToString('yyyy-MM-dd')) {
        $stampCode = 0
        if ($stamp.Count -ge 2) { [void][int]::TryParse($stamp[1], [ref]$stampCode) }
        $when = if ($stamp.Count -ge 3) { $stamp[2] } else { $stamp[0] }
        $verdict = if ($stampCode -eq 0) { 'clean' } else { 'findings stood - pass -Force to see them' }
        Write-Host ("SKIPPED  help audit already ran today in this tree (" + $when + "); result: " + $verdict + ".")
        exit $stampCode
    }
}

# Drawer content hosted outside the declaring file, per topic (repo-relative paths).
$ExtraTopicFiles = @{
    'contrapuntal-textures'        = @('Views\Controls\ContrapuntalStyleSelector\ContrapuntalTexturePanel.xaml',
                                       'Views\Controls\ContrapuntalStyleSelector\ContrapuntalTexturePanel.xaml.cs')
    'contrapuntal-style-refinement' = @('Views\Controls\ContrapuntalStyleSelector\StyleRefinementPanel.xaml',
                                       'Views\Controls\ContrapuntalStyleSelector\StyleRefinementPanel.xaml.cs',
                                       'Services\Generators\Counterpoint\Idioms\StyleSettingsPresets.cs',
                                       'Services\Generators\Counterpoint\IDissonanceJudge.cs')
    'contrapuntal-idiom-style'     = @('Views\Controls\StyleTimeline\StyleTimelineControl.cs',
                                       'Services\Generators\Counterpoint\Idioms\StyleSettingsPresets.cs')
    'contrapuntal-figure-misfit'   = @('Views\Controls\PriorityOrderList.cs',
                                       'Services\Generators\Counterpoint\Agents\FigureMisfitPriority.cs')
    'extrema-function-editor'      = @('Views\Controls\ExtremaFunctionEditorControl.xaml',
                                       'Views\Controls\ExtremaFunctionEditorControl.xaml.cs')
    'attribute-creation'           = @('Views\Controls\AttributeDefinitionControl.xaml',
                                       'Views\Controls\AttributeDefinitionControl.xaml.cs')
    'channel-initialization'       = @('Views\Controls\SurfaceChannelInitializationControl.xaml',
                                       'Views\Controls\SurfaceChannelInitializationControl.xaml.cs')
    # D484 fourteenth amendment (2026-11-26): the time, key and tempo stand in the
    # Sketch's voice drawer; their own bar (which declared this topic) is removed.
    'sketch-signatures'            = @('Views\SketchView.xaml',
                                       'Views\SketchView.xaml.cs')
    'composition-idiom-attributes' = @('Views\Controls\IdiomSpecControl.xaml',
                                       'Views\Controls\IdiomSpecControl.xaml.cs')
    'mode-features-editor'         = @('Views\Controls\ModeProfileEditorControl.xaml',
                                       # the Mode/Rhythm lane shown in this bar's top lane
                                       # is declared in ChantFormControl.xaml (2026-08-23)
                                       'Views\Controls\ChantFormControl.xaml',
                                       # the Walker tab's rows are code-built (D229, 2026-08-24)
                                       'Views\Controls\WalkerParametersEditorControl.cs',
                                       'Views\Controls\SyllableCellEditorControl.xaml',
                                       'Services\Infrastructure\StochasticChant\UI\StochasticChantGenerator.xaml')
    'rhythm-accent-bars'           = @('Views\Controls\RhythmAccentBarControl.xaml',
                                       'Views\Controls\RhythmAccentBarControl.xaml.cs')
    # D211 (2026-08-21): the Rhythm Studio's five drop-down bars became a pseudo-tab
    # lane, so its five topic keys no longer stand in XAML HelpTopic attributes — they
    # are named in the window's own HelpTopicOf switch and shown through
    # ShowForElement. Pair each with the window here so the audit still tracks them.
    'rhythm-templates'             = @('Views\RhythmStudioWindow.xaml',
                                       'Views\RhythmStudioWindow.xaml.cs')
    'traditional-rhythms'          = @('Views\RhythmStudioWindow.xaml',
                                       'Views\RhythmStudioWindow.xaml.cs')
    # The panel's own percussion line was deleted 2026-08-28 (superseded by the
    # header's display lane), so the topic tracks the keypad and that lane instead.
    'rhythm-keypad-entry'          = @('Views\Controls\KeypadControl.xaml',
                                       'Views\Controls\PercussionChannelLane.xaml.cs')
    # The keypad's own "?" (2026-08-09). Its page describes the shared control, so
    # it tracks the control's two files and the layout table both hosts read.
    'keypad'                       = @('Views\Controls\KeypadControl.xaml',
                                       'Views\Controls\KeypadControl.xaml.cs',
                                       'Models\KeypadDurationLayout.cs')
    'dissonance-interval-weights'  = @('Views\Controls\DissonanceProfileEditor.cs')
    'dissonance-octave-spread'     = @('Views\Controls\DissonanceProfileEditor.cs')
    'dissonance-root-finder'       = @('Views\Controls\DissonanceProfileEditor.cs')
    'dissonance-resonance'         = @('Views\Controls\DissonanceProfileEditor.cs')
    'rhythm-generator'             = @('Views\Controls\PercussionChannelLane.xaml.cs',
                                       'Views\RhythmStudioWindow.xaml',
                                       'Views\RhythmStudioWindow.xaml.cs')
    'chant-suite-rest-lengths'     = @('Views\Controls\RestLengthEditorControl.xaml',
                                       'Views\Controls\RestLengthEditorControl.xaml.cs')
    'chant-suite-dynamics'         = @('Views\Controls\DynamicsEditorControl.xaml',
                                       'Views\Controls\DynamicsEditorControl.xaml.cs')
    'chant-suite-realization-vector' = @('Views\Controls\RealizationMixSlider.xaml',
                                       'Views\Controls\RealizationMixSlider.xaml.cs')
}

# ---------------------------------------------------------------- gather pairs
$topicFiles = @{}   # topic -> [System.Collections.Generic.List[string]] of repo-relative files

function Add-Pair([string]$topic, [string]$relPath) {
    if (-not $topicFiles.ContainsKey($topic)) { $topicFiles[$topic] = New-Object System.Collections.Generic.List[string] }
    if (-not $topicFiles[$topic].Contains($relPath)) { $topicFiles[$topic].Add($relPath) }
}

$viewFiles = Get-ChildItem (Join-Path $Root 'Views') -Recurse -Include *.xaml, *.cs
foreach ($f in $viewFiles) {
    $rel = $f.FullName.Substring($Root.Length + 1)
    $text = Get-Content $f.FullName -Raw
    if ([string]::IsNullOrEmpty($text)) { continue }
    if ($f.Extension -eq '.xaml') {
        foreach ($m in [regex]::Matches($text, 'HelpTopic="([^"]+)"')) {
            Add-Pair $m.Groups[1].Value $rel
            $cb = $rel + '.cs'
            if (Test-Path (Join-Path $Root $cb)) { Add-Pair $m.Groups[1].Value $cb }
        }
    } else {
        # The ways code shows a topic: the service directly (Show and the
        # element-tree ShowForElement), the piano roll's topic helper, and its
        # help-menu builder (header, topic).
        foreach ($pattern in 'HelpService\.Show\("([^"]+)"',
                             'HelpService\.ShowForElement\("([^"]+)"',
                             'ShowHelpTopic\("([^"]+)"',
                             'BuildHelpMenuItem\("[^"]*",\s*"([^"]+)"') {
            foreach ($m in [regex]::Matches($text, $pattern)) {
                Add-Pair $m.Groups[1].Value $rel
            }
        }
    }
}
foreach ($topic in $ExtraTopicFiles.Keys) {
    foreach ($rel in $ExtraTopicFiles[$topic]) {
        if (Test-Path (Join-Path $Root $rel)) { Add-Pair $topic $rel }
        else { Write-Host ("note: extra pair for '" + $topic + "' names a missing file: " + $rel) -ForegroundColor DarkYellow }
    }
}

# ------------------------------------------------------- changed-time per file
$dirty = @{}
foreach ($line in (git -C $Root status --porcelain)) {
    if ($line.Length -gt 3) { $dirty[$line.Substring(3).Trim('"').Replace('/', '\')] = $true }
}

function Get-ChangedTime([string]$relPath) {
    if ($dirty.ContainsKey($relPath)) {
        return (Get-Item (Join-Path $Root $relPath)).LastWriteTimeUtc
    }
    $ct = git -C $Root log -1 --format=%ct -- $relPath
    if ([string]::IsNullOrWhiteSpace($ct)) { return [datetime]::MinValue }
    return [DateTimeOffset]::FromUnixTimeSeconds([long]$ct).UtcDateTime
}

# ---------------------------------------------------------------------- report
$anyProblem = $false
foreach ($topic in ($topicFiles.Keys | Sort-Object)) {
    $helpRel = "Help\Content\$topic.md"
    if (-not (Test-Path (Join-Path $Root $helpRel))) {
        Write-Host "MISSING  $topic - no $helpRel" -ForegroundColor Red
        $anyProblem = $true
        continue
    }
    $helpTime = Get-ChangedTime $helpRel
    $newer = @()
    foreach ($rel in $topicFiles[$topic]) {
        $t = Get-ChangedTime $rel
        if ($t -gt $helpTime) { $newer += "$rel ($($t.ToString('yyyy-MM-dd HH:mm')))" }
    }
    if ($newer.Count -gt 0) {
        Write-Host "RE-READ  $topic - help last touched $($helpTime.ToString('yyyy-MM-dd HH:mm')), these changed later:" -ForegroundColor Yellow
        foreach ($n in $newer) { Write-Host "         $n" -ForegroundColor Yellow }
        $anyProblem = $true
    } else {
        Write-Host "ok       $topic"
    }
}

# User notes addressed to Claude, left via the help window's edit mode
# ("Insert note to Claude" writes <!-- FOR-CLAUDE: ... --> into the .md; the renderer
# never shows them). Each note is a correction directive: digest it, correct the page
# text, DELETE the note - in the same commit. Recursive, so notes left in glossary
# entries (Help\Content\Glossary, edited through the Glossary window) are reported too.
foreach ($md in Get-ChildItem $ContentDir -Filter *.md -Recurse) {
    $noteText = Get-Content $md.FullName -Raw
    if ([string]::IsNullOrEmpty($noteText)) { continue }
    $name = $md.FullName.Substring($ContentDir.Length + 1) -replace '\.md$', ''
    foreach ($m in [regex]::Matches($noteText, '<!--\s*FOR-CLAUDE:(.*?)-->', 'Singleline')) {
        $summary = ($m.Groups[1].Value -replace '\s+', ' ').Trim()
        if ($summary.Length -gt 120) { $summary = $summary.Substring(0, 120) + '...' }
        Write-Host ("NOTES    " + $name + " - user note: " + $summary) -ForegroundColor Cyan
        $anyProblem = $true
    }
}

# Notes to Claude left in HELP CARDS (D457): the card editor's "Insert note to Claude"
# writes <!-- FOR-CLAUDE: ... --> into the card's text, which is saved into the
# HelpCard.Text attribute of the XAML that authors it, encoded (&lt;!-- ... --&gt;);
# the card never shows it. Same directive: digest, correct the card's text, delete
# the note, in the same commit.
foreach ($x in Get-ChildItem (Join-Path $Root 'Views') -Recurse -Filter *.xaml) {
    $xamlText = Get-Content $x.FullName -Raw
    if ([string]::IsNullOrEmpty($xamlText) -or -not $xamlText.Contains('FOR-CLAUDE')) { continue }
    $rel = $x.FullName.Substring($Root.Length + 1)
    foreach ($m in [regex]::Matches($xamlText, '&lt;!--\s*FOR-CLAUDE:(.*?)--&gt;', 'Singleline')) {
        $summary = (($m.Groups[1].Value -replace '&#10;', ' ') -replace '\s+', ' ').Trim()
        if ($summary.Length -gt 120) { $summary = $summary.Substring(0, 120) + '...' }
        Write-Host ("NOTES    " + $rel + " - help card note: " + $summary) -ForegroundColor Cyan
        $anyProblem = $true
    }
}

# Orphan content files (informational; window-chrome topics referenced only from
# code are already captured by the HelpService.Show scan).
foreach ($md in Get-ChildItem $ContentDir -Filter *.md) {
    $key = [IO.Path]::GetFileNameWithoutExtension($md.Name)
    if (-not $topicFiles.ContainsKey($key)) {
        Write-Host "orphan?  $key - no XAML HelpTopic or HelpService.Show references it" -ForegroundColor DarkYellow
    }
}

# A completed run stamps date, exit code, time — read by the once-a-day gate above.
$exitCode = if ($anyProblem) { 1 } else { 0 }
try {
    Set-Content -Path $StampPath -Encoding Ascii -Value @(
        (Get-Date).ToString('yyyy-MM-dd'), $exitCode, (Get-Date).ToString('yyyy-MM-dd HH:mm:ss'))
} catch {}
exit $exitCode
