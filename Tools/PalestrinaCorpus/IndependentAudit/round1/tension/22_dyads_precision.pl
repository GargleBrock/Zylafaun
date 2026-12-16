#!/usr/bin/perl
# (a) two-pitch slices: tension by interval in semitones (checks the dyad landmarks and §1.3's major-2nd 18.40/18.60 remark);
# (b) extra decimals for values at the rounding edge: weak-struck mean, off-struck above share, strong-struck above share.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/tension_slices.csv';
open my $fh, '<', $f or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
my (%dyad, %sep, %w, %s, %ab);
my $shown = 0;
while (my $l = <$fh>) {
    $l =~ s/[\r\n]+$//; next unless length $l;
    my @c = split /,/, $l, -1;
    my ($t,$d,$bc,$at,$dp) = ($c[$i{Tension}]+0, $c[$i{DurTicks}]+0, $c[$i{BeatClass}], $c[$i{Attacks}]+0, $c[$i{DistinctPitches}]+0);
    if ($dp == 2) {
        my $p = $c[$i{Pitches}]; $p =~ s/^"|"$//g;
        my @pp = sort { $a <=> $b } grep { /^\d+$/ } split /[^0-9]+/, $p;
        if (@pp >= 2) { my %u = map { $_ => 1 } @pp; my @u = sort {$a<=>$b} keys %u; my $iv = ($u[-1]-$u[0]) % 12; my $span = $u[-1]-$u[0]; $dyad{$iv}{sprintf("%.2f",$t)} += $d; $sep{$iv}{$span > 12 ? 'compound' : 'simple'}{sprintf("%.2f",$t)} += $d; }
        elsif ($shown++ < 3) { print "unparsed Pitches field: [$p]\n"; }
    }
    if ($at >= 1) { $w{$bc} += $d; $s{$bc} += $t*$d; $ab{$bc} += $d if $t > 11.5+1e-9; }
}
print "== two-pitch slices: interval class (semitones mod 12) -> tension values (share of that interval's time) ==\n";
for my $iv (sort {$a<=>$b} keys %dyad) {
    my $tot = 0; $tot += $_ for values %{$dyad{$iv}};
    print "ic $iv: ", join(' ', map { sprintf("%s(%.1f%%)", $_, 100*$dyad{$iv}{$_}/$tot) } sort { $a <=> $b } keys %{$dyad{$iv}}), "\n";
    for my $k (sort keys %{$sep{$iv}}) { my $t2 = 0; $t2 += $_ for values %{$sep{$iv}{$k}}; print "    $k: ", join(' ', map { sprintf("%s(%.1f%%)", $_, 100*$sep{$iv}{$k}{$_}/$t2) } sort { $a <=> $b } keys %{$sep{$iv}{$k}}), "\n"; }
}
print "\n== struck-only by beat class, more decimals ==\n";
printf "%-7s mean=%.4f above=%.3f%%\n", $_, $s{$_}/$w{$_}, 100*$ab{$_}/$w{$_} for qw(strong weak off);
