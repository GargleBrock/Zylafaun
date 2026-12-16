#!/usr/bin/perl
# Round-2 verifier `sonority-vocabulary`. Findings 10 and 11: section 15.2, share of each figure's time by bass degree above the final.
# Final = (Pc - DegreeRelFinal) mod 12 from cadences.csv (constant within every movement); movements without a cadence row take the lowest pitch class of their last slice.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %BASE = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11);
sub midi { my $n = shift; my ($l, $acc, $oct) = $n =~ /^([A-G])([#b]*)(-?\d+)$/ or die "bad pitch '$n'";
    return 12 * ($oct + 1) + $BASE{$l} + ($acc =~ tr/#//) - ($acc =~ tr/b//); }
sub csvsplit { my $l = shift; my @f; push @f, defined $1 ? $1 : $2 while $l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g; pop @f if @f && $f[-1] eq '' && $l !~ /,$/; return @f; }

my %final;
{ open my $fh, '<', "$R/cadences.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
  while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1; $final{ $f[0] } = ($f[$ix{Pc}] - $f[$ix{DegreeRelFinal}]) % 12; } }
printf "movements with a final from cadences.csv: %d\n", scalar keys %final;

my @FIGS = ('4,7', '3,7', '5,7', '3,9', '3,10', '7');
my %want = map { $_ => 1 } @FIGS;
my (%deg, %degNoFallback, %tot, %totNoFallback, @buf, $cur, $noCad);
sub flush {
    return unless @buf;
    my $fin = $final{$cur}; my $fallback = 0;
    unless (defined $fin) { $fin = $buf[-1][0] % 12; $fallback = 1; $noCad++; print "   no cadence row: $cur, final taken from last slice bass = $fin\n"; }
    for (@buf) { my ($L, $du, $fig) = @$_; my $d = ($L % 12 - $fin) % 12;
        $deg{$fig}{$d} += $du; $tot{$fig} += $du;
        unless ($fallback) { $degNoFallback{$fig}{$d} += $du; $totNoFallback{$fig} += $du; } }
    @buf = ();
}
open my $fh, '<', "$R/slices.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1;
    my ($file, $du, $pitches) = @f[ $ix{File}, $ix{DurTicks}, $ix{Pitches} ];
    if (defined $cur && $file ne $cur) { flush() } $cur = $file;
    my @m = map { midi($_) } split / /, $pitches; my $L = $m[0]; for (@m) { $L = $_ if $_ < $L }
    my %iv; $iv{ ($_ - $L) % 12 } = 1 for @m; delete $iv{0}; my $fig = join ',', sort { $a <=> $b } keys %iv; $fig = '(none)' if $fig eq '';
    push @buf, [$L, $du, $fig]; }   # every figure, so the whole bass-degree file can be compared
flush();
printf "movements without a cadence row (fallback final): %d\n", $noCad // 0;

sub pct { my ($a, $b) = @_; $b ? 100 * $a / $b : 0 }
print "\n== Section 15.2 rows recomputed (percent of the figure's own time), all twelve degrees\n";
printf "%-6s %s | printed-9 sum | 0+5+7 exact | omitted 1 / 6 / 11\n", 'fig', join(' ', map { sprintf '%6d', $_ } 0..11);
for my $fig (@FIGS) { my @p = map { pct($deg{$fig}{$_} // 0, $tot{$fig}) } 0..11;
    my $printed = 0; $printed += $p[$_] for (0, 2, 3, 4, 5, 7, 8, 9, 10);
    printf "%-6s %s | %6.2f | %6.2f | %.2f / %.2f / %.2f\n", $fig, join(' ', map { sprintf '%6.2f', $_ } @p), $printed, $p[0] + $p[5] + $p[7], $p[1], $p[6], $p[11]; }
print "\n== Finding 10: degrees 0+5+7 for the two root-position triads\n";
for my $fig ('4,7', '3,7') { printf "%-4s cells to four decimals: degree 0 = %.4f, 5 = %.4f, 7 = %.4f\n", $fig, map { pct($deg{$fig}{$_} // 0, $tot{$fig}) } (0, 5, 7); }
{ my %inSlices; open my $sf, '<', "$R/slices.csv" or die; <$sf>; while (my $l = <$sf>) { my ($f) = split /,/, $l, 2; $inSlices{$f} = 1 }
  my @noCad = grep { !exists $final{$_} } sort keys %inSlices; printf "movements in slices.csv with no cadences.csv row: %d (%s)\n", scalar @noCad, join('; ', @noCad); }
for my $fig ('4,7', '3,7') { my @p = map { pct($deg{$fig}{$_} // 0, $tot{$fig}) } 0..11; my @q = map { pct($degNoFallback{$fig}{$_} // 0, $totNoFallback{$fig}) } 0..11;
    my $roundsum = sprintf('%.1f', $p[0]) + sprintf('%.1f', $p[5]) + sprintf('%.1f', $p[7]);
    printf "%-4s exact %.4f (ticks %d of %d); sum of the three rounded cells %.1f + %.1f + %.1f = %.1f; excluding the no-cadence movements %.4f\n",
        $fig, $p[0] + $p[5] + $p[7], ($deg{$fig}{0} // 0) + ($deg{$fig}{5} // 0) + ($deg{$fig}{7} // 0), $tot{$fig}, sprintf('%.1f', $p[0]), sprintf('%.1f', $p[5]), sprintf('%.1f', $p[7]), $roundsum, $q[0] + $q[5] + $q[7]; }

print "\n== sonority_census_by_bass_degree.csv against my recount (every figure)\n";
open my $bf, '<', "$R/sonority_census_by_bass_degree.csv" or die; my $bh = <$bf>; $bh =~ s/^\xEF\xBB\xBF//; chomp $bh; my @bh = split /,/, $bh; my %bix; $bix{$bh[$_]} = $_ for 0..$#bh;
my ($n, $mism, %fileTot, %fileDeg, %seen) = (0, 0);
while (my $l = <$bf>) { chomp $l; my @f = csvsplit($l); my $fig = $f[$bix{Figure}]; $fig = '(none)' if $fig eq '' || $fig =~ /none/; $n++;
    my $d = $f[$bix{BassDegreeRelFinal}]; my $t = $f[$bix{Ticks}]; $fileDeg{$fig}{$d} = $t; $fileTot{$fig} += $t; $seen{"$fig|$d"} = 1;
    $mism++ if $t != ($deg{$fig}{$d} // 0); }
my $mineNotInFile = 0; for my $fig (keys %deg) { for my $d (keys %{ $deg{$fig} }) { $mineNotInFile++ unless $seen{"$fig|$d"} } }
printf "file rows=%d; tick mismatches=%d; my (figure, degree) cells absent from the file=%d\n", $n, $mism, $mineNotInFile;
for my $fig ('4,7', '3,7') { printf "   file: %-4s 0+5+7 = %.4f%% of %d ticks; degree 1 = %.2f%%, 6 = %.2f%%, 11 = %.2f%%\n", $fig,
    pct(($fileDeg{$fig}{0} // 0) + ($fileDeg{$fig}{5} // 0) + ($fileDeg{$fig}{7} // 0), $fileTot{$fig}), $fileTot{$fig},
    pct($fileDeg{$fig}{1} // 0, $fileTot{$fig}), pct($fileDeg{$fig}{6} // 0, $fileTot{$fig}), pct($fileDeg{$fig}{11} // 0, $fileTot{$fig}); }
for my $fig ('3,10', '7') { printf "   file: %-4s degree 1 = %.2f%%, 6 = %.2f%%, 11 = %.2f%%  (omitted mass %.2f%%)\n", $fig,
    pct($fileDeg{$fig}{1} // 0, $fileTot{$fig}), pct($fileDeg{$fig}{6} // 0, $fileTot{$fig}), pct($fileDeg{$fig}{11} // 0, $fileTot{$fig}),
    pct(($fileDeg{$fig}{1} // 0) + ($fileDeg{$fig}{6} // 0) + ($fileDeg{$fig}{11} // 0), $fileTot{$fig}); }
