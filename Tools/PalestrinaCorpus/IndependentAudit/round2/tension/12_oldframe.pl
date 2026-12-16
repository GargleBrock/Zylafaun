#!/usr/bin/perl
# Round-2 verifier `tension`: the pre-normalization frame test. The motet Sicut cervus was re-read in original
# values on 2026-10-24; the block and span counts show the documents' counts match a frame in which the motet's
# ticks were HALF of today's. Re-run the knife-edge figures with the motet's durations halved:
#   Finding 5  gap p90 (nearest rank), Finding 12 excursions per 100 minims and the <= one-minim share,
#   Finding 15 decile-7 triad share, Finding 2.1's 19.5% (sanity).
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/tension_slices.csv';
my $MOTET = 'Sicut_cervus';
open(my $fh, '<', $f) or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
my ($ticks, $above) = (0, 0); my ($pf, $pe) = ('', -1);
my (@len, @gap); my ($in, $st, $en, $last) = (0, 0, 0, undef);
my (@decT, @decTri);
while (my $l = <$fh>) {
    $l =~ s/\r?\n$//; next unless length $l;
    my @a = split /,/, $l, -1;
    my ($file, $s, $d, $t, $cls, $mp) = @a[$ix{File}, $ix{Start}, $ix{DurTicks}, $ix{Tension}, $ix{Class}, $ix{MovementPos}];
    my $scale = $file =~ /$MOTET/ ? 0.5 : 1;   # old frame: the motet's ticks halved
    my $S = $s * $scale; my $D = $d * $scale;
    $ticks += $D; $above += $D if $t > 11.5 + 1e-9;
    my $newfile = $file ne $pf; my $contig = !$newfile && abs($S - $pe) < 1e-6;
    if ($newfile) { if ($in) { push @len, $en - $st; $in = 0; } $last = undef; }
    elsif (!$contig) { if ($in) { push @len, $en - $st; $last = $en; $in = 0; } }
    if ($t > 11.5 + 1e-9) { if (!$in) { $in = 1; $st = $S; push @gap, ($S - $last)/192 if defined $last; } $en = $S + $D; }
    else { if ($in) { push @len, $en - $st; $last = $en; $in = 0; } }
    my $dec = int($mp*10); $dec = 9 if $dec > 9; $decT[$dec] += $D; $decTri[$dec] += $D if $cls eq 'T';
    $pf = $file; $pe = $S + $D;
}
if ($in) { push @len, $en - $st; }
close $fh;
my $n = @len; my @lq = map { $_/192 } @len; my $le2 = grep { $_ <= 2 + 1e-9 } @lq;
printf "old frame: sounding quarters %.1f, minims %.2f; excursions %d; per 100 quarters %.3f; per 100 minims %.3f; <= one minim %.2f%%; above 11.5 %.2f%% of time\n",
    $ticks/192, $ticks/384, $n, 100*$n/($ticks/192), 100*$n/($ticks/384), 100*$le2/$n, 100*$above/$ticks;
my @g = sort { $a <=> $b } @gap; my $ng = @g; my %c; $c{$_}++ for @g; my $cum = 0; my $out = '';
for my $x (sort { $a <=> $b } keys %c) { $cum += $c{$x}; $out .= sprintf("%.3g:%d(%.5f) ", $x, $cum, $cum/$ng) if $x >= 11.5 && $x <= 13; }
my $r = int(0.9*$ng + 0.999999);
printf "old frame gaps: n=%d, 0.9n=%.1f; cumulative 11.5..13 q: %s; nearest-rank p90 = %.3g; median %.3g; p10 %.3g\n", $ng, 0.9*$ng, $out, $g[$r-1], $g[int(0.5*$ng+0.999999)-1], $g[int(0.1*$ng+0.999999)-1];
printf "old frame decile triad shares: %s\n", join(' ', map { sprintf "%.2f", 100*$decTri[$_]/$decT[$_] } 0..9);
