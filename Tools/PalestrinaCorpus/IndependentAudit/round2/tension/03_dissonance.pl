#!/usr/bin/perl
# Round-2 verifier `tension`: Finding 2 — §2.9 dissonance figures priced in tension (lines 340–353).
# Join each dissonance event [Tick, Tick+DurTicks) to the tension slices of its file overlapping it.
# Per Kind: events, median duration (q), duration-weighted mean tension over the event span,
# median (of per-event means, and of time), and "above 11.5" under three readings:
#   T  plain time share: ticks of event-span time whose slice tension > 11.5 / all event-span ticks
#   W  duration-weighted share of events whose span-mean tension > 11.5
#   E  plain event share: count of events whose span-mean tension > 11.5 / events
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
# load slices per file
my %sl; # file -> array of [start, end, tension]
{
    open(my $fh, '<', $dir.'tension_slices.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    while (my $l = <$fh>) {
        $l =~ s/\r?\n$//; next unless length $l;
        my @a = split /,/, $l, -1;
        push @{$sl{$a[$ix{File}]}}, [$a[$ix{Start}], $a[$ix{Start}]+$a[$ix{DurTicks}], $a[$ix{Tension}]];
    }
    close $fh;
}
for my $f (keys %sl) { @{$sl{$f}} = sort { $a->[0] <=> $b->[0] } @{$sl{$f}}; }
# dissonance events
my (%n, %durs, %ticks, %tt, %aboveT, %aboveW, %aboveE, %means, %timevals);
my $unmatched = 0;
{
    open(my $fh, '<', $dir.'dissonance_events.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    my %pos; # per-file scan pointer (events are in tick order within a file? sort to be safe)
    my %events;
    while (my $l = <$fh>) {
        $l =~ s/\r?\n$//; next unless length $l;
        my @a = split /,/, $l, -1;
        push @{$events{$a[$ix{File}]}}, [$a[$ix{Tick}], $a[$ix{DurTicks}], $a[$ix{Kind}]];
    }
    close $fh;
    for my $file (keys %events) {
        my $s = $sl{$file}; unless ($s) { $unmatched += scalar @{$events{$file}}; next; }
        my @ev = sort { $a->[0] <=> $b->[0] } @{$events{$file}};
        my $i = 0;
        for my $e (@ev) {
            my ($t0, $d, $kind) = @$e; my $t1 = $t0 + $d;
            # advance pointer to first slice ending after t0
            while ($i < @$s && $s->[$i][1] <= $t0) { $i++; }
            my $j = $i; my ($ov, $ovt, $ovabove) = (0, 0, 0);
            while ($j < @$s && $s->[$j][0] < $t1) {
                my $lo = $s->[$j][0] > $t0 ? $s->[$j][0] : $t0;
                my $hi = $s->[$j][1] < $t1 ? $s->[$j][1] : $t1;
                if ($hi > $lo) {
                    $ov += $hi - $lo; $ovt += ($hi - $lo) * $s->[$j][2];
                    $ovabove += ($hi - $lo) if $s->[$j][2] > 11.5 + 1e-9;
                    push @{$timevals{$kind}}, [$s->[$j][2], $hi - $lo];
                }
                $j++;
            }
            if ($ov == 0) { $unmatched++; next; }
            my $m = $ovt / $ov;
            $n{$kind}++; push @{$durs{$kind}}, $d; $ticks{$kind} += $ov; $tt{$kind} += $ovt;
            $aboveT{$kind} += $ovabove; $aboveW{$kind} += $ov if $m > 11.5 + 1e-9; $aboveE{$kind}++ if $m > 11.5 + 1e-9;
            push @{$means{$kind}}, [$m, $ov];
        }
    }
}
sub median_vals { my @v = sort { $a <=> $b } @_; my $n = @v; return $n % 2 ? $v[($n-1)/2] : ($v[$n/2-1]+$v[$n/2])/2; }
sub wmedian { # weighted median: smallest value at which cumulative weight reaches half
    my @p = sort { $a->[0] <=> $b->[0] } @_; my $tot = 0; $tot += $_->[1] for @p; my $c = 0;
    for (@p) { $c += $_->[1]; return $_->[0] if $c >= $tot/2; } return $p[-1][0];
}
print "unmatched events (no overlapping slice): $unmatched\n";
print "kind | events | median dur q | time-wtd mean | wmedian(time) | median(event means) | T time>11.5 | W dur-wtd events mean>11.5 | E events mean>11.5\n";
for my $k (sort { $tt{$b}/$ticks{$b} <=> $tt{$a}/$ticks{$a} } keys %n) {
    printf "%-20s | %6d | %4.2f | %6.2f | %6.2f | %6.2f | %5.1f%% | %5.1f%% | %5.1f%%\n", $k, $n{$k}, median_vals(@{$durs{$k}})/192,
        $tt{$k}/$ticks{$k}, wmedian(@{$timevals{$k}}), wmedian(@{$means{$k}}),
        100*$aboveT{$k}/$ticks{$k}, 100*$aboveW{$k}/$ticks{$k}, 100*$aboveE{$k}/$n{$k};
}
