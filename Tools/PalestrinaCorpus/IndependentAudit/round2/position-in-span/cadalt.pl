# cadalt.pl — findings 1, 2, 18: the boundary alternatives of §13.1 from cadences.csv; evaded counts.
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($MOTET);
my $meta = load_meta(); my $spans = load_spans();
my ($fh, $ix) = open_csv('cadences.csv');
my (%rows, %ticks, %susp, %evaded, %evadedticks);
my %def = (all => sub { 1 }, susp_incl_evaded => sub { $_[0]{Susp} ne 'None' }, susp_not_evaded => sub { $_[0]{Susp} ne 'None' && $_[0]{Evaded} eq 'False' }, phrase_final => sub { $_[0]{PhraseFinal} eq 'True' },
    evaded_any => sub { $_[0]{Evaded} eq 'True' }, susp_evaded => sub { $_[0]{Susp} ne 'None' && $_[0]{Evaded} eq 'True' }, full_stop => sub { $_[0]{FullStop} eq 'True' }, movement_final => sub { $_[0]{MovementFinal} eq 'True' });
my %suspvals; my $total = 0; my $motet = 0;
while (<$fh>) { s/\r?\n$//; my @f = split /,/, $_, -1; my %r; $r{$_} = $f[$ix->{$_}] for keys %$ix; $total++; $motet++ if $r{File} =~ /$MOTET/; $suspvals{$r{Susp}}++;
    for my $d (keys %def) { next unless $def{$d}->(\%r); $rows{$d}{$r{File}}++; $ticks{$d}{$r{File}}{$r{Tick}} = 1 } }
close $fh;
print "cadence rows: $total (motet $motet); Susp values: ", join(' ', map { "$_=$suspvals{$_}" } sort keys %suspvals), "\n";
my $nmov = scalar keys %$meta;
for my $d (sort keys %def) { my $r = 0; $r += $_ for values %{$rows{$d}}; my $t = 0; $t += scalar keys %{$ticks{$d}{$_}} for keys %{$ticks{$d}}; my $m = scalar keys %{$rows{$d}};
    printf "%-18s rows %6d (%.1f per 1,319; %.1f per %d having any)  distinct ticks %6d (%.1f per 1,319; %.1f per %d)\n", $d, $r, $r / $nmov, $r / ($m || 1), $m, $t, $t / $nmov, $t / ($m || 1), $m }
# median span length in measures for each alternative (distinct ticks, consecutive differences, in the movement's own bars)
for my $d ('all', 'susp_incl_evaded', 'susp_not_evaded', 'phrase_final') { my @len;
    for my $f (keys %{$ticks{$d}}) { my @t = sort { $a <=> $b } keys %{$ticks{$d}{$f}}; my $bar = $meta->{$f}{bar}; unshift @t, $meta->{$f}{first}; for my $i (1..$#t) { push @len, ($t[$i] - $t[$i-1]) / $bar } }
    my @s = sort { $a <=> $b } @len; printf "%-18s median span %.2f bars (n=%d spans incl. the opening span)\n", $d, $s[int(@s / 2)], scalar @s }
# evaded counts
my ($fh2, $ix2) = open_csv('positional_arrivals.csv'); my (%ev, %evmot); while (<$fh2>) { s/\r?\n$//; my @f = split /,/; $ev{$f[$ix2->{Evaded}]}++; $evmot{$f[$ix2->{Evaded}]}++ if $f[$ix2->{File}] =~ /$MOTET/ } close $fh2;
print "positional_arrivals.csv: Evaded True ", $ev{True}, " False ", $ev{False}, "; motet True ", $evmot{True} // 0, " False ", $evmot{False} // 0, "\n";
# do the span ends equal the resolved suspension arrivals?
my ($match, $miss) = (0, 0); for my $f (keys %$spans) { for (@{$spans->{$f}}) { $ticks{susp_not_evaded}{$f}{$_->[1]} ? $match++ : $miss++ } } print "span ends that are resolved suspension arrivals: $match; not: $miss\n";
