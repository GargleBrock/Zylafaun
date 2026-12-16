#!/usr/bin/perl
# s1_corpus.pl -- re-derive the Section 1 corpus properties from notes.csv (streamed) and corpus_overlap.csv
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";

# ---- corpus_overlap.csv: dropped MIDI movements and their notes
{
  open(my $fh, '<', "$R/corpus_overlap.csv") or die $!;
  my $hdr = <$fh>;
  my (%dec, %decnotes);
  while (my $l = <$fh>) { chomp $l; my @c = split /,/, $l; $dec{$c[2]}++; $decnotes{$c[2]} += $c[7]; }
  print "corpus_overlap: ", join(", ", map {"$_: $dec{$_} movements, $decnotes{$_} notes"} sort keys %dec), "\n";
}

# ---- notes.csv stream
open(my $fh, '<', "$R/notes.csv") or die $!;
my $hdr = <$fh>;
my $n = 0;
my (%files, %mass, %voices, %vpm);
my ($motetNotes, $kernFiles) = (0, 0);
my (%fusaFile);                       # fusa (96-tick) count per file
my ($fusa, $fusaOff, $fusaOffB, $semifusa) = (0,0,0,0);
my (%barlen);                         # file -> {barlen -> count}
my (%phraseNotes);                    # (file|rank|phraseindex) -> count  (analyzer's PhraseIndex)
my (%ph);                             # my own phrase counts at thresholds
my %thr = (96=>0, 192=>0, 384=>0);
my ($overlap, $zero, $neg) = (0,0,0);
my ($motetGapsShort, $motetGapsShortList) = (0, '');
my (%fusaRuns);                       # run length -> count (runs of >= 3)
my $fusaRunsMotet = 0;
my @curKey;                           # current voice stream state
my ($pkey, $pon, $pdur, $pfile, $ppi, $run) = ('', undef, undef, '', undef, 0);
my %prevBarStart;                      # per file: last (measure, barStart)
my %unsorted = ();                     # voice streams found out of tick order
my %medianLen;                        # note counts per phrase for the analyzer's phrase def
while (my $l = <$fh>) {
  chomp $l; $n++;
  my ($file,$voice,$rank,$position,$on,$dur,$pitch,$name,$meas,$beat,$pi,$si) = split /,/, $l;
  $files{$file}++;
  my $key = "$file|$rank";
  $voices{$key}++;
  if ($file =~ /\.mid$/i) { $motetNotes++; }
  if ($file =~ /^Palestrina_Kern[\\\/]([^\\\/]+)[\\\/]/) { $mass{$1}++; }
  # durations
  $zero++ if $dur == 0; $neg++ if $dur < 0;
  $semifusa++ if $dur == 48;
  if ($dur == 96) {
    $fusa++; $fusaFile{$file}++;
    my $q = $beat - 1;                     # quarters into the bar, 0-based
    my $isEvenInt = ($q =~ /^\d+$/ && $q % 2 == 0);
    $fusaOff++ unless $isEvenInt;          # off the tactus: odd quarter or sub-quarter
  }
  # bar length inference: barStart = OnTick - (Beat-1)*192
  my $bs = $on - ($beat - 1) * 192;
  if (exists $prevBarStart{$file}) {
    my ($pm, $pbs) = @{$prevBarStart{$file}};
    if ($meas > $pm && (($bs - $pbs) % ($meas - $pm)) == 0) {
      my $bl = ($bs - $pbs) / ($meas - $pm);
      $barlen{$file}{$bl}++ if $bl > 0;
    }
  }
  $prevBarStart{$file} = [$meas, $bs];
  # analyzer phrases
  $phraseNotes{"$key|$pi"}++;
  # own phrase thresholds and overlap check (voice streams must be contiguous and tick-sorted)
  if ($key ne $pkey) {
    # new voice stream
    if ($run >= 3) { $fusaRuns{$run}++; $fusaRunsMotet++ if $pfile =~ /\.mid$/i; }
    $run = 0;
    $thr{$_}++ for keys %thr;              # every stream starts a phrase
    ($pkey, $pon, $pdur, $pfile, $ppi) = ($key, $on, $dur, $file, $pi);
    $run = ($dur == 96) ? 1 : 0;
    next;
  }
  my $gap = $on - ($pon + $pdur);
  if ($on < $pon) { $unsorted{$key}++; }
  $overlap++ if $gap < 0;
  for my $t (keys %thr) { $thr{$t}++ if $gap >= $t; }
  if ($file =~ /\.mid$/i && $gap > 0 && $gap < 192) { $motetGapsShort++; $motetGapsShortList .= " $gap"; }
  # fusa runs: consecutive notes of the voice (any gap) all 96 ticks
  if ($dur == 96) { $run++; } else { if ($run >= 3) { $fusaRuns{$run}++; $fusaRunsMotet++ if $file =~ /\.mid$/i; } $run = 0; }
  ($pon, $pdur, $pfile, $ppi) = ($on, $dur, $file, $pi);
}
if ($run >= 3) { $fusaRuns{$run}++; $fusaRunsMotet++ if $pfile =~ /\.mid$/i; }
close $fh;

print "notes = $n\n";
print "movements (distinct File) = ", scalar(keys %files), "\n";
my $kern = grep { !/\.mid$/i } keys %files; my $mid = grep { /\.mid$/i } keys %files;
print "kern files = $kern, mid files = $mid; motet notes = $motetNotes\n";
print "Masses (distinct kern folders) = ", scalar(keys %mass), "\n";
print "voices (distinct File|Rank) = ", scalar(keys %voices), "\n";
my %vcount; for my $k (keys %voices) { my ($f) = split /\|/, $k; $vcount{$f}++; }
my %vhist; $vhist{$_}++ for values %vcount;
print "voices per movement: ", join(", ", map {"$_ voices: $vhist{$_}"} sort { $a <=> $b } keys %vhist), "\n";
print "overlapping notes = $overlap, zero-length = $zero, negative = $neg; unsorted voice streams = ", scalar(keys %unsorted), "\n";
# meters
my %meter;
for my $f (keys %files) {
  my $h = $barlen{$f};
  my ($best) = sort { $h->{$b} <=> $h->{$a} } keys %$h;
  $best = 'none' unless defined $best;
  $meter{$best}++;
  print "  motet bar length = $best\n" if $f =~ /\.mid$/i;
}
print "dominant bar length per movement (ticks): ", join(", ", map {"$_: $meter{$_}"} sort keys %meter), "\n";
# phrases
my @lens = values %phraseNotes;
my $np = scalar @lens;
@lens = sort { $a <=> $b } @lens;
sub pct_nr { my ($a, $q) = @_; my $i = int($q * scalar(@$a) + 0.999999) - 1; $i = 0 if $i < 0; return $a->[$i]; }
my $med = (@lens % 2) ? $lens[$#lens/2] : ($lens[@lens/2 - 1] + $lens[@lens/2]) / 2;
print "phrases (analyzer PhraseIndex) = $np; median note count = $med; p10/p50/p90 (nearest rank) = ",
      pct_nr(\@lens, .1), "/", pct_nr(\@lens, .5), "/", pct_nr(\@lens, .9), "\n";
my $ge4 = grep { $_ >= 4 } @lens; print "phrases of >= 4 notes = $ge4\n";
print "own phrase counts by rest threshold (gap >= t starts a phrase): ", join(", ", map {"$_: $thr{$_}"} sort { $a <=> $b } keys %thr), "\n";
# fusa
printf "fusa (96 ticks) = %d; off the tactus = %d (%.1f%%); semifusa (48) = %d\n", $fusa, $fusaOff, 100*$fusaOff/$fusa, $semifusa;
print "fusa runs of >= 3 by length: ", join(", ", map {"len $_: $fusaRuns{$_}"} sort { $a <=> $b } keys %fusaRuns), "; total = ", eval { my $s=0; $s+=$_ for values %fusaRuns; $s }, "; in the motet = $fusaRunsMotet\n";
my ($mf) = grep { /\.mid$/i } keys %files; print "fusae in the motet = ", ($fusaFile{$mf} // 0), "\n";
print "motet gaps shorter than a semiminim (0 < gap < 192) = $motetGapsShort$motetGapsShortList\n";
printf "ratio 670523 / (34325 + motet notes %d) = %.2f\n", $motetNotes, 670523/(34325+$motetNotes);
# distinct (File, Voice) as a cross-check on the voice count
