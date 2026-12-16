#!/usr/bin/perl
# 02_notes_sanity.pl -- structure checks on notes.csv before the crossing sweep.
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $f = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/notes.csv';
open my $fh, '<', $f or die "$f: $!";
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
my $ncol = @cols;
my ($rows, $badcols, $zero, $neg) = (0,0,0,0);
my (%files, %fileChanges, %names);
my $prevFile = ''; my $changes = 0;
my %V;   # file -> si -> {rank, name, pos, cnt, ticks, sumPT, sumP, notes=>[[on,end]]}
while (my $l = <$fh>) {
  $l =~ s/\r?\n$//; next if $l eq '';
  my @v = split /,/, $l, -1;
  $badcols++ if @v != $ncol;
  $rows++;
  my $file = $v[$ix{File}];
  if ($file ne $prevFile) { $changes++; $prevFile = $file; }
  $files{$file}++;
  my ($si, $rank, $name, $pos, $on, $dur, $p) = @v[$ix{ScoreIndex}, $ix{Rank}, $ix{Voice}, $ix{Position}, $ix{OnTick}, $ix{DurTicks}, $ix{Pitch}];
  $zero++ if $dur == 0; $neg++ if $dur < 0;
  my $vv = $V{$file}{$si} ||= { rank=>$rank, name=>$name, pos=>$pos, cnt=>0, ticks=>0, sumPT=>0, sumP=>0, notes=>[] };
  $vv->{rankMix}++ if $vv->{rank} ne $rank;
  $vv->{nameMix}++ if $vv->{name} ne $name;
  $vv->{posMix}++  if $vv->{pos}  ne $pos;
  $vv->{cnt}++; $vv->{ticks} += $dur; $vv->{sumPT} += $p*$dur; $vv->{sumP} += $p;
  push @{$vv->{notes}}, [$on, $on+$dur];
}
close $fh;
printf "rows %d (brief says 670,523); distinct files %d; file-group changes %d (grouped iff equal to distinct files); bad column counts %d; zero-dur %d; neg-dur %d\n",
  $rows, scalar(keys %files), $changes, $badcols, $zero, $neg;
my ($voices, $siNotDense, $rankNotDense, $rankMix, $nameMix, $posMix, $overlap, $overlapVoices, $frameAgree, $tw, $cw, $posTopOk, $posBotOk, $posBad) = (0)x14;
my %nv; my %nameCount; my %fileRankVoice;
for my $file (sort keys %V) {
  my @sis = sort { $a <=> $b } keys %{$V{$file}};
  my $n = @sis; $voices += $n; $nv{$n}++;
  my $dense = 1; for my $i (0..$n-1) { $dense = 0 if $sis[$i] != $i; } $siNotDense++ unless $dense;
  my %ranks; my $agree = 1;
  for my $si (@sis) {
    my $vv = $V{$file}{$si};
    $ranks{$vv->{rank}}++;
    $rankMix++ if $vv->{rankMix}; $nameMix++ if $vv->{nameMix}; $posMix++ if $vv->{posMix};
    $agree = 0 if $vv->{rank} != $si;
    $nameCount{$vv->{name}}++;
    # overlaps within the voice
    my @ns = sort { $a->[0] <=> $b->[0] || $a->[1] <=> $b->[1] } @{$vv->{notes}};
    my $ov = 0; my $end = -1;
    for my $nt (@ns) { $ov++ if $nt->[0] < $end; $end = $nt->[1] if $nt->[1] > $end; }
    $overlap += $ov; $overlapVoices++ if $ov;
    # position by score index
    my $expect = $si == 0 ? 'outer-top' : $si == $n-1 ? 'outer-bottom' : 'internal';
    if ($vv->{pos} eq $expect) { } else { $posBad++; }
  }
  my $rdense = 1; for my $i (0..$n-1) { $rdense = 0 unless $ranks{$i}; } $rankNotDense++ unless $rdense;
  $frameAgree += $agree;
  # does ranking by my mean pitch reproduce Rank? (time-weighted and count-weighted)
  my @byTW = sort { $V{$file}{$b}{sumPT}/$V{$file}{$b}{ticks} <=> $V{$file}{$a}{sumPT}/$V{$file}{$a}{ticks} } @sis;
  my @byCW = sort { $V{$file}{$b}{sumP}/$V{$file}{$b}{cnt} <=> $V{$file}{$a}{sumP}/$V{$file}{$a}{cnt} } @sis;
  my ($okT, $okC) = (1,1);
  for my $r (0..$n-1) { $okT = 0 if $V{$file}{$byTW[$r]}{rank} != $r; $okC = 0 if $V{$file}{$byCW[$r]}{rank} != $r; }
  $tw += $okT; $cw += $okC;
}
printf "voices (File+ScoreIndex) %d (doc says 6,309); files with ScoreIndex not dense 0..n-1: %d; files with Rank not dense: %d\n", $voices, $siNotDense, $rankNotDense;
printf "voices whose Rank/Voice/Position vary across rows: %d / %d / %d\n", $rankMix, $nameMix, $posMix;
printf "overlapping note pairs within one voice: %d (in %d voices)\n", $overlap, $overlapVoices;
printf "Position column != position implied by ScoreIndex (0=top, n-1=bottom): %d voices\n", $posBad;
printf "FRAME CHECK: files where Rank == ScoreIndex for every voice: %d of %d (doc: 816 of 1,319)\n", $frameAgree, scalar(keys %V);
printf "files where ranking by time-weighted mean pitch reproduces Rank: %d; by count-weighted mean: %d\n", $tw, $cw;
print "voice-count distribution: ", join(', ', map { "$_ voices: $nv{$_}" } sort { $a <=> $b } keys %nv), "\n";
print "distinct voice names: ", scalar(keys %nameCount), "\n";
for my $nm (sort { $nameCount{$b} <=> $nameCount{$a} } keys %nameCount) { printf "   %-24s %6d\n", $nm, $nameCount{$nm}; }
