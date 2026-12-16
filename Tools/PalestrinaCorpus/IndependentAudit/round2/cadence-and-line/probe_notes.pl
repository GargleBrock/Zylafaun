#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`: shape probe of notes.csv (streamed).
# Reports: distinct Beat shapes, Position values, Name values, the per-movement
# bar length inferred from (Measure, Beat, OnTick), and the within-voice gap
# histogram for gaps in (0, 1536], kern and motet separately.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/notes.csv';
open my $in, '<', $f or die "$f: $!";
my $hdr = <$in>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %c; $c{$h[$_]} = $_ for 0..$#h;
my (%beatshape, %pos, %name, %gap, %files, %voices);
my (%lastend, %lastfile);       # per (File|Rank): end tick of previous note
my %barlen;                      # per file: histogram of inferred bar lengths
my %prevbar;                     # per file: previous (Measure => barstart)
my $n = 0; my $overlap = 0; my $zero = 0; my $frac = 0;
while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1; $n++;
  my ($file,$rank,$on,$dur,$pitch,$name,$meas,$beat,$pos) = @r[$c{File},$c{Rank},$c{OnTick},$c{DurTicks},$c{Pitch},$c{Name},$c{Measure},$c{Beat},$c{Position}];
  my $isM = ($file !~ /\.krn$/) ? 'motet' : 'kern';
  $files{$file}++; $voices{"$file|$rank"}++;
  $pos{$pos}++; $name{$name =~ s/-?\d+$//r}++;
  $beatshape{ $beat =~ /^\d+$/ ? 'int' : 'frac' }++;
  $zero++ if $dur == 0;
  my $k = "$file|$rank";
  if (exists $lastend{$k}) {
    my $g = $on - $lastend{$k};
    $overlap++ if $g < 0;
    $gap{"$isM|$g"}++ if $g > 0 && $g <= 1536;
    $gap{"$isM|>1536"}++ if $g > 1536;
  }
  $lastend{$k} = $on + $dur;
  # bar start inferred from Beat (1-based quarters; may be fractional)
  my $bs = $on - ($beat - 1) * 192;
  if (exists $prevbar{$file} && $prevbar{$file}[0] != $meas) {
    my ($pm,$pbs) = @{$prevbar{$file}};
    if ($meas == $pm + 1) { $barlen{$file}{$bs - $pbs}++ }
  }
  $prevbar{$file} = [$meas, $bs] if !exists $prevbar{$file} || $meas > $prevbar{$file}[0] || ($meas == $prevbar{$file}[0] && $bs < $prevbar{$file}[1]);
}
close $in;
print "rows $n, files ", scalar(keys %files), ", voices ", scalar(keys %voices), ", overlaps $overlap, zero-length $zero\n";
print "Beat shapes: ", join(', ', map {"$_=$beatshape{$_}"} sort keys %beatshape), "\n";
print "Position: ", join(', ', map {"$_=$pos{$_}"} sort keys %pos), "\n";
print "Name letters: ", join(', ', map {"$_=$name{$_}"} sort keys %name), "\n";
print "\n== within-voice gaps 0 < gap <= 1536 (kern | motet)\n";
for (sort { my ($a1,$a2)=split /\|/,$a; my ($b1,$b2)=split /\|/,$b; $a1 cmp $b1 || ($a2 eq '>1536' ? 1 : $b2 eq '>1536' ? -1 : $a2 <=> $b2) } keys %gap) { printf "%8d  %s\n", $gap{$_}, $_ }
print "\n== dominant bar length per movement (count of movements)\n";
my %dom;
for my $f (keys %barlen) { my ($best) = sort { $barlen{$f}{$b} <=> $barlen{$f}{$a} } keys %{$barlen{$f}}; $dom{$best}++ }
printf "%6d movements with dominant bar length %s\n", $dom{$_}, $_ for sort { $a <=> $b } keys %dom;
