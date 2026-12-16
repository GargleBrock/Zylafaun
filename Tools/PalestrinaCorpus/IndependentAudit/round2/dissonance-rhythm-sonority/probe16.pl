#!/usr/bin/perl
# probe16.pl -- Finding 16: beat-5 share under the document's own cadence vocabulary (section 2): the 9,806
# completed suspension cadences; the plain octave arrivals that are phrase-final or followed by a stop; and
# their union. Also checks that the cadence Tick is the ARRIVAL (class of the slice at that tick).
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub hdr { my $fh = shift; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ s/\r$//; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h; return \%ix }
my (%pop, %want);
open my $cf, '<', "$R/cadences.csv" or die $!; my $cix = hdr($cf);
while (my $l = <$cf>) { chomp $l; my @f = split /,/, $l, -1; my $ev = $f[$cix->{Evaded}] eq 'True'; my $susp = $f[$cix->{Susp}] ne 'None'; my $b = $f[$cix->{Beat}];
    my $fs = $f[$cix->{FullStop}] eq 'True'; my $pf = $f[$cix->{PhraseFinal}] eq 'True';
    next if $ev;
    $pop{'suspension cadences (9,806)'}{$b}++ if $susp;
    $pop{'plain arrivals, Susp=None (all)'}{$b}++ unless $susp;
    $pop{'plain arrivals, phrase-final or full stop'}{$b}++ if !$susp && ($fs || $pf);
    $pop{'suspension cadences + plain phrase-final/full-stop arrivals'}{$b}++ if $susp || $fs || $pf;
    $pop{'non-evaded with FullStop'}{$b}++ if $fs;
    $want{$f[$cix->{File}]}{$f[$cix->{Tick}]} = 1 if $susp;
}
close $cf;
for my $p (sort keys %pop) { my $h = $pop{$p}; my $t = 0; $t += $_ for values %$h;
    printf "%-62s n=%6d  beat1 %.1f%%  beat3 %.1f%%  beat5 %.1f%%  beat7 %.1f%%  other %.1f%%\n", $p, $t, map { 100*($_)/$t } ($h->{1} // 0, $h->{3} // 0, $h->{5} // 0, $h->{7} // 0, $t - ($h->{1} // 0) - ($h->{3} // 0) - ($h->{5} // 0) - ($h->{7} // 0)) }
# class of the slice that begins at the suspension-cadence Tick
my (%at, $hit, $miss); $hit = $miss = 0;
open my $sf, '<', "$R/slices.csv" or die $!; my $six = hdr($sf);
while (my $l = <$sf>) { chomp $l; my @f = split /,/, $l, -1; my $w = $want{$f[$six->{File}]} or next; next unless $w->{$f[$six->{StartTick}]}; $at{$f[$six->{Class}]}++; $hit++ }
close $sf;
my $n = 0; $n += scalar keys %{$want{$_}} for keys %want;
print "suspension-cadence arrival ticks $n ; a slice begins exactly there in $hit cases ; class of that slice: ", join(' ', map {"$_=$at{$_}"} sort keys %at), "\n";
