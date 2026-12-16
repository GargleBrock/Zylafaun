#!/usr/bin/perl
# Round-2 verifier `tension`: variant tests —
#  Finding 5: exact cumulative gap counts around p90, under three gap populations
#  Finding 15: decile bucketing variants (ceil boundary, without the motet)
#  Finding 12: excursion rate without the motet
#  Finding 6: which files hold eight-voice slices
#  Finding 3: other-struck / escape events in the motet; evaded kernels in the motet (from 07)
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my $MOTET = 'Sicut_cervus';
open(my $fh, '<', $dir.'tension_slices.csv') or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
my ($ticks, $ticksNM) = (0, 0);
my ($pf, $pe) = ('', -1);
# three gap populations for the flat ceiling:
#  P1 contiguity-aware (silence breaks an excursion; gaps across silence are counted)
#  P2 contiguity-aware, gaps that span a silence excluded
#  P3 row-order only (silence ignored: consecutive rows above 11.5 form one excursion even across silence)
my (@g1, @g2, @g3); my ($n1, $n3, $n1NM) = (0,0,0);
my ($in1, $end1, $last1, $sil1) = (0, 0, undef, 0);
my ($in3, $end3, $last3) = (0, 0, undef);
my (%files8, %files7);
my (@decT, @decTT, @decTri, @decTnm, @decTTnm, @decTrinm, @cT, @cTT, @cTri);
while (my $l = <$fh>) {
    $l =~ s/\r?\n$//; next unless length $l;
    my @a = split /,/, $l, -1;
    my ($file, $s, $d, $t, $cls, $mp, $v) = @a[$ix{File}, $ix{Start}, $ix{DurTicks}, $ix{Tension}, $ix{Class}, $ix{MovementPos}, $ix{Voices}];
    my $isM = $file =~ /$MOTET/;
    $ticks += $d; $ticksNM += $d unless $isM;
    $files8{$file}++ if $v == 8; $files7{$file}++ if $v == 7;
    my $above = $t > 11.5 + 1e-9;
    my $newfile = $file ne $pf; my $contig = !$newfile && $s == $pe;
    # P1/P2
    if ($newfile) { $in1 = 0; $last1 = undef; $sil1 = 0; }
    elsif (!$contig) { if ($in1) { $in1 = 0; $last1 = $end1; } $sil1 = 1; }
    if ($above) { if (!$in1) { $in1 = 1; $n1++; $n1NM++ unless $isM; if (defined $last1) { push @g1, ($s-$last1)/192; push @g2, ($s-$last1)/192 unless $sil1; } $sil1 = 0; } $end1 = $s+$d; }
    else { if ($in1) { $in1 = 0; $last1 = $end1; $sil1 = 0; } }
    # P3
    if ($newfile) { $in3 = 0; $last3 = undef; }
    if ($above) { if (!$in3) { $in3 = 1; $n3++; push @g3, ($s-$last3)/192 if defined $last3; } $end3 = $s+$d; }
    else { if ($in3) { $in3 = 0; $last3 = $end3; } }
    # deciles
    my $dec = int($mp*10); $dec = 9 if $dec > 9;
    my $decC = $mp*10 == int($mp*10) ? int($mp*10) - 1 : int($mp*10); $decC = 0 if $decC < 0; $decC = 9 if $decC > 9; # boundary slices go to the lower decile
    $decT[$dec] += $d; $decTT[$dec] += $d*$t; $decTri[$dec] += $d if $cls eq 'T';
    $cT[$decC] += $d; $cTT[$decC] += $d*$t; $cTri[$decC] += $d if $cls eq 'T';
    unless ($isM) { $decTnm[$dec] += $d; $decTTnm[$dec] += $d*$t; $decTrinm[$dec] += $d if $cls eq 'T'; }
    $pf = $file; $pe = $s+$d;
}
close $fh;
sub cumreport { my ($name, @g) = @_; @g = sort { $a <=> $b } @g; my $n = @g; my %c; $c{$_}++ for @g; my $cum = 0; my $out = '';
    for my $x (sort { $a <=> $b } keys %c) { $cum += $c{$x}; $out .= sprintf("%.3g:%d(%.5f) ", $x, $cum, $cum/$n) if $x >= 12 && $x <= 13; }
    my $rank = int(0.9*$n + 0.999999); my $floorRank = int(0.9*$n);
    printf "%s: n=%d, 0.9n=%.1f; cumulative counts 12..13 q: %s; value at rank ceil(0.9n)=%d: %.3g; at rank floor(0.9n)=%d: %.3g; at rank floor(0.9n)+1: %.3g\n", $name, $n, 0.9*$n, $out, $rank, $g[$rank-1], $floorRank, $g[$floorRank-1], $g[$floorRank]; }
print "Finding 5:\n";
cumreport('P1 contiguity-aware, all gaps', @g1);
cumreport('P2 contiguity-aware, gaps across silence excluded', @g2);
cumreport('P3 silence ignored (row order)', @g3);
printf "Finding 12: excursions %d (P1) / %d (P3); per 100 minims %.3f / %.3f; without the motet %d excursions over %.1f minims = %.3f\n", $n1, $n3, 100*$n1/($ticks/384), 100*$n3/($ticks/384), $n1NM, $ticksNM/384, 100*$n1NM/($ticksNM/384);
print "Finding 15 (floor bucket, all):        triad ", join(' ', map { sprintf "%.2f", 100*$decTri[$_]/$decT[$_] } 0..9), "\n";
print "Finding 15 (boundary to lower decile): mean ", join(' ', map { sprintf "%.2f", $cTT[$_]/$cT[$_] } 0..9), " | triad ", join(' ', map { sprintf "%.2f", 100*$cTri[$_]/$cT[$_] } 0..9), "\n";
print "Finding 15 (floor bucket, no motet):   mean ", join(' ', map { sprintf "%.2f", $decTTnm[$_]/$decTnm[$_] } 0..9), " | triad ", join(' ', map { sprintf "%.2f", 100*$decTrinm[$_]/$decTnm[$_] } 0..9), "\n";
printf "Finding 6: files with eight-voice slices: %d; with seven-voice slices: %d\n", scalar keys %files8, scalar keys %files7;
# Finding 3: motet events
open($fh, '<', $dir.'dissonance_events.csv') or die $!;
$hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//; @cols = split /,/, $hdr; %ix = (); $ix{$cols[$_]} = $_ for 0..$#cols;
my %mk;
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next unless length $l; my @a = split /,/, $l, -1; $mk{$a[$ix{Kind}]}++ if $a[$ix{File}] =~ /$MOTET/; }
close $fh;
print "Finding 3: dissonance events in the motet by kind: ", join(', ', map { "$_=$mk{$_}" } sort keys %mk), "\n";
