#!/usr/bin/perl
# Round-2 verifier `tension`: Finding 1 — §2.3 attack simultaneity table (lines 209–215) and T6.
# For each bucket of Attacks (1,2,3,4,5+): event count, duration-weighted mean tension, event-mean,
# and FOUR variants of "share at or below the ceiling":
#   A  time share, Tension <= per-slice Ceiling column
#   B  time share, Tension <= 11.5 flat
#   C  event share, Tension <= per-slice Ceiling column
#   D  event share, Tension <= 11.5 flat
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/tension_slices.csv';
open(my $fh, '<', $f) or die "cannot open $f: $!";
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
my (%n, %ticks, %tt, %sumT, %A, %B, %C, %D);
my $struck = 0;
while (my $l = <$fh>) {
    $l =~ s/\r?\n$//; next unless length $l;
    my @a = split /,/, $l, -1;
    my $k = $a[$ix{Attacks}]; next if $k == 0;
    $struck++;
    my $b = $k >= 5 ? '5+' : $k;
    my $d = $a[$ix{DurTicks}]; my $t = $a[$ix{Tension}]; my $c = $a[$ix{Ceiling}];
    my $cnum = ($c =~ /inf/i) ? 9e9 : $c;
    $n{$b}++; $ticks{$b} += $d; $tt{$b} += $d * $t; $sumT{$b} += $t;
    my $okC = ($t <= $cnum + 1e-9) ? 1 : 0;
    my $okF = ($t <= 11.5 + 1e-9) ? 1 : 0;
    $A{$b} += $d * $okC; $B{$b} += $d * $okF; $C{$b} += $okC; $D{$b} += $okF;
}
close $fh;
printf "struck slices (Attacks >= 1): %d\n", $struck;
print "bucket | events | time-wtd mean | event mean | A time<=Ceiling | B time<=11.5 | C event<=Ceiling | D event<=11.5\n";
for my $b (1, 2, 3, 4, '5+') {
    printf "%-4s | %7d | %6.2f | %6.2f | %6.2f%% | %6.2f%% | %6.2f%% | %6.2f%%\n", $b, $n{$b}, $tt{$b}/$ticks{$b}, $sumT{$b}/$n{$b},
        100*$A{$b}/$ticks{$b}, 100*$B{$b}/$ticks{$b}, 100*$C{$b}/$n{$b}, 100*$D{$b}/$n{$b};
}
print "T6 probabilities (3 decimals), variant A: ", join(' ', map { sprintf "%.4f", $A{$_}/$ticks{$_} } (1,2,3,4,'5+')), "\n";
print "T6 linear approx 0.68+0.075(k-1): ", join(' ', map { sprintf "%.3f", 0.68+0.075*($_-1) } (1..5)), "\n";
my @p = map { $A{$_}/$ticks{$_} } (1,2,3,4,'5+');
print "T6 residuals 1-P: ", join(' ', map { sprintf "%.4f", 1-$_ } @p), "\n";
print "T6 shortfall table-minus-line: ", join(' ', map { sprintf "%.4f", $p[$_] - (0.68+0.075*$_) } 0..4), "\n";
