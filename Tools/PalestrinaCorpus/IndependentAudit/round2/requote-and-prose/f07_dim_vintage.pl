#!/usr/bin/perl
# Finding 7: diminished-triad time by inversion from slices.csv, split kern / motet, with an estimate of
# the pre-2026-10-24 frame (the motet's ticks were half their present value before the re-read).
use strict; use warnings;
my $f = shift or die "usage: f07_dim_vintage.pl slices.csv\n";
open my $in, '<', $f or die "$f: $!";
my $hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my (%dim, %tri);
while (<$in>) {
    s/\r?\n$//; next unless length; my @v = split /,/, $_, -1;
    my ($file, $dur, $class, $qual, $inv) = map { $v[$ix{$_}] } qw(File DurTicks Class Quality Inversion);
    next unless $class eq 'T';
    my $g = $file =~ /Sicut_cervus/ ? 'motet' : 'kern';
    $tri{$g} += $dur;
    $dim{$g}{$inv} += $dur if $qual eq 'dim';
}
for my $g ('kern', 'motet') {
    my $tot = 0; $tot += $_ for values %{$dim{$g}};
    printf "%-6s triad %.1f q; diminished %.1f q; by inversion: %s\n", $g, $tri{$g}/192, $tot/192,
        join(', ', map { sprintf "%s %.1f q (%.2f%%)", $_, $dim{$g}{$_}/192, 100*$dim{$g}{$_}/$tot } sort keys %{$dim{$g}});
}
for my $w (1, 0.5) {
    my (%d, $tot); $tot = 0;
    for my $inv (keys %{$dim{kern}}) { $d{$inv} = ($dim{kern}{$inv} // 0) + $w * ($dim{motet}{$inv} // 0); $tot += $d{$inv} }
    printf "combined, motet weighted %g: diminished %.1f q; first inversion %.1f q = %.2f%%\n", $w, $tot/192, $d{first}/192, 100*$d{first}/$tot;
}
