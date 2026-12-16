# common.pl — shared helpers for the round-2 position-in-span verification.
# Own code, written from the CSV headers and the document's words only.
use strict; use warnings;

our $RES = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
our $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span";
our $MOTET = 'Sicut_cervus';

# open a CSV, return (fh, {colname => index}) with the BOM stripped
sub open_csv {
    my ($name) = @_;
    open(my $fh, '<', "$RES/$name") or die "cannot open $name: $!";
    my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//;
    my @cols = split /,/, $h; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    return ($fh, \%ix);
}

# spans: file -> [ [start, end, durq, opening, declam, below], ... ] sorted by start
sub load_spans {
    my ($fh, $ix) = open_csv('positional_spans.csv');
    my %sp;
    while (<$fh>) { s/\r?\n$//; my @f = split /,/;
        push @{$sp{$f[$ix->{File}]}}, [ $f[$ix->{StartTick}], $f[$ix->{EndTick}], $f[$ix->{DurQuarters}],
            $f[$ix->{Opening}] eq 'True' ? 1 : 0, $f[$ix->{Declamatory}] eq 'True' ? 1 : 0,
            $f[$ix->{BelowDecileFloor}] eq 'True' ? 1 : 0 ];
    }
    close $fh;
    for my $f (keys %sp) { @{$sp{$f}} = sort { $a->[0] <=> $b->[0] } @{$sp{$f}} }
    return \%sp;
}

# Convention A: a note at a boundary tick starts the NEXT span: start <= t < end.
sub span_A { my ($sp, $t) = @_; for my $i (0..$#$sp) { my $s = $sp->[$i]; return $i if $t >= $s->[0] && $t < $s->[1] } return -1 }
# Convention B: a note at a boundary tick ENDS its span: start < t <= end (first span: start <= t).
sub span_B { my ($sp, $t) = @_; for my $i (0..$#$sp) { my $s = $sp->[$i]; return $i if ($t > $s->[0] || ($i == 0 && $t == $s->[0])) && $t <= $s->[1] } return -1 }
# Convention S: a plain binary search over CLOSED intervals [start, end], floor midpoint.
sub span_S { my ($sp, $t) = @_; my ($lo, $hi) = (0, $#$sp);
    while ($lo <= $hi) { my $mid = int(($lo + $hi) / 2); my $s = $sp->[$mid];
        if ($t < $s->[0]) { $hi = $mid - 1 } elsif ($t > $s->[1]) { $lo = $mid + 1 } else { return $mid } }
    return -1 }
# Convention S2: same search, ceiling midpoint.
sub span_S2 { my ($sp, $t) = @_; my ($lo, $hi) = (0, $#$sp);
    while ($lo <= $hi) { my $mid = int(($lo + $hi + 1) / 2); my $s = $sp->[$mid];
        if ($t < $s->[0]) { $hi = $mid - 1 } elsif ($t > $s->[1]) { $lo = $mid + 1 } else { return $mid } }
    return -1 }

# decile of tick t within span s (0..9), or -1 if the span is below the floor
sub decile { my ($s, $t, $floorq) = @_; $floorq //= 8; return -1 if $s->[2] < $floorq;
    my $d = int(10 * ($t - $s->[0]) / ($s->[1] - $s->[0])); $d = 9 if $d > 9; return $d }
# distance bucket from quarters-to-arrival, lower edge inclusive
sub bucket { my ($dq) = @_; return $dq < 2 ? '0-2' : $dq < 4 ? '2-4' : $dq < 8 ? '4-8' : '8+' }

# per-file metadata written by scan.pl: file -> {bar => ticks per bar, notes, first, last}
sub load_meta {
    open(my $fh, '<', "$OUT/file_meta.csv") or die "run scan.pl first: $!";
    my $h = <$fh>; my %m;
    while (<$fh>) { s/\r?\n$//; my @f = split /,/; $m{$f[0]} = { notes => $f[1], bar => $f[2], first => $f[3], last => $f[4], voices => $f[5] } }
    close $fh; return \%m;
}

sub pct { my ($n, $d) = @_; return $d ? sprintf('%.2f', 100 * $n / $d) : 'n/a' }
1;
