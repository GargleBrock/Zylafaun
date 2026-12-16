#!/usr/bin/perl
# v06_checks.pl - two small assertions used in the report: first slice of every movement at tick 0; motet blocks with non-empty windows
use strict; use warnings;
my $dir = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = 'Palestrina_Curated_MIDI\Motets\Sicut_cervus_and_Sitivit_anima_mea.mid';
my (%first, $cur); $cur = '';
open my $S, '<', "$dir/slices.csv" or die; my $h = <$S>;
while (my $l = <$S>) { my @c = split /,/, $l; if ($c[0] ne $cur) { $cur = $c[0]; $first{$cur} = $c[1]; } }
close $S;
my $nz = grep { $first{$_} != 0 } keys %first;
printf "movements %d; first slice not at tick 0: %d\n", scalar(keys %first), $nz;
my ($mb, $mb_nonempty) = (0, 0);
open my $T, '<', "$dir/triad_runs.csv" or die; $h = <$T>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @H = split /,/, $h; my %ix; $ix{$H[$_]} = $_ for 0..$#H;
while (my $l = <$T>) { $l =~ s/\r?\n$//; my @c = split /,/, $l, -1; next unless $c[0] eq $MOTET && $c[$ix{IsBlock}] eq 'True'; $mb++; $mb_nonempty++ if $c[$ix{PreAttackDensity}] > 0 && $c[$ix{PostAttackDensity}] > 0; }
close $T;
printf "motet blocks %d, with an attack in both windows %d\n", $mb, $mb_nonempty;
