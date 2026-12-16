$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot 'Palestrina_Curated_MIDI'
New-Item -ItemType Directory -Force -Path $root | Out-Null

$items = @(
# Missa Brevis
@('Missa_Brevis','01_Kyrie.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Brevis/1-Kyrie.mid'),
@('Missa_Brevis','02_Gloria.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Brevis/2-Gloria.mid'),
@('Missa_Brevis','03_Credo.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Brevis/3-Credo.mid'),
@('Missa_Brevis','04_Sanctus.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Brevis/4-Sanctus.mid'),
@('Missa_Brevis','05_Benedictus.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Brevis/5-Bened.mid'),
@('Missa_Brevis','06_Agnus_Dei_I.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Brevis/6-Agnus1.mid'),
@('Missa_Brevis','07_Agnus_Dei_II.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Brevis/6-Agnus2.mid'),
# Missa Papae Marcelli
@('Missa_Papae_Marcelli','01_Kyrie.mid','https://www.learnchoralmusic.co.uk/Palestrina/MissaPapaeMarcelli/1-Kyrie.mid'),
@('Missa_Papae_Marcelli','02_Gloria.mid','https://www.learnchoralmusic.co.uk/Palestrina/MissaPapaeMarcelli/2-Gloria.mid'),
@('Missa_Papae_Marcelli','03_Credo.mid','https://www.learnchoralmusic.co.uk/Palestrina/MissaPapaeMarcelli/3-Credo.mid'),
@('Missa_Papae_Marcelli','04_Sanctus.mid','https://www.learnchoralmusic.co.uk/Palestrina/MissaPapaeMarcelli/4-Sancts.mid'),
@('Missa_Papae_Marcelli','05_Benedictus.mid','https://www.learnchoralmusic.co.uk/Palestrina/MissaPapaeMarcelli/5-Bened.mid'),
@('Missa_Papae_Marcelli','06_Agnus_Dei_I.mid','https://www.learnchoralmusic.co.uk/Palestrina/MissaPapaeMarcelli/6-Agnus1.mid'),
@('Missa_Papae_Marcelli','07_Agnus_Dei_II.mid','https://www.learnchoralmusic.co.uk/Palestrina/MissaPapaeMarcelli/7-Agnus2.mid'),
# Missa Nigra sum
@('Missa_Nigra_sum','01_Kyrie.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa-Nigra-sum/1-Kyrie.mid'),
@('Missa_Nigra_sum','02_Gloria.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa-Nigra-sum/2-Gloria.mid'),
@('Missa_Nigra_sum','03_Credo.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa-Nigra-sum/3-Credo.mid'),
@('Missa_Nigra_sum','04_Sanctus.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa-Nigra-sum/4-Sanct.mid'),
@('Missa_Nigra_sum','05_Hosanna.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa-Nigra-sum/5-Hosan.mid'),
@('Missa_Nigra_sum','06_Benedictus.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa-Nigra-sum/6-Bened.mid'),
@('Missa_Nigra_sum','07_Agnus_Dei_I.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa-Nigra-sum/7-Agnus1.mid'),
@('Missa_Nigra_sum','08_Agnus_Dei_II.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa-Nigra-sum/7-Agnus2.mid'),
# Missa Nasce la gioja mia
@('Missa_Nasce_la_gioja_mia','01_Kyrie.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Nasce/1-Kyrie.mid'),
@('Missa_Nasce_la_gioja_mia','02_Gloria.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Nasce/2-Gloria.mid'),
@('Missa_Nasce_la_gioja_mia','03_Credo.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Nasce/3-Credo.mid'),
@('Missa_Nasce_la_gioja_mia','04_Sanctus.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Nasce/4-Sanct.mid'),
@('Missa_Nasce_la_gioja_mia','05_Benedictus.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Nasce/5-Bened.mid'),
@('Missa_Nasce_la_gioja_mia','06_Agnus_Dei_I.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Nasce/6-Agnus1.mid'),
@('Missa_Nasce_la_gioja_mia','07_Agnus_Dei_II.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Nasce/6-Agnus2.mid'),
# Missa Sicut lilium inter spinas
@('Missa_Sicut_lilium_inter_spinas','01_Kyrie.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Sicut%20Lilium/1-Kyrie.mid'),
@('Missa_Sicut_lilium_inter_spinas','02_Gloria.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Sicut%20Lilium/2-Gloria.mid'),
@('Missa_Sicut_lilium_inter_spinas','03_Credo.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Sicut%20Lilium/3-Credo.mid'),
@('Missa_Sicut_lilium_inter_spinas','04_Sanctus.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Sicut%20Lilium/4-Sanct.mid'),
@('Missa_Sicut_lilium_inter_spinas','05_Benedictus.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Sicut%20Lilium/5a-Bened.mid'),
@('Missa_Sicut_lilium_inter_spinas','06_Hosanna.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Sicut%20Lilium/5b-Hosan.mid'),
@('Missa_Sicut_lilium_inter_spinas','07_Agnus_Dei.mid','https://www.learnchoralmusic.co.uk/Palestrina/Missa%20Sicut%20Lilium/6-Agnus.mid'),
# Motet pair
@('Motets','Sicut_cervus_and_Sitivit_anima_mea.mid','https://www.learnchoralmusic.co.uk/Palestrina/Sicut%20cervus/Sicut.mid')
)

$log = @()
foreach ($item in $items) {
    $folder = Join-Path $root $item[0]
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    $target = Join-Path $folder $item[1]
    try {
        Invoke-WebRequest -Uri $item[2] -OutFile $target -UseBasicParsing
        $bytes = (Get-Item $target).Length
        if ($bytes -lt 64) { throw "Downloaded file is unexpectedly small ($bytes bytes)." }
        $header = [System.IO.File]::ReadAllBytes($target)[0..3]
        $magic = -join ($header | ForEach-Object {[char]$_})
        if ($magic -ne 'MThd') { throw "Not a standard MIDI file (missing MThd header)." }
        $hash = (Get-FileHash $target -Algorithm SHA256).Hash
        $log += [pscustomobject]@{Work=$item[0];File=$item[1];Bytes=$bytes;SHA256=$hash;URL=$item[2];Status='Downloaded'}
        Write-Host "OK  $($item[0]) / $($item[1])"
    } catch {
        Remove-Item $target -ErrorAction SilentlyContinue
        $log += [pscustomobject]@{Work=$item[0];File=$item[1];Bytes=0;SHA256='';URL=$item[2];Status="FAILED: $($_.Exception.Message)"}
        Write-Warning "FAILED $($item[0]) / $($item[1]): $($_.Exception.Message)"
    }
}
$log | Export-Csv (Join-Path $root 'download_manifest.csv') -NoTypeInformation -Encoding UTF8

$ok = ($log | Where-Object { $_.Status -eq 'Downloaded' }).Count
$bad = ($log | Where-Object { $_.Status -ne 'Downloaded' }).Count
Write-Host "`nFinished. $ok downloaded, $bad failed."
Write-Host "Files: $root"
Write-Host "Compare the SHA-256 column of download_manifest.csv against the copy committed"
Write-Host "beside this script to confirm you have the same bytes the published results used."
Write-Host "`nNext: dotnet run --project ..\PalestrinaAnalysis"
