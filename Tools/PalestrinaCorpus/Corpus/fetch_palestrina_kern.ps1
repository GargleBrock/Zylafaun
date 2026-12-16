# Fetches the Humdrum kern Palestrina Masses into Palestrina_Kern\ beside this script.
#
# WHAT YOU ARE DOWNLOADING. 1,318 movements across 101 Masses, encoded by John Miller and
# converted to Humdrum by Bret Aarden, distributed inside music21 at
# music21/corpus/palestrina. Every file states:
#
#     !!!YEC: Copyright 2000, John Miller
#     !!!YEM: Rights to all derivative electronic formats reserved.
#     !!!YEM: This file must be accompanied by the licensing agreement.
#     !!!YEM: A copy of the licensing agreement may be found at
#             http://www.music-cog.ohio-state.edu/HumdrumDatabases/Palestrina/license.txt
#
# That address no longer resolves. The agreement survives in the Internet Archive (captured
# March 2005 from csml.som.ohio-state.edu; a copy with its provenance is kept beside this
# project's gathered source material): non-commercial individual use, no redistribution in any
# derivative form, acknowledge John Miller in publications. This project measures these files
# and redistributes nothing derived from them; see ISS-161 and Tools\PalestrinaCorpus\README.md.
# You are downloading your own copy from the publisher, under those terms as they apply to you.
#
# WHY A SPARSE CLONE RATHER THAN 1,318 REQUESTS. One git operation fetches only the blobs of
# the one directory wanted. Asking a server for 1,318 files one at a time to get the same bytes
# is discourteous, and this project does not do it.

$ErrorActionPreference = 'Stop'

$dest     = Join-Path $PSScriptRoot 'Palestrina_Kern'
$manifest = Join-Path $PSScriptRoot 'kern_manifest.csv'
$repo     = 'https://github.com/cuthbertLab/music21.git'
$subdir   = 'music21/corpus/palestrina'

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    throw 'git is required and was not found on PATH.'
}

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("m21-kern-" + [System.Guid]::NewGuid().ToString('N'))

try {
    Write-Host "Cloning $subdir from music21 (blobless, sparse)..."
    git clone --quiet --depth 1 --filter=blob:none --sparse $repo $work
    if ($LASTEXITCODE -ne 0) { throw "git clone failed with exit code $LASTEXITCODE." }

    Push-Location $work
    try {
        git sparse-checkout set $subdir
        if ($LASTEXITCODE -ne 0) { throw "git sparse-checkout failed with exit code $LASTEXITCODE." }
    } finally { Pop-Location }

    $src = Join-Path $work ($subdir -replace '/', '\')
    if (-not (Test-Path $src)) { throw "The clone did not contain $subdir." }

    $files = Get-ChildItem -Path $src -Filter *.krn -File
    if ($files.Count -eq 0) { throw "No .krn files found in $src." }

    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    Get-ChildItem -Path $dest -Filter *.krn -File | Remove-Item -Force

    $rows = New-Object System.Collections.Generic.List[object]
    foreach ($f in $files | Sort-Object Name) {
        $target = Join-Path $dest $f.Name
        Copy-Item -Path $f.FullName -Destination $target -Force

        # Every file must be kern and must name its parent work, or the reader cannot place it.
        $head = Get-Content -Path $target -TotalCount 40
        $isKern = ($head | Where-Object { $_ -like '**kern*' }).Count -gt 0
        $opr    = ($head | Where-Object { $_ -like '!!!OPR:*' } | Select-Object -First 1)
        $otl    = ($head | Where-Object { $_ -like '!!!OTL:*' } | Select-Object -First 1)

        $status = 'ok'
        if (-not $isKern) { $status = 'NOT KERN' }
        elseif (-not $opr) { $status = 'NO OPR' }

        $rows.Add([pscustomobject]@{
            File     = $f.Name
            Work     = if ($opr) { ($opr -replace '^!!!OPR:\s*', '') } else { '' }
            Movement = if ($otl) { ($otl -replace '^!!!OTL:\s*', '') } else { '' }
            Bytes    = (Get-Item $target).Length
            Sha256   = (Get-FileHash -Path $target -Algorithm SHA256).Hash
            Status   = $status
        })
    }

    $rows | Export-Csv -Path $manifest -NoTypeInformation -Encoding utf8

    $bad = @($rows | Where-Object { $_.Status -ne 'ok' })
    Write-Host ""
    Write-Host ("Wrote {0} files to {1}" -f $rows.Count, $dest)
    Write-Host ("Manifest: {0}" -f $manifest)
    Write-Host ("Works: {0}" -f (($rows | Select-Object -ExpandProperty Work -Unique).Count))
    if ($bad.Count -gt 0) {
        Write-Host ("WARNING: {0} file(s) failed their check:" -f $bad.Count)
        $bad | ForEach-Object { Write-Host ("  {0}: {1}" -f $_.File, $_.Status) }
    }
    Write-Host ""
    Write-Host "Compare this manifest against the committed one. A differing hash means the"
    Write-Host "publisher changed that file since the committed results were measured, and your"
    Write-Host "numbers will differ from the committed ones."
}
finally {
    if (Test-Path $work) {
        # A blobless clone leaves read-only pack files behind; clear the bit before removing.
        Get-ChildItem -Path $work -Recurse -Force | ForEach-Object { $_.Attributes = 'Normal' }
        Remove-Item -Path $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}
