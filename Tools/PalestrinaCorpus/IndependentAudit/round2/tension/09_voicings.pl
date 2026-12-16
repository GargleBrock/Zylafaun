#!/usr/bin/perl
# Round-2 verifier `tension`: Finding 14 — "2,214 voicings across three roots" (line 556).
# Enumerate sets of distinct pitches within a MIDI range whose pitch-class set equals a complete major or minor triad,
# under several readings of the range and the tone-count rule, and search for any combination of three roots that sums to 2,214.
use strict; use warnings;
sub count_sets { # number of subsets of the available pitches, of size in [$lo,$hi], covering all three pcs
    my ($pcs, $minP, $maxP, $lo, $hi, $fixedBass) = @_;
    my @avail = grep { my $p = $_; grep { $p % 12 == $_ } @$pcs } $minP..$maxP;
    my $n = @avail; my $total = 0; my $target = 0; $target |= (1 << $_) for @$pcs;
    # iterate over bitmasks of up to 13 pitches per triad (fine for 4+3+3=10 or less)
    for my $m (1 .. (1 << $n) - 1) {
        my $sz = 0; my $cov = 0; my $hasBass = 0;
        for my $i (0..$n-1) { if ($m & (1 << $i)) { $sz++; $cov |= 1 << ($avail[$i] % 12); $hasBass = 1 if $avail[$i] == $minP; } }
        next if $sz < $lo || $sz > $hi; next unless ($cov & $target) == $target && $cov == $target;
        next if $fixedBass && !$hasBass;
        $total++;
    }
    return $total;
}
sub count_multisets { # multisets (unison doublings allowed) of size in [lo,hi] covering all three pcs
    my ($pcs, $minP, $maxP, $lo, $hi) = @_;
    my @avail = grep { my $p = $_; grep { $p % 12 == $_ } @$pcs } $minP..$maxP;
    my $n = @avail; my $target = 0; $target |= (1 << $_) for @$pcs; my $total = 0;
    # count multisets of size s over n items with coverage: iterate over compositions via recursion
    my $rec; $rec = sub { my ($i, $left, $cov) = @_; if ($i == $n) { $total++ if $left == 0 && $cov == $target; return; } for my $c (0..$left) { $rec->($i+1, $left-$c, $c ? ($cov | (1 << ($avail[$i] % 12))) : $cov); } };
    for my $s ($lo..$hi) { $rec->(0, $s, 0); }
    return $total;
}
my @qual = (['maj', [0,4,7]], ['min', [0,3,7]]);
for my $range ([48,84], [48,83], [49,84], [49,83], [48,96], [36,84]) {
    my ($lo, $hi) = @$range;
    for my $sizes ([3,6], [3,5], [4,6], [3,7], [3,8]) {
        my ($slo, $shi) = @$sizes;
        my %c; # root -> {maj,min}
        for my $root (0..11) { for my $q (@qual) { my ($qn, $iv) = @$q; my @pcs = map { ($root + $_) % 12 } @$iv; $c{$root}{$qn} = count_sets(\@pcs, $lo, $hi, $slo, $shi, 0); } }
        my %distinct; $distinct{$c{$_}{maj}}++, $distinct{$c{$_}{min}}++ for 0..11;
        my $sum12 = 0; $sum12 += $c{$_}{maj} + $c{$_}{min} for 0..11;
        printf "range %d-%d sizes %d..%d: per-triad counts seen {%s}; all 12 roots x 2 qualities = %d", $lo, $hi, $slo, $shi, join(',', map { "$_ x$distinct{$_}" } sort { $a <=> $b } keys %distinct), $sum12;
        # search triples of roots, both qualities
        my @hits;
        for my $r1 (0..11) { for my $r2 ($r1+1..11) { for my $r3 ($r2+1..11) { my $s = 0; $s += $c{$_}{maj} + $c{$_}{min} for ($r1,$r2,$r3); push @hits, "$r1,$r2,$r3" if $s == 2214; } } }
        # search any three (root,quality) triads
        my @items; for my $r (0..11) { push @items, ["$r maj", $c{$r}{maj}], ["$r min", $c{$r}{min}]; }
        my @hits3; for my $i (0..$#items) { for my $j ($i+1..$#items) { for my $k ($j+1..$#items) { push @hits3, join('+', $items[$i][0], $items[$j][0], $items[$k][0]) if $items[$i][1]+$items[$j][1]+$items[$k][1] == 2214; } } }
        printf "; triples of roots (maj+min) summing to 2214: %s; any three triads summing to 2214: %s\n", (@hits ? join(' ', @hits) : 'none'), (@hits3 ? scalar(@hits3)." e.g. $hits3[0]" : 'none');
    }
}
# bass fixed at 48 (voicings counted up to transposition, lowest note C3): triads containing pc 0 as root, third or fifth
print "\nbass fixed at MIDI 48, other pitches in 49..84, sizes 3..6:\n";
my $sumFixed = 0;
for my $q (@qual) { my ($qn, $iv) = @$q; for my $root (0..11) { my @pcs = map { ($root + $_) % 12 } @$iv; next unless grep { $_ == 0 } @pcs; my $n = count_sets(\@pcs, 48, 84, 3, 6, 1); printf "  root %2d %s (pcs %s): %d\n", $root, $qn, join('/', @pcs), $n; $sumFixed += $n; } }
print "  sum over the six C-containing triads: $sumFixed\n";
print "\nmultisets (unison doublings allowed), range 48-84, sizes 3..6, root 0 and root 1:\n";
for my $root (0, 1) { for my $q (@qual) { my ($qn, $iv) = @$q; my @pcs = map { ($root + $_) % 12 } @$iv; printf "  root %d %s: %d\n", $root, $qn, count_multisets(\@pcs, 48, 84, 3, 6); } }
# factorization aid
print "\n2214 = ", join(' x ', (2,3,3,3,41)), "; 2214/3 = 738; 2214/6 = 369\n";
