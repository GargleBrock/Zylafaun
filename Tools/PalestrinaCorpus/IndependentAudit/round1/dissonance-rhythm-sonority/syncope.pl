#!/usr/bin/perl
# syncope.pl -- probe definitions of "tactus syncope" (section 5) against notes.csv, count the minims and
# longer notes that start off the tactus, and print the decile means to four decimals.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/dissonance-rhythm-sonority";
sub header { my ($fh) = @_; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %i; $i{$h[$_]} = $_ for 0..$#h; return %i; }
my %bar; open my $B, '<', "$OUT/bars.tsv" or die; <$B>; while (<$B>) { chomp; my ($f, $m, $s, $len) = split /\t/; $bar{$f}{$m} = [$s, $len]; } close $B;
sub beatClass { my ($f, $m, $t) = @_; my ($s, $len) = @{$bar{$f}{$m}}; my $q = ($t - $s) / 192; return 'off' if abs($q - int($q + 0.5)) > 1e-6; $q = int($q + 0.5);
    return 'off' if $q % 2; if ($len / 384 == 3) { return $q == 0 ? 'strong' : 'weak'; } return ($q % 4 == 0) ? 'strong' : 'weak'; }
sub nextStrong { my ($f, $m, $t) = @_; my ($s, $len) = @{$bar{$f}{$m}}; my $q = int(($t - $s) / 192 + 0.5); return $s + $len if $len / 384 == 3; return $s + (int($q / 4) + 1) * 768; }
my (%posN, %var, %offMinim, %offLong, %decN, %decT, %fileSpan);
my @vars = ('strict: end > next strong', 'covers: end >= next strong + minim', 'dur >= semibreve', 'dur >= dotted minim', 'strict and dur <= breve', 'strict, 4/2 barline only (q=6)', 'strict, dur == semibreve', 'strict, dur < semibreve', 'any onset not strong, end > next strong', 'weak onset, dur > minim (2q)', 'strict incl. 3/2 as duple');
open my $F, '<', "$R/notes.csv" or die; my %i = header($F); my ($cur, @rows);
sub process { my ($file, $rows) = @_; my ($min, $max); for (@$rows) { $min = $_->[1] if !defined $min || $_->[1] < $min; my $e = $_->[1] + $_->[2]; $max = $e if !defined $max || $e > $max; }
    for my $r (@$rows) { my ($rank, $on, $dur, $pos, $meas) = @$r; my $bc = beatClass($file, $meas, $on); my $end = $on + $dur; $posN{$pos}++;
        my ($bs, $len) = @{$bar{$file}{$meas}}; my $q = ($on - $bs) / 192;
        if ($dur == 384 && $bc eq 'off') { $offMinim{$file}++ } if ($dur >= 576 && $bc eq 'off') { $offLong{$file}++ }
        my $ns = nextStrong($file, $meas, $on);
        if ($bc eq 'weak') { $var{$vars[0]}{$pos}++ if $end > $ns; $var{$vars[1]}{$pos}++ if $end >= $ns + 384; $var{$vars[2]}{$pos}++ if $dur >= 768; $var{$vars[3]}{$pos}++ if $dur >= 576;
            $var{$vars[4]}{$pos}++ if $end > $ns && $dur <= 1536; $var{$vars[5]}{$pos}++ if $end > $ns && $len == 1536 && $q == 6; $var{$vars[6]}{$pos}++ if $end > $ns && $dur == 768; $var{$vars[7]}{$pos}++ if $end > $ns && $dur < 768; $var{$vars[9]}{$pos}++ if $dur > 384; }
        if ($bc ne 'strong') { $var{$vars[8]}{$pos}++ if $end > $ns }
        if ($bc eq 'weak' || ($len == 1152 && $q == 2)) { my $ns2 = $bs + (int($q / 4) + 1) * 768; $var{$vars[10]}{$pos}++ if $end > $ns2 }
        my $d = int(10 * ($on - $min) / ($max - $min)); $d = 9 if $d > 9; $decN{$d}++; $decT{$d} += $dur; } }
while (my $l = <$F>) { $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; my $file = $f[$i{File}]; if (defined $cur && $file ne $cur) { process($cur, \@rows); @rows = (); } $cur = $file;
    push @rows, [ @f[ $i{Rank}, $i{OnTick}, $i{DurTicks}, $i{Position}, $i{Measure} ] ]; }
process($cur, \@rows) if @rows; close $F;
print "tactus syncope per 100 notes (outer-top / internal / outer-bottom):\n";
for my $v (@vars) { printf "  %-45s %.2f / %.2f / %.2f\n", $v, map { 100 * ($var{$v}{$_} // 0) / $posN{$_} } qw(outer-top internal outer-bottom); }
my $om = 0; $om += $_ for values %offMinim; my $ol = 0; $ol += $_ for values %offLong;
printf "minims starting off the tactus: %d in %d movements; notes >= 3q starting off the tactus: %d in %d movements\n", $om, scalar keys %offMinim, $ol, scalar keys %offLong;
print "decile means (quarters, 4 dp): ", join(' ', map { sprintf("%.4f", $decT{$_}/$decN{$_}/192) } 0..9), "\n";
