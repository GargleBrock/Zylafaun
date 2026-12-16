#!/usr/bin/perl
# explore.pl -- layout checks on notes.csv before the main recomputation.
# Reports: row grouping/order by voice, duration vocabulary, per-file bar length,
# Measure minimum, Beat vocabulary, Position vocabulary.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
open my $fh, '<', "$dir/notes.csv" or die "notes.csv: $!";
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
print "columns: @cols\n";
my ($prevKey, $prevTick) = ('', -1);
my ($groups, $regroups, $tickBreaks, $n) = (0,0,0,0);
my (%seenKey, %dur, %pos, %beat, %files, %minMeasure, %barCand, %voicesPerFile, %rankPos);
while (my $line = <$fh>) {
  chomp $line; $line =~ s/\r$//; my @f = split /,/, $line; $n++;
  my ($file,$voice,$rank,$on,$d,$m,$b,$p) = @f[$ix{File},$ix{Voice},$ix{Rank},$ix{OnTick},$ix{DurTicks},$ix{Measure},$ix{Beat},$ix{Position}];
  my $key = "$file\t$voice\t$rank";
  if ($key ne $prevKey) { $groups++; $regroups++ if $seenKey{$key}++; $prevTick = -1; $prevKey = $key; }
  else { $tickBreaks++ if $on < $prevTick; }
  $prevTick = $on;
  $dur{$d}++; $pos{$p}++; $beat{$b}++; $files{$file}++;
  $minMeasure{$file} = $m if !defined $minMeasure{$file} || $m < $minMeasure{$file};
  if ($m >= 2) { my $bt = ($on - ($b-1)*192)/($m-1); $barCand{$file}{$bt}++; }
  $voicesPerFile{$file}{"$voice\t$rank"} = 1;
  $rankPos{$file}{$rank} = $p;
}
close $fh;
print "rows=$n groups(voice blocks)=$groups regrouped(voice seen in 2+ blocks)=$regroups tick-order-breaks=$tickBreaks\n";
print "files=", scalar(keys %files), " voices=", eval { my $s=0; $s += scalar(keys %{$voicesPerFile{$_}}) for keys %voicesPerFile; $s }, "\n";
print "\nDurTicks histogram (ticks:count):\n";
for my $d (sort { $a <=> $b } keys %dur) { printf "  %6d (%.4gq): %d\n", $d, $d/192, $dur{$d}; }
print "\nPosition: "; print join(", ", map { "$_=$pos{$_}" } sort keys %pos), "\n";
print "\nBeat values (first 40 by count):\n";
my @bk = sort { $beat{$b} <=> $beat{$a} } keys %beat;
for my $b (@bk[0..($#bk < 39 ? $#bk : 39)]) { print "  $b: $beat{$b}\n"; }
print "distinct Beat values: ", scalar(@bk), "\n";
my %mm; $mm{$minMeasure{$_}}++ for keys %minMeasure;
print "\nmin Measure per file: ", join(", ", map { "$_=$mm{$_}" } sort { $a <=> $b } keys %mm), "\n";
my (%barLen, $inconsistent);
for my $f (keys %barCand) {
  my @c = sort { $barCand{$f}{$b} <=> $barCand{$f}{$a} } keys %{$barCand{$f}};
  $barLen{$c[0]}++;
  if (@c > 1) { $inconsistent++; if ($inconsistent <= 8) { print "  inconsistent bar length in $f: ", join(" ", map { "$_ x$barCand{$f}{$_}" } @c[0..($#c<4?$#c:4)]), "\n"; } }
}
print "\nbar length (ticks) by file count: ", join(", ", map { "$_=$barLen{$_}" } sort { $a <=> $b } keys %barLen), "\n";
print "files with more than one candidate bar length: ", ($inconsistent||0), "\n";
# which files are not 1536
for my $f (sort keys %barCand) { my @c = sort { $barCand{$f}{$b} <=> $barCand{$f}{$a} } keys %{$barCand{$f}}; print "  non-4/2: $f -> $c[0]\n" if $c[0] != 1536 && $barLen{$c[0]} <= 3; }
