#!/usr/bin/perl
# rhythm.pl -- recompute section 5 from notes.csv: duration mix, metric stratification, tactus and
# sub-tactus syncope by voice position, duration successions, mean duration by movement decile;
# plus the phrase-gap counts of section 4.0.1.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/dissonance-rhythm-sonority";
sub header { my ($fh) = @_; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %i; $i{$h[$_]} = $_ for 0..$#h; return %i; }
sub pct { my ($a, $b) = @_; return $b ? sprintf("%.2f%%", 100*$a/$b) : 'n/a'; }
sub sum { my $s = 0; $s += $_ for @_; $s }
my %bar; open my $B, '<', "$OUT/bars.tsv" or die; <$B>;
while (<$B>) { chomp; my ($f, $m, $s, $len) = split /\t/; $bar{$f}{$m} = [$s, $len]; } close $B;
sub beatClass { my ($f, $m, $t) = @_; my $b = $bar{$f}{$m} or return '?nobar'; my ($s, $len) = @$b; my $q = ($t - $s) / 192;
    return '?outside' if $q < 0 || $q >= $len/192; return 'off' if abs($q - int($q + 0.5)) > 1e-6; $q = int($q + 0.5);
    return 'off' if $q % 2; my $minims = $len / 384; if ($minims == 3) { return $q == 0 ? 'strong' : 'weak'; } return ($q % 4 == 0) ? 'strong' : 'weak'; }
sub nextStrong { my ($f, $m, $t) = @_; my ($s, $len) = @{$bar{$f}{$m}}; my $q = int(($t - $s) / 192 + 0.5); return $s + $len if $len / 384 == 3; return $s + (int($q / 4) + 1) * 768; }

my ($N, $T, %durN, %durT, %posN, %fusa, %semi, %minim, %long, %syncStrict, %syncLoose, %subSync, %decN, %decT, %dec2N, %dec2T, %succAll, %succPh, %succCont, $nAll, $nPh, $nCont, %phr, $phrIdx, %bcAll, $beatMismatch);
my %perMovDec; # decile -> [sum of per-movement means, count]
sub process {
    my ($file, $rows) = @_;
    my ($min, $max); for (@$rows) { $min = $_->[1] if !defined $min || $_->[1] < $min; my $e = $_->[1] + $_->[2]; $max = $e if !defined $max || $e > $max; }
    my (%mdN, %mdT);
    for my $r (@$rows) { my ($rank, $on, $dur, $pos, $ph, $meas, $beat) = @$r;
        my $bc = beatClass($file, $meas, $on); $bcAll{$bc}++; my $myBeat = ($on - $bar{$file}{$meas}[0]) / 192 + 1; $beatMismatch++ if abs($myBeat - $beat) > 0.02;
        $N++; $T += $dur; $durN{$dur}++; $durT{$dur} += $dur; $posN{$pos}++;
        if ($dur == 96) { $fusa{$bc}++ } elsif ($dur == 192) { $semi{$bc}++ } elsif ($dur == 384) { $minim{$bc}++ } elsif ($dur >= 576) { $long{$bc}++ }
        if ($bc eq 'weak') { my $ns = nextStrong($file, $meas, $on); $syncStrict{$pos}++ if $on + $dur > $ns; $syncLoose{$pos}++ if $on + $dur >= $ns; }
        if ($bc eq 'off' && $dur >= 192) { $subSync{$pos}++ }
        my $d = int(10 * ($on - $min) / ($max - $min)); $d = 9 if $d > 9; $decN{$d}++; $decT{$d} += $dur; $mdN{$d}++; $mdT{$d} += $dur;
        my $d2 = int(10 * $on / $max); $d2 = 9 if $d2 > 9; $dec2N{$d2}++; $dec2T{$d2} += $dur; }
    for my $d (keys %mdN) { $perMovDec{$d}[0] += $mdT{$d} / $mdN{$d} / 192; $perMovDec{$d}[1]++; }
    my @s = sort { $a->[0] <=> $b->[0] || $a->[1] <=> $b->[1] } @$rows;
    my %voiceSeen;
    for my $i (0..$#s) { my $a = $s[$i]; unless ($voiceSeen{$a->[0]}++) { $phr{$_}++ for (96, 192, 384); $phrIdx++ } # first phrase of each voice
        next if $i == $#s || $s[$i+1][0] != $a->[0]; my $b = $s[$i+1];
        my $gap = $b->[1] - ($a->[1] + $a->[2]); for my $thr (96, 192, 384) { $phr{$thr}++ if $gap >= $thr }
        $phrIdx++ if $b->[4] != $a->[4];
        my $key = ($a->[2]/192) . 'q>' . ($b->[2]/192) . 'q'; $succAll{$key}++; $nAll++;
        if ($b->[4] == $a->[4]) { $succPh{$key}++; $nPh++ } if ($gap == 0) { $succCont{$key}++; $nCont++ } }
}
open my $F, '<', "$R/notes.csv" or die; my %i = header($F); my ($cur, @rows);
while (my $l = <$F>) { $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; my $file = $f[$i{File}];
    if (defined $cur && $file ne $cur) { process($cur, \@rows); @rows = (); } $cur = $file;
    push @rows, [ @f[ $i{Rank}, $i{OnTick}, $i{DurTicks}, $i{Position}, $i{PhraseIndex}, $i{Measure}, $i{Beat} ] ]; }
process($cur, \@rows) if @rows; close $F;

printf "notes %d; total ticks %d; Beat mismatches vs bars.tsv: %d; metric class of onsets: %s\n", $N, $T, $beatMismatch // 0, join(', ', map { "$_ ".pct($bcAll{$_}, $N) } sort keys %bcAll);
print "\n== 5 duration table\n"; printf "  %6s q  notes %6d (%s)  time %s\n", $_/192, $durN{$_}, pct($durN{$_}, $N), pct($durT{$_}, $T) for sort { $durN{$b} <=> $durN{$a} } keys %durN;
printf "  16q+12q combined: notes %s, time %s\n", pct(($durN{3072}//0)+($durN{2304}//0), $N), pct(($durT{3072}//0)+($durT{2304}//0), $T);
my $listed = sum(map { $durN{$_}//0 } (384,768,192,576,1536,1152,96,3072,2304)); printf "  listed rows cover %s of notes; other values %d notes\n", pct($listed,$N), $N - $listed;
print "\n== 5 stratification\n";
for my $pair (['fusa 0.5q', \%fusa], ['semiminim 1q', \%semi], ['minim 2q', \%minim], ['>= 3q', \%long]) { my ($nm, $h) = @$pair; my $t = sum(values %$h); my $on = ($h->{strong}//0) + ($h->{weak}//0);
    printf "  %-13s n=%6d strong %s weak %s off %s | on tactus %s; strong share of on-tactus %s\n", $nm, $t, pct($h->{strong}//0,$t), pct($h->{weak}//0,$t), pct($h->{off}//0,$t), pct($on,$t), pct($h->{strong}//0,$on); }
print "\n== 5 syncope per 100 notes by position\n";
for my $p (qw(outer-top internal outer-bottom)) { printf "  %-13s notes %6d  tactus syncope strict %.2f  loose %.2f  sub-tactus %.2f\n", $p, $posN{$p}, 100*($syncStrict{$p}//0)/$posN{$p}, 100*($syncLoose{$p}//0)/$posN{$p}, 100*($subSync{$p}//0)/$posN{$p}; }
print "\n== 5 successions (share of consecutive same-voice pairs)\n";
for my $set (['all pairs', \%succAll, $nAll], ['within phrase', \%succPh, $nPh], ['contiguous (gap 0)', \%succCont, $nCont]) { my ($nm, $h, $t) = @$set;
    print "  $nm n=$t: ", join(', ', map { "$_ ".pct($h->{$_}, $t) } grep { defined $h->{$_} } ('2q>2q','1q>1q','2q>4q','4q>2q','4q>4q','3q>1q','1q>2q','4q>8q','2q>1q','1q>3q')), "\n";
    my @top = (sort { $h->{$b} <=> $h->{$a} } keys %$h)[0..9]; print "    top ten: ", join(', ', map { "$_ ".pct($h->{$_}, $t) } @top), "\n"; }
print "\n== 5 mean duration (quarters) by movement decile\n";
print "  pooled, decile of (onset - first onset)/span : ", join(' ', map { sprintf("%.2f", $decT{$_}/$decN{$_}/192) } 0..9), "\n";
print "  pooled, decile of onset/movement end        : ", join(' ', map { sprintf("%.2f", $dec2T{$_}/$dec2N{$_}/192) } 0..9), "\n";
print "  mean of per-movement decile means           : ", join(' ', map { sprintf("%.2f", $perMovDec{$_}[0]/$perMovDec{$_}[1]) } 0..9), "\n";
print "\n== 4.0.1 phrase counts by gap threshold: ", join(', ', map { "$_ ticks: $phr{$_}" } (96,192,384)), "; by PhraseIndex column: $phrIdx\n";
