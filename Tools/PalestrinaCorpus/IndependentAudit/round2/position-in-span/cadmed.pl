# cadmed.pl — finding 1: the median span in whole MEASURES (Measure column difference between consecutive
# arrivals of each alternative), to check the printed 1 / 2 / 4 / 3.
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
my ($fh, $ix) = open_csv('cadences.csv'); my %m;
my %def = (all => sub { 1 }, susp_incl_evaded => sub { $_[0]{Susp} ne 'None' }, susp_not_evaded => sub { $_[0]{Susp} ne 'None' && $_[0]{Evaded} eq 'False' }, phrase_final => sub { $_[0]{PhraseFinal} eq 'True' });
while (<$fh>) { s/\r?\n$//; my @f = split /,/, $_, -1; my %r; $r{$_} = $f[$ix->{$_}] for keys %$ix; for my $d (keys %def) { next unless $def{$d}->(\%r); $m{$d}{$r{File}}{$r{Tick}} = $r{Measure} } } close $fh;
for my $d (sort keys %def) { my @len; my @lenq; for my $f (keys %{$m{$d}}) { my @t = sort { $a <=> $b } keys %{$m{$d}{$f}}; for my $i (1..$#t) { push @len, $m{$d}{$f}{$t[$i]} - $m{$d}{$f}{$t[$i-1]}; push @lenq, ($t[$i] - $t[$i-1]) / 192 } }
    my @s = sort { $a <=> $b } @len; my @q = sort { $a <=> $b } @lenq; printf "%-18s median gap between consecutive arrivals: %d measures (Measure difference), %.1f quarters; n=%d\n", $d, $s[int(@s / 2)], $q[int(@q / 2)], scalar @s }
