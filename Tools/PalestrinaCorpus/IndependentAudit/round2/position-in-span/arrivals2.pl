# arrivals2.pl — follow-ups for findings 19, 21, 22: offset distributions under the spec's rule (earliest entry
# in [-2,+4]) and nearest-in-[-2,+4]; two more windows for row 1 (cadence voices excluded; entry at offset 0
# excluded); the motet's pause and window flags in the old half-scale frame (semibreve = 8 original quarters).
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($MOTET);
my $meta = load_meta();
my ($fh, $ix) = open_csv('phrases.csv'); my %ent; while (<$fh>) { s/\r?\n$//; my @f = split /,/; push @{$ent{$f[$ix->{File}]}}, [ $f[$ix->{StartTick}], $f[$ix->{Voice}], $f[$ix->{Rank}] ] } close $fh;
for (values %ent) { @$_ = sort { $a->[0] <=> $b->[0] } @$_ }
# cadence voices per (file, tick): cantizans and tenorizans names of the suspension cadence rows
my ($fhc, $ixc) = open_csv('cadences.csv'); my %cadv; while (<$fhc>) { s/\r?\n$//; my @f = split /,/, $_, -1; next if $f[$ixc->{Susp}] eq 'None'; $cadv{"$f[$ixc->{File}]|$f[$ixc->{Tick}]"}{$f[$ixc->{CantizansVoice}]} = 1; $cadv{"$f[$ixc->{File}]|$f[$ixc->{Tick}]"}{$f[$ixc->{TenorizansVoice}]} = 1 } close $fhc;
my ($fh2, $ix2) = open_csv('positional_arrivals.csv'); my @arr; while (<$fh2>) { s/\r?\n$//; my @f = split /,/, $_, -1; push @arr, { map { $_ => $f[$ix2->{$_}] } keys %$ix2 } } close $fh2;
my %byfile; $byfile{$_->{File}} = 1 for @arr;
my ($fh3, $ix3) = open_csv('notes.csv'); my %iv; while (<$fh3>) { s/\r?\n$//; my @f = split /,/; my $file = $f[$ix3->{File}]; next unless $byfile{$file}; push @{$iv{$file}}, [ $f[$ix3->{OnTick}], $f[$ix3->{OnTick}] + $f[$ix3->{DurTicks}] ] } close $fh3;
my %gaps; for my $file (keys %iv) { my @s = sort { $a->[0] <=> $b->[0] } @{$iv{$file}}; my ($cs, $ce) = @{$s[0]}; my @g;
    for my $x (@s[1..$#s]) { if ($x->[0] > $ce) { push @g, [$ce, $x->[0]]; ($cs, $ce) = @$x } else { $ce = $x->[1] if $x->[1] > $ce } } push @g, [$ce, 1e12]; $gaps{$file} = \@g }
sub silent_closed { my ($g, $a, $b) = @_; for my $x (@$g) { return 1 if $x->[0] <= $b && $x->[1] > $a && !($x->[0] == $x->[1]) } return 0 }
my (%dist, %cnt);
for my $a (@arr) { my $file = $a->{File}; my $ev = $a->{Evaded}; my $T = $a->{Tick}; my $e = $ent{$file} || []; $cnt{n}{$ev}++;
    my ($earliest4, $nearest4, $nearest4abs, $hit_nocad, $hit_no0, $hit_nocad_no0) = (undef, undef, undef, 0, 0, 0);
    for my $x (@$e) { my $q = ($x->[0] - $T) / 192; next if $q < -2 || $q > 8;
        if ($q <= 4) { $earliest4 = $q unless defined $earliest4; if (!defined $nearest4abs || abs($q) < $nearest4abs) { $nearest4abs = abs($q); $nearest4 = $q } }
        my $iscad = $cadv{"$file|$T"} && $cadv{"$file|$T"}{$x->[1]}; $hit_nocad = 1 unless $iscad; $hit_no0 = 1 unless $q == 0; $hit_nocad_no0 = 1 unless $iscad || $q == 0 }
    $dist{'earliest [-2,+4]'}{$ev}{defined $earliest4 ? $earliest4 : 'none'}++; $dist{'nearest [-2,+4]'}{$ev}{defined $nearest4 ? $nearest4 : 'none'}++;
    $cnt{'entry [-2,+8], cadence voices excluded'}{$ev} += $hit_nocad; $cnt{'entry [-2,+8], offset 0 excluded'}{$ev} += $hit_no0; $cnt{'entry [-2,+8], both excluded'}{$ev} += $hit_nocad_no0;
    if ($file =~ /$MOTET/) { my $g = $gaps{$file}; $cnt{'motet: n'}{$ev}++; $cnt{'motet: silence inside-or-at [T,T+8q] (old-frame semibreve)'}{$ev} += silent_closed($g, $T, $T + 1536);
        my ($w8, $w16) = (0, 0); for my $x (@$e) { my $q = ($x->[0] - $T) / 192; $w8 = 1 if $q >= 0 && $q <= 8; $w16 = 1 if $q >= 0 && $q <= 16 } $cnt{'motet: entry in [0,+16q] not [0,+8q] (old-frame breve)'}{$ev} += ($w16 && !$w8) ? 1 : 0 } }
sub medtxt { my ($h) = @_; my @v = sort { $a <=> $b } grep { $_ ne 'none' } keys %$h; my $n = 0; $n += $h->{$_} for @v; my ($lo, $hi); my $c = 0;
    for my $v (@v) { $c += $h->{$v}; $lo = $v if !defined $lo && $c >= int(($n + 1) / 2); $hi = $v if !defined $hi && $c >= int($n / 2) + 1 } return sprintf('median %s/%s (n=%d)', $lo, $hi, $n) }
for my $k (sort keys %dist) { for my $ev ('False', 'True') { my $h = $dist{$k}{$ev}; printf "%-20s %-8s %s   dist: %s\n", $k, $ev eq 'False' ? 'resolved' : 'evaded', medtxt($h), join(' ', map { "$_=$h->{$_}" } sort { ($a eq 'none' ? 99 : $a) <=> ($b eq 'none' ? 99 : $b) } keys %$h) } }
for my $k (sort keys %cnt) { next if $k eq 'n'; my $dn = $k =~ /motet/ ? $cnt{'motet: n'} : $cnt{n}; printf "%-62s resolved %5d (%.2f%%)  evaded %5d (%.2f%%)\n", $k, $cnt{$k}{False} // 0, 100 * ($cnt{$k}{False} // 0) / $dn->{False}, $cnt{$k}{True} // 0, 100 * ($cnt{$k}{True} // 0) / $dn->{True} }
