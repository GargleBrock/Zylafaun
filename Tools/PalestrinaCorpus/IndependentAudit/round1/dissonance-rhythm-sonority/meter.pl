#!/usr/bin/perl
# meter.pl -- derive each bar's start tick and length from notes.csv (OnTick, Measure, Beat),
# so metric classes can be computed independently of the analyzer.  Writes bars.tsv.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/dissonance-rhythm-sonority";
open my $N, '<', "$R/notes.csv" or die; my $h = <$N>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %i; $i{$h[$_]} = $_ for 0..$#h;
my (%seen, $cur, %bar); my $noncontig = 0; my $rows = 0;
my (%fileMaxTick);
my %barStartVotes;   # file -> measure -> {start => votes}
while (my $l = <$N>) {
    $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; $rows++;
    my ($file, $on, $dur, $meas, $beat) = @f[ $i{File}, $i{OnTick}, $i{DurTicks}, $i{Measure}, $i{Beat} ];
    if (!defined $cur || $file ne $cur) { $noncontig++ if $seen{$file}++; $cur = $file; }
    my $end = $on + $dur; $fileMaxTick{$file} = $end if !defined $fileMaxTick{$file} || $end > $fileMaxTick{$file};
    next if $beat != int($beat);           # only integer beats vote for the bar start
    my $start = $on - ($beat - 1) * 192;
    $barStartVotes{$file}{$meas}{$start}++;
}
close $N;
print "rows $rows; files ", scalar(keys %seen), "; non-contiguous file groups: $noncontig\n";
open my $B, '>', "$OUT/bars.tsv" or die; print $B "File\tMeasure\tBarStart\tBarLen\n";
my (%lenHist, %fileLens, $conflicts); $conflicts = 0; my %dominant;
for my $file (sort keys %barStartVotes) {
    my $m = $barStartVotes{$file};
    my @meas = sort { $a <=> $b } keys %$m;
    my %start;
    for my $k (@meas) { my ($best) = sort { $m->{$k}{$b} <=> $m->{$k}{$a} } keys %{$m->{$k}}; $start{$k} = $best; $conflicts++ if keys %{$m->{$k}} > 1; }
    my %len; my %lh;
    for my $j (0..$#meas-1) { my ($a, $b) = ($meas[$j], $meas[$j+1]); my $d = ($start{$b} - $start{$a}) / ($b - $a); $len{$a} = $d; $lh{$d}++ if $j > 0; }
    my ($dom) = sort { $lh{$b} <=> $lh{$a} } keys %lh; $dom //= $len{$meas[0]} // 1536;
    $len{$meas[-1]} = $dom;   # last bar: assume dominant length
    for my $k (@meas) { print $B join("\t", $file, $k, $start{$k}, $len{$k}), "\n"; $lenHist{$len{$k}}++; }
    $fileLens{$file} = join '|', sort { $a <=> $b } keys %lh; $dominant{$dom}++;
}
close $B;
print "bars with conflicting start votes: $conflicts\n";
print "bar length histogram (ticks => bars):\n"; printf "  %6d  %d\n", $_, $lenHist{$_} for sort { $lenHist{$b} <=> $lenHist{$a} } keys %lenHist;
print "dominant bar length per file:\n"; printf "  %6d  %d files\n", $_, $dominant{$_} for sort { $dominant{$b} <=> $dominant{$a} } keys %dominant;
my %mix; $mix{$fileLens{$_}}++ for keys %fileLens;
print "interior bar-length sets per file:\n"; printf "  %-30s %d files\n", $_, $mix{$_} for sort { $mix{$b} <=> $mix{$a} } keys %mix;
