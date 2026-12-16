# durmix.pl — tables 1, 2 (syncope) and 7 (episodes) recomputed from notes.csv + positional_spans.csv.
# Conventions for a note at a boundary tick: A = next span, B = ending span, S = closed-interval binary
# search (floor midpoint). H = convention S with the motet simulated at HALF SCALE (its durations and
# distances halved, floor doubled) — the pre-2026-10-24 frame.
# Syncope: NARROW = note >= semibreve starting on a weak minim; STATED = note starting on a weak minim and
# lasting across the next strong minim (dur > 1 minim). Weak minim: W1 = bar position mod 4 == 2 quarters
# (metre-blind), W2 = even non-downbeat quarter that is not a strong minim of the movement's own bar
# (4/2: 2,6; 3/2: 2,4; 2/2: 2).
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($RES, $OUT, $MOTET);
my $spans = load_spans(); my $meta = load_meta();
my %declam_file; for my $f (keys %$spans) { $declam_file{$f} = 1 if grep { $_->[4] } @{$spans->{$f}} }
printf "declamatory-flagged movements: %d (flagged spans %d of %d)\n", scalar(keys %declam_file),
    eval { my $n = 0; for (values %$spans) { $n += grep { $_->[4] } @$_ } $n }, eval { my $n = 0; $n += @$_ for values %$spans; $n };
my $partial = 0; for my $f (keys %declam_file) { $partial++ if grep { !$_->[4] } @{$spans->{$f}} } print "flagged movements with an unflagged span: $partial\n";
my ($flagbad, $nspan) = (0, 0); for my $f (keys %$spans) { for (@{$spans->{$f}}) { $nspan++; $flagbad++ if ($_->[5] ? 1 : 0) != ($_->[2] < 8 ? 1 : 0) } }
print "spans: $nspan; BelowDecileFloor flag != (DurQuarters < 8) on $flagbad spans\n";

my %acc;   # tag|reading|coord|cell|group|declam -> [n, semi, minim, crot, quav, sumdurq, snW1, ssW1, snW2, ssW2, episodes, crotchetOrShorter]
my ($bt_notes, %bt_ticks, %bt_motet);
my %episodes_motet = (today => 0, half => 0); my %episodes_all = (S => 0, corpus => 0);

sub dclass { my ($d) = @_; return $d >= 768 ? 1 : $d >= 384 ? 2 : $d >= 192 ? 3 : 4 }
sub weakW1 { my ($p) = @_; return ($p == int($p) && (int($p) % 4) == 2) ? 1 : 0 }
sub weakW2 { my ($p, $barq) = @_; return 0 unless $p == int($p); $p = int($p); return 0 if $p % 2; return 0 if $p == 0; return 0 if $barq == 8 && $p == 4; return 1 }
sub lookup { my ($conv, $sp, $t) = @_; return $conv eq 'A' ? span_A($sp, $t) : $conv eq 'B' ? span_B($sp, $t) : span_S($sp, $t) }

sub tally { my ($conv, $tag, $file, $sp, $t, $dur, $beat, $group, $half, $reading) = @_;
    my $i = lookup($conv, $sp, $t); return if $i < 0; my $s = $sp->[$i];
    my $scale = $half ? 2 : 1;
    my $durq = $dur / (192 * $scale); my $cls = dclass($dur / $scale);
    my $dq = ($s->[1] - $t) / (192 * $scale); my $bk = bucket($dq);
    my $dec = ($s->[2] / $scale) < 8 ? -1 : decile($s, $t, 0);
    my $p = $beat - 1; my $barq = $meta->{$file}{bar} / 192;
    my ($w1, $w2) = (weakW1($p), weakW2($p, $barq));
    my $sn1 = ($w1 && $dur >= 768) ? 1 : 0; my $ss1 = ($w1 && $dur > 384) ? 1 : 0; my $sn2 = ($w2 && $dur >= 768) ? 1 : 0; my $ss2 = ($w2 && $dur > 384) ? 1 : 0;
    my $cs = $cls >= 3 ? 1 : 0;
    for my $g ('All', $group) { for my $dc ('included', ($declam_file{$file} ? () : 'excluded')) {
        for my $cc ($dec >= 0 ? ["decile", $dec] : (), ["bucket", $bk]) {
            my $a = $acc{"$tag|$reading|$cc->[0]|$cc->[1]|$g|$dc"} //= [0,0,0,0,0,0,0,0,0,0,0,0];
            $a->[0]++; $a->[$cls]++; $a->[5] += $durq; $a->[6] += $sn1; $a->[7] += $ss1; $a->[8] += $sn2; $a->[9] += $ss2; $a->[11] += $cs } } } }

sub episodes { my ($conv, $tag, $file, $sp, $notes, $maxdur, $half) = @_;   # maximal runs of >=3 notes each <= maxdur inside one phrase, per voice
    my %byv; push @{$byv{$_->[4] . '|' . $_->[6]}}, $_ for @$notes;   # key rank|phrase
    my $count = 0;
    for my $k (keys %byv) { my @n = sort { $a->[0] <=> $b->[0] } @{$byv{$k}}; my $run = 0; my $start;
        for my $x (@n, undef) { if (defined $x && $x->[1] <= $maxdur) { $start = $x->[0] if $run == 0; $run++ } else {
            if ($run >= 3) { $count++;
                if ($tag ne 'none' && $sp) { my $i = lookup($conv, $sp, $start);
                    if ($i >= 0) { my $s = $sp->[$i]; my $scale = $half ? 2 : 1; my $dq = ($s->[1] - $start) / (192 * $scale); my $bk = bucket($dq);
                        my $dec = ($s->[2] / $scale) < 8 ? -1 : decile($s, $start, 0);
                        for my $cc ($dec >= 0 ? ["decile", $dec] : (), ["bucket", $bk]) { for my $g ('All', $n[0][5]) { for my $dc ('included', ($declam_file{$file} ? () : 'excluded')) {
                            my $a = $acc{"$tag|written|$cc->[0]|$cc->[1]|$g|$dc"} //= [0,0,0,0,0,0,0,0,0,0,0,0]; $a->[10]++ } } } } } }
            $run = 0 } } }
    return $count }

sub process_file { my ($file, $notes) = @_;      # note: [on, dur, pitch, beat, rank, group, phrase]
    my $sp = $spans->{$file}; my $ismotet = $file =~ /$MOTET/ ? 1 : 0;
    my $ep_all = episodes('S', 'none', $file, undef, $notes, 192, 0); $episodes_all{corpus} += $ep_all;
    if ($ismotet) { $episodes_motet{today} = $ep_all; $episodes_motet{half} = episodes('S', 'none', $file, undef, $notes, 384, 1) }
    return unless $sp;
    $episodes_all{S} += $ep_all;
    my %bt; $bt{$_->[1]} = 1 for @$sp[0..$#$sp-1];
    for my $n (@$notes) { my ($on, $dur, $pitch, $beat, $rank, $group) = @$n;
        if ($bt{$on}) { $bt_notes++; $bt_ticks{"$file|$on"}++; $bt_motet{"$on"}++ if $ismotet }
        tally($_, $_, $file, $sp, $on, $dur, $beat, $group, 0, 'written') for qw(A B S);
        tally('S', 'H', $file, $sp, $on, $dur, $beat, $group, $ismotet, 'written') }
    episodes($_, $_, $file, $sp, $notes, 192, 0) for qw(A B S);
    if ($ismotet) { episodes('S', 'H', $file, $sp, $notes, 384, 1) } else { episodes('S', 'H', $file, $sp, $notes, 192, 0) }
    my %byv; push @{$byv{$_->[4]}}, $_ for @$notes;
    for my $r (keys %byv) { my @n = sort { $a->[0] <=> $b->[0] } @{$byv{$r}}; my @m;
        for my $x (@n) { if (@m && $m[-1][2] == $x->[2] && $m[-1][0] + $m[-1][1] == $x->[0]) { $m[-1][1] += $x->[1] } else { push @m, [@$x] } }
        for my $n (@m) { my ($on, $dur, $pitch, $beat, $rank, $group) = @$n; tally($_, $_, $file, $sp, $on, $dur, $beat, $group, 0, 'tie-merged') for qw(A B S) } }
}

my ($fh, $ix) = open_csv('notes.csv'); my ($cur, @buf, %seen);
while (<$fh>) { s/\r?\n$//; my @f = split /,/; my $file = $f[$ix->{File}];
    if (defined $cur && $file ne $cur) { die "file $cur not contiguous" if $seen{$cur}++; process_file($cur, \@buf); @buf = () }
    $cur = $file; push @buf, [ $f[$ix->{OnTick}], $f[$ix->{DurTicks}], $f[$ix->{Pitch}], $f[$ix->{Beat}], $f[$ix->{Rank}], $f[$ix->{Position}], $f[$ix->{PhraseIndex}] ] }
process_file($cur, \@buf); close $fh;

printf "notes at an interior boundary tick (written): %d at %d distinct ticks; of them in the motet %d notes\n", $bt_notes, scalar(keys %bt_ticks), eval { my $n = 0; $n += $_ for values %bt_motet; $n };
printf "episodes (own detector, <=1 quarter, >=3 notes, one phrase): corpus-wide %d; in the 1,276 movements with spans %d; motet today %d, motet at half scale (<= 2 quarters) %d\n",
    $episodes_all{corpus}, $episodes_all{S}, $episodes_motet{today}, $episodes_motet{half};

my %file; my ($fh2, $ix2) = open_csv('positional_duration_mix.csv');
while (<$fh2>) { s/\r?\n$//; my @f = split /,/; $file{join '|', @f[0..4]} = [ @f[5..11] ] } close $fh2;
open(my $o, '>', "$OUT/my_duration_mix.csv") or die; print $o "Conv,Reading,Coordinate,Cell,Group,Declamatory,Notes,SemibrevePlusPct,MinimPct,CrotchetPct,QuaverPct,MeanDurQ,SyncNarrowW1,SyncStatedW1,SyncNarrowW2,SyncStatedW2,Episodes,EpisodesPer100,CrotchetOrShorterPct\n";
my %cmp;
for my $k (sort keys %acc) { my $a = $acc{$k}; my ($conv, $rd, $co, $ce, $g, $dc) = split /\|/, $k; my $n = $a->[0] || 1;
    my @row = ($a->[0], map({ sprintf '%.2f', 100 * $_ / $n } @$a[1..4]), sprintf('%.3f', $a->[5] / $n), (map { sprintf '%.2f', 100 * $_ / $n } @$a[6..9]), $a->[10] // 0, sprintf('%.2f', 100 * ($a->[10] // 0) / $n), sprintf('%.2f', 100 * $a->[11] / $n));
    print $o join(',', $conv, $rd, $co, $ce, $g, $dc, @row), "\n";
    my $fk = "$rd|$co|$ce|$g|$dc"; next unless $file{$fk}; my $f = $file{$fk};
    my $ok = ($row[0] == $f->[0] && $row[1] eq $f->[1] && $row[2] eq $f->[2] && $row[3] eq $f->[3] && $row[4] eq $f->[4] && $row[5] eq $f->[5]);
    $cmp{$conv}{cells}++; $cmp{$conv}{ok}++ if $ok; $cmp{$conv}{nok}++ if $row[0] == $f->[0];
    $cmp{$conv}{syncW1}++ if $row[6] eq $f->[6]; $cmp{$conv}{syncW2}++ if $row[8] eq $f->[6]; $cmp{$conv}{syncStatedW1}++ if $row[7] eq $f->[6]; $cmp{$conv}{syncStatedW2}++ if $row[9] eq $f->[6];
}
close $o;
for my $c (sort keys %cmp) { printf "convention %s: %d of %d file cells reproduced exactly (n, four shares, mean); n alone %d; syncope exact: narrow/W1 %d, narrow/W2 %d, stated/W1 %d, stated/W2 %d\n",
    $c, $cmp{$c}{ok} // 0, $cmp{$c}{cells}, $cmp{$c}{nok} // 0, $cmp{$c}{syncW1} // 0, $cmp{$c}{syncW2} // 0, $cmp{$c}{syncStatedW1} // 0, $cmp{$c}{syncStatedW2} // 0 }
