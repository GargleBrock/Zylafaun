# arrivals.pl — findings 18–22 (table 5) from positional_arrivals.csv + phrases.csv + notes.csv:
# entry windows, nearest-entry offsets and medians, general pause under three readings, half-scale check.
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($MOTET);
my $meta = load_meta();
# phrase entries per file (sorted ticks)
my ($fh, $ix) = open_csv('phrases.csv'); my %ent; while (<$fh>) { s/\r?\n$//; my @f = split /,/; push @{$ent{$f[$ix->{File}]}}, $f[$ix->{StartTick}] } close $fh;
for (values %ent) { @$_ = sort { $a <=> $b } @$_ }
# imitation entries per file
my ($fh4, $ix4) = open_csv('imitation_entries.csv'); my %imi; while (<$fh4>) { s/\r?\n$//; my @f = split /,/; push @{$imi{$f[$ix4->{File}]}}, $f[$ix4->{Tick}] } close $fh4; for (values %imi) { @$_ = sort { $a <=> $b } @$_ }
# arrivals
my ($fh2, $ix2) = open_csv('positional_arrivals.csv'); my @arr; while (<$fh2>) { s/\r?\n$//; my @f = split /,/, $_, -1; push @arr, { map { $_ => $f[$ix2->{$_}] } keys %$ix2 } } close $fh2;
my %byfile; push @{$byfile{$_->{File}}}, $_ for @arr;
# sounding coverage per file from notes.csv: silence gaps between the union of note intervals
my ($fh3, $ix3) = open_csv('notes.csv'); my (%iv); while (<$fh3>) { s/\r?\n$//; my @f = split /,/; my $file = $f[$ix3->{File}]; next unless $byfile{$file}; push @{$iv{$file}}, [ $f[$ix3->{OnTick}], $f[$ix3->{OnTick}] + $f[$ix3->{DurTicks}] ] } close $fh3;
my %gaps; for my $file (keys %iv) { my @s = sort { $a->[0] <=> $b->[0] } @{$iv{$file}}; my ($cs, $ce) = @{$s[0]}; my @g;
    for my $x (@s[1..$#s]) { if ($x->[0] > $ce) { push @g, [$ce, $x->[0]]; ($cs, $ce) = @$x } else { $ce = $x->[1] if $x->[1] > $ce } } push @g, [$ce, 1e12]; $gaps{$file} = \@g }  # last gap = after the movement's end
sub silent_in { my ($g, $a, $b, $open) = @_; # any silence inside (a,b) open, or [a,b] closed ($open = 0)
    for my $x (@$g) { if ($open) { return 1 if $x->[0] < $b && $x->[1] > $a } else { return 1 if $x->[0] <= $b && $x->[1] >= $a && !($x->[0] == $b && $x->[1] == $b) } } return 0 }
sub silent_at { my ($g, $t) = @_; for my $x (@$g) { return 1 if $x->[0] <= $t && $t < $x->[1] } return 0 }
my (%cnt, %med, %agree);
sub add { my ($k, $ev, $v) = @_; $cnt{$k}{$ev} += $v }
my %windows = ('[-2,+8]' => [-2, 8, 1, 1], '[-1,+8]' => [-1, 8, 1, 1], '[-2,+8)' => [-2, 8, 1, 0], '[-2,+4]' => [-2, 4, 1, 1], '[-4,+8]' => [-4, 8, 1, 1], '[-1,+4]' => [-1, 4, 1, 1], '[-2,+16]' => [-2, 16, 1, 1], '(-2,+8]' => [-2, 8, 0, 1], '[0,+4]' => [0, 4, 1, 1], '[0,+8]' => [0, 8, 1, 1], '(0,+4]' => [0, 4, 0, 1], '(0,+8]' => [0, 8, 0, 1]);
for my $a (@arr) { my $file = $a->{File}; my $ev = $a->{Evaded}; my $T = $a->{Tick}; my $e = $ent{$file} || []; my $g = $gaps{$file};
    add('n', $ev, 1);
    for my $w (keys %windows) { my ($lo, $hi, $loinc, $hiinc) = @{$windows{$w}}; my $hit = 0;
        for my $t (@$e) { my $q = ($t - $T) / 192; next if $q < $lo || $q > $hi; next if $q == $lo && !$loinc; next if $q == $hi && !$hiinc; $hit = 1; last } add("entry $w", $ev, $hit) }
    # imitation entries within [0,+4] and [-2,+8]
    for my $w ('[0,+4]', '[-2,+8]') { my ($lo, $hi) = @{$windows{$w}}[0, 1]; my $hit = 0; for my $t (@{$imi{$file} || []}) { my $q = ($t - $T) / 192; if ($q >= $lo && $q <= $hi) { $hit = 1; last } } add("imitation-entry $w", $ev, $hit) }
    # nearest entry by absolute offset within [-2,+8], ties to the earlier; earliest entry in [-2,+4] (the spec); earliest in [-2,+8]
    my ($best, $bestabs, $earliest4, $earliest8); for my $t (@$e) { my $q = ($t - $T) / 192; next if $q < -2 || $q > 8;
        if (!defined $bestabs || abs($q) < $bestabs) { $bestabs = abs($q); $best = $q } $earliest8 = $q if !defined $earliest8; $earliest4 = $q if !defined $earliest4 && $q <= 4 }
    push @{$med{"nearest [-2,+8] (with entry)"}{$ev}}, $best if defined $best; push @{$med{"nearest [-2,+8] (missing as 0)"}{$ev}}, defined $best ? $best : 0;
    push @{$med{"earliest [-2,+4] (with entry)"}{$ev}}, $earliest4 if defined $earliest4; push @{$med{"earliest [-2,+8] (with entry)"}{$ev}}, $earliest8 if defined $earliest8;
    push @{$med{"earliest [-2,+4] (missing as 0)"}{$ev}}, defined $earliest4 ? $earliest4 : 0;
    $agree{nearest}++ if (defined $best ? $best : '') eq $a->{QuartersToNearestEntry}; $agree{nearest_n}++;
    my $semi = 0; for my $t (@$e) { my $q = ($t - $T) / 192; if ($q >= 0 && $q <= 4) { $semi = 1; last } } $agree{semibreve}++ if ($semi ? 'True' : 'False') eq $a->{EntryWithinSemibreveAfter};
    my $brv = 0; for my $t (@$e) { my $q = ($t - $T) / 192; if ($q >= 0 && $q <= 8) { $brv = 1; last } } $agree{breve}++ if ($brv ? 'True' : 'False') eq $a->{EntryWithinBreveAfter};
    add('file: EntryWithinSemibreveAfter', $ev, $a->{EntryWithinSemibreveAfter} eq 'True' ? 1 : 0); add('file: EntryWithinBreveAfter', $ev, $a->{EntryWithinBreveAfter} eq 'True' ? 1 : 0);
    add('file: nearest entry present', $ev, $a->{QuartersToNearestEntry} ne '' ? 1 : 0); add('file: GeneralPause', $ev, $a->{GeneralPause} eq 'True' ? 1 : 0);
    # general pause: strictly inside (T, T+768); closed [T, T+768] (includes the instant one semibreve after); movement end inside
    my $open = silent_in($g, $T, $T + 768, 1); my $closed = $open || silent_at($g, $T + 768); my $endin = ($meta->{$file}{last} <= $T + 768) ? 1 : 0; my $endstrict = ($meta->{$file}{last} < $T + 768) ? 1 : 0;
    add('pause strictly inside (T,T+4q)', $ev, $open); add('pause inside or at T+4q', $ev, $closed); add('pause at exactly T+4q only', $ev, ($closed && !$open) ? 1 : 0);
    add('movement ends at or before T+4q', $ev, $endin); add('movement ends strictly before T+4q', $ev, $endstrict); add('pause inside-or-at, movement end excluded', $ev, ($closed && !$endin) ? 1 : 0); add('pause strictly inside, movement end excluded', $ev, ($open && !$endstrict) ? 1 : 0);
    $agree{pause_closed}++ if ($closed ? 'True' : 'False') eq $a->{GeneralPause}; $agree{pause_open}++ if ($open ? 'True' : 'False') eq $a->{GeneralPause};
    # motet half-scale check for the semibreve window: a semibreve of 768 ticks = 8 original quarters
    if ($file =~ /$MOTET/) { add('motet: entry within [0,+8q] but not [0,+4q]', $ev, ($brv && !$semi) ? 1 : 0); add('motet: n', $ev, 1); add('motet: pause closed', $ev, $closed) }
}
print "arrivals: resolved $cnt{n}{False}, evaded $cnt{n}{True}\n";
printf "row agreement with the file: nearest offset %d/%d, semibreve flag %d, breve flag %d, GeneralPause as closed interval %d, as open interval %d\n", $agree{nearest}, $agree{nearest_n}, $agree{semibreve}, $agree{breve}, $agree{pause_closed}, $agree{pause_open};
for my $k (sort keys %cnt) { next if $k eq 'n'; printf "  %-48s resolved %5d (%.2f%%)   evaded %5d (%.2f%%)\n", $k, $cnt{$k}{False} // 0, 100 * ($cnt{$k}{False} // 0) / $cnt{n}{False}, $cnt{$k}{True} // 0, 100 * ($cnt{$k}{True} // 0) / $cnt{n}{True} }
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n; my ($lo, $hi) = ($s[int(($n - 1) / 2)], $s[int($n / 2)]); return sprintf('%s/%s (n=%d)', $lo, $hi, $n) }
print "medians of the entry offset (lower/upper middle):\n"; for my $k (sort keys %med) { printf "  %-36s resolved %s   evaded %s\n", $k, median(@{$med{$k}{False} || []}), median(@{$med{$k}{True} || []}) }
# distribution of the file's nearest offsets
my %dist; $dist{$_->{Evaded}}{$_->{QuartersToNearestEntry}}++ for @arr; for my $ev ('False', 'True') { print "  file QuartersToNearestEntry (", $ev eq 'False' ? 'resolved' : 'evaded', "): ", join(' ', map { "$_=$dist{$ev}{$_}" } sort { ($a eq '' ? -99 : $a) <=> ($b eq '' ? -99 : $b) } keys %{$dist{$ev}}), "\n" }
