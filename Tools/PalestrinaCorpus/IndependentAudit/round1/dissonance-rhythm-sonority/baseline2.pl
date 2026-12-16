#!/usr/bin/perl
# baseline2.pl -- quarter-grid reading of the section 14.5 cadence-proximity baseline: the share of quarter
# positions of movement time (all quarters, and sounding quarters only) lying within +-w ticks of a resolved
# suspension-cadence arrival, for several w.  Arrivals from cadences.csv, time grid from slices.csv.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub header { my ($fh) = @_; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %i; $i{$h[$_]} = $_ for 0..$#h; return %i; }
sub split_csv { my ($line) = @_; my @f; my $cur = ''; my $q = 0;
    for my $ch (split //, $line) { if ($q) { if ($ch eq '"') { $q = 0 } else { $cur .= $ch } } else { if ($ch eq '"') { $q = 1 } elsif ($ch eq ',') { push @f, $cur; $cur = '' } else { $cur .= $ch } } }
    push @f, $cur; return @f; }
my %arr;
open my $C, '<', "$R/cadences.csv" or die; my $ch = <$C>; $ch =~ s/^\xEF\xBB\xBF//; $ch =~ s/\r?\n$//; my @chh = split_csv($ch); my %ci; $ci{$chh[$_]} = $_ for 0..$#chh;
while (my $l = <$C>) { $l =~ s/\r?\n$//; my @f = split_csv($l); my ($file, $tick, $susp, $ev) = @f[ $ci{File}, $ci{Tick}, $ci{Susp}, $ci{Evaded} ];
    push @{$arr{$file}}, $tick if $susp ne 'None' && $ev eq 'False'; }
close $C;
my @wins = (192, 384, 576, 768, 960, 1152);
my (%totAll, %totSnd, %hitAll, %hitSnd, %hitAllOv, %hitSndOv);
open my $S, '<', "$R/slices.csv" or die; my %si = header($S); my ($cur, @rows);
sub process { my ($file, $rows) = @_; my $a = $arr{$file} || [];
    my ($min, $max); my %snd;
    for (@$rows) { my ($s, $d) = @$_; $min = $s if !defined $min || $s < $min; my $e = $s + $d; $max = $e if !defined $max || $e > $max;
        for (my $q = int($s / 192); $q * 192 < $e; $q++) { $snd{$q} = 1 } }
    my $q0 = int($min / 192); my $q1 = int(($max - 1) / 192);
    for my $q ($q0..$q1) { my $t = $q * 192; my $isS = $snd{$q} ? 1 : 0; $totAll{$_}++ for @wins; if ($isS) { $totSnd{$_}++ for @wins }
        for my $w (@wins) { my ($hit, $hitOv) = (0, 0);
            for my $x (@$a) { if (abs($x - $t) <= $w) { $hit = 1 } if ($x - $w < $t + 192 && $x + $w > $t) { $hitOv = 1 } last if $hit && $hitOv; }
            if ($hit) { $hitAll{$w}++; $hitSnd{$w}++ if $isS } if ($hitOv) { $hitAllOv{$w}++; $hitSndOv{$w}++ if $isS } } } }
while (my $l = <$S>) { $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; my $file = $f[$si{File}];
    if (defined $cur && $file ne $cur) { process($cur, \@rows); @rows = (); } $cur = $file; push @rows, [ @f[ $si{StartTick}, $si{DurTicks} ] ]; }
process($cur, \@rows) if @rows; close $S;
for my $w (@wins) { printf "window +-%4d ticks (%.1f q): quarter positions within window: all-time %.2f%% (of %d), sounding-only %.2f%% (of %d); quarter-interval overlaps window: all-time %.2f%%, sounding-only %.2f%%\n",
    $w, $w/192, 100*($hitAll{$w}//0)/$totAll{$w}, $totAll{$w}, 100*($hitSnd{$w}//0)/$totSnd{$w}, $totSnd{$w}, 100*($hitAllOv{$w}//0)/$totAll{$w}, 100*($hitSndOv{$w}//0)/$totSnd{$w}; }
