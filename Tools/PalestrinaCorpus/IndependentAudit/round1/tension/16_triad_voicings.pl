#!/usr/bin/perl
# Combinatorial check of "2,214 voicings across three roots": count sets of 3..6 distinct MIDI pitches within a range
# whose pitch-class set is exactly a given major or minor triad.
use strict; use warnings;
sub count_voicings {
    my ($lo, $hi, @pcs) = @_;
    my @pitches = grep { my $p = $_ % 12; grep { $_ == $p } @pcs } $lo..$hi;
    my $n = @pitches; my $total = 0; my %bySize;
    for my $mask (1 .. (1<<$n)-1) {
        my $size = 0; my %seen;
        for my $b (0..$n-1) { next unless $mask & (1<<$b); $size++; $seen{$pitches[$b] % 12} = 1; }
        next if $size < 3 || $size > 6; next unless scalar(keys %seen) == 3;
        $total++; $bySize{$size}++;
    }
    return ($total, \%bySize);
}
for my $range ([48,84],[48,83],[48,96]) {
    my ($lo,$hi) = @$range; my %perRoot;
    print "range $lo..$hi:\n";
    for my $root (0..11) {
        my ($maj) = count_voicings($lo,$hi,$root,($root+4)%12,($root+7)%12);
        my ($min) = count_voicings($lo,$hi,$root,($root+3)%12,($root+7)%12);
        $perRoot{$root} = [$maj,$min];
        printf "  root %2d: major %d minor %d both %d\n", $root, $maj, $min, $maj+$min;
    }
    # which triples of roots sum to 2214?
    my @hits;
    for my $a (0..11) { for my $b ($a..11) { for my $c ($b..11) { my $s = 0; $s += $perRoot{$_}[0]+$perRoot{$_}[1] for ($a,$b,$c); push @hits, "$a,$b,$c" if $s == 2214; } } }
    print "  root triples summing to 2214: ", (@hits ? join(' ; ', @hits) : 'none'), "\n";
}
