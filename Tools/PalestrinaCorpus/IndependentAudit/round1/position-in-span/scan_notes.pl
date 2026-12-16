#!/usr/bin/perl
# scan_notes.pl - first pass over notes.csv: per-file summary (note count, voices,
# first onset, end tick, inferred ticks per bar), Beat format, sortedness, Position values,
# adjacent-pair counts (same voice) and same-pitch exactly-contiguous pairs.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $out = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/position-in-span";
open(my $fh, '<', "$res/notes.csv") or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
print "columns: @cols\n";
my (%n, %voices, %first, %end, %barlen, %pos);
my %beatfrac; my $unsorted = 0; my ($pf, $pv, $pt) = ('', '', -1);
my ($pairs, $samecontig) = (0, 0); my ($ppitch, $pend);
my %dur; my $total = 0;
while (my $l = <$fh>) {
  $l =~ s/\r?\n//; my @f = split /,/, $l, -1;
  my ($file, $voice, $rank, $position, $on, $dur, $pitch, $meas, $beat) =
    @f[$ix{File}, $ix{Voice}, $ix{Rank}, $ix{Position}, $ix{OnTick}, $ix{DurTicks}, $ix{Pitch}, $ix{Measure}, $ix{Beat}];
  $total++;
  $n{$file}++; $voices{$file}{$voice} = 1; $pos{$position}++; $dur{$dur}++;
  $first{$file} = $on if !defined $first{$file} || $on < $first{$file};
  my $e = $on + $dur; $end{$file} = $e if !defined $end{$file} || $e > $end{$file};
  $beatfrac{ $beat == int($beat) ? 'int' : 'frac' }++;
  # bar start tick for this measure
  my $bs = $on - ($beat - 1) * 192;
  $barlen{$file}{$meas} = $bs if !defined $barlen{$file}{$meas};
  if ($file eq $pf && $voice eq $pv) {
    $unsorted++ if $on < $pt;
    $pairs++;
    $samecontig++ if $pitch == $ppitch && $on == $pend;
  }
  ($pf, $pv, $pt, $ppitch, $pend) = ($file, $voice, $on, $pitch, $e);
}
close $fh;
print "total notes $total; files ", scalar(keys %n), "\n";
print "beat int/frac: ", join(' ', map {"$_=$beatfrac{$_}"} sort keys %beatfrac), "\n";
print "unsorted within voice: $unsorted\n";
print "adjacent pairs (same file+voice, consecutive rows): $pairs; same-pitch exactly contiguous: $samecontig\n";
print "positions: ", join(' ', map {"$_=$pos{$_}"} sort keys %pos), "\n";
print "duration histogram (ticks=count), top 25:\n";
for (sort { $dur{$b} <=> $dur{$a} } keys %dur) { print "  $_ => $dur{$_}\n"; last if ++(my $c) > 24 }
my $k = 0; for (sort { $dur{$b} <=> $dur{$a} } keys %dur) { last if $k++ >= 25; }
# per-file: infer ticks per bar as the commonest difference between consecutive measure starts
open(my $o, '>', "$out/file_summary.csv") or die $!;
print $o "File,Notes,Voices,FirstOnset,EndTick,TicksPerBar,BarLenVariants\n";
my %tpbhist;
for my $file (sort keys %n) {
  my $ms = $barlen{$file}; my @m = sort { $a <=> $b } keys %$ms; my %d;
  for my $i (1..$#m) { my $dm = $m[$i] - $m[$i-1]; next if $dm <= 0; my $dt = ($ms->{$m[$i]} - $ms->{$m[$i-1]}) / $dm; $d{$dt}++ }
  my ($best) = sort { $d{$b} <=> $d{$a} } keys %d; $best //= 0;
  my $variants = scalar keys %d;
  $tpbhist{$best}++;
  printf $o "%s,%d,%d,%d,%d,%g,%d\n", $file, $n{$file}, scalar(keys %{$voices{$file}}), $first{$file}, $end{$file}, $best, $variants;
}
close $o;
print "ticks-per-bar histogram: ", join(' ', map {"$_=$tpbhist{$_}"} sort { $a <=> $b } keys %tpbhist), "\n";
