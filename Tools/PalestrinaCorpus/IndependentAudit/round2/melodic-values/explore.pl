#!/usr/bin/perl
# round-2 verifier `melodic-values`: layout pass over notes.csv
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/notes.csv';
open my $fh, '<', $f or die $!;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr;
my @h = split /,/, $hdr; my %c; $c{$h[$_]} = $_ for 0..$#h;
print "columns: @h\n";
my ($n, %files, %pos, %dur, %mdur, $mn, %voicekey, $unsorted, %lastTick, %beatmax, %beatvals);
my %motetBeat; my $motetMaxTick = 0; my %motetMeasLen;
while (<$fh>) {
    chomp; my @r = split /,/;
    $n++;
    my ($file,$voice,$rank,$position,$on,$dur,$pitch,$name,$meas,$beat,$ph,$si) = @r;
    $files{$file}++;
    $pos{$position}++;
    $dur{$dur}++;
    my $k = "$file|$voice|$rank";
    $voicekey{$k}++;
    if (exists $lastTick{$k} && $on < $lastTick{$k}) { $unsorted++ }
    $lastTick{$k} = $on;
    $beatvals{$beat}++;
    $beatmax{$file} = $beat if !defined $beatmax{$file} || $beat > $beatmax{$file};
    if ($file !~ /\.krn$/) {
        $mn++; $mdur{$dur}++; $motetBeat{$beat}++;
        $motetMaxTick = $on+$dur if $on+$dur > $motetMaxTick;
    }
}
print "rows: $n  files: ".scalar(keys %files)."  voices(File|Voice|Rank): ".scalar(keys %voicekey)."\n";
print "rows out of tick order within a voice: ".($unsorted//0)."\n";
print "positions: ".join(', ', map {"$_=$pos{$_}"} sort keys %pos)."\n";
print "duration vocabulary (ticks=count), all:\n";
print join("\n", map {"  $_ = $dur{$_}"} sort {$a<=>$b} keys %dur), "\n";
print "motet rows: $mn ; motet durations:\n";
print join("\n", map {"  $_ = $mdur{$_}"} sort {$a<=>$b} keys %mdur), "\n";
print "motet beats: ".join(', ', map {"$_=$motetBeat{$_}"} sort {$a<=>$b} keys %motetBeat)."\n";
print "motet max end tick: $motetMaxTick\n";
my %bm; $bm{$beatmax{$_}}++ for keys %beatmax;
print "files by max Beat: ".join(', ', map {"$_=$bm{$_}"} sort {$a<=>$b} keys %bm)."\n";
print "beat values seen: ".join(' ', sort {$a<=>$b} keys %beatvals)."\n";
