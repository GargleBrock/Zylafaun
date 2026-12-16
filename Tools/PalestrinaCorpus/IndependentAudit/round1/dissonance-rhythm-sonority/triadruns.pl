#!/usr/bin/perl
# triadruns.pl -- the section 4.0.1 block figures from triad_runs.csv (strict block share at the breve and
# the semibreve, median block length, blocks near a cadence) and the chord-change total.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub header { my ($fh) = @_; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %i; $i{$h[$_]} = $_ for 0..$#h; return %i; }
sub pct { my ($a, $b) = @_; return $b ? sprintf("%.2f%%", 100*$a/$b) : 'n/a'; }
sub median { my @s = sort { $a <=> $b } @_; return @s % 2 ? $s[$#s/2] : ($s[@s/2-1] + $s[@s/2]) / 2; }
my $all = 0; open my $S, '<', "$R/slices.csv" or die; my %si = header($S); while (<$S>) { my @f = split /,/, $_, -1; $all += $f[$si{DurTicks}]; } close $S;
my $allQ = $all / 192;
open my $T, '<', "$R/triad_runs.csv" or die; my %i = header($T);
my ($n, $blocks, $blockQ, $semiQ, $semiN, $changes, $blockNear, $blockFollowX, $isBlockMismatch, %blockFollow, %blockPre) = (0,0,0,0,0,0,0,0,0); my $semiNear = 0;
my (@blockDur, @semiDur); my (%files, %blockFiles);
while (my $l = <$T>) { $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; $n++; my ($file, $q, $isB, $near, $fol, $pre, $chg) = @f[ $i{File}, $i{DurQuarters}, $i{IsBlock}, $i{NearCadence}, $i{FollowClass}, $i{PrecedeClass}, $i{ChordChanges} ];
    $files{$file}++; $changes += $chg;
    $isBlockMismatch++ if ($isB eq 'True') != ($q >= 8);
    if ($isB eq 'True') { $blocks++; $blockQ += $q; push @blockDur, $q; $blockNear++ if $near eq 'True'; $blockFollow{$fol}++; $blockPre{$pre}++; $blockFiles{$file}++; }
    if ($q >= 4) { $semiN++; $semiQ += $q; push @semiDur, $q; $semiNear++ if $near eq 'True'; } }
printf "semibreve runs NearCadence %d (%s)\n", $semiNear, pct($semiNear, $semiN);
close $T;
printf "triad runs %d in %d files; sum ChordChanges %d\n", $n, scalar keys %files, $changes;
printf "IsBlock != (DurQuarters >= 8) in %d runs\n", $isBlockMismatch;
printf "strict blocks (IsBlock) %d, %.1f quarters = %s of sounding time (%.1f q); median block %.1f q; blocks per movement %.2f (over %d movements with a block, %.2f over 1319)\n", $blocks, $blockQ, pct($blockQ, $allQ), $allQ, median(@blockDur), $blocks / (scalar keys %blockFiles), scalar keys %blockFiles, $blocks / 1319;
printf "semibreve runs (>= 4q) %d, %.1f quarters = %s of sounding time; median %.1f q\n", $semiN, $semiQ, pct($semiQ, $allQ), median(@semiDur);
printf "blocks NearCadence %d (%s)\n", $blockNear, pct($blockNear, $blocks);
print "blocks by FollowClass: ", join(', ', map { "$_ $blockFollow{$_} (".pct($blockFollow{$_}, $blocks).")" } sort keys %blockFollow), "\n";
