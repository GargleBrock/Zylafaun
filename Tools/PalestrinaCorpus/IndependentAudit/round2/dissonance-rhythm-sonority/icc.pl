#!/usr/bin/perl
# icc.pl -- Findings 13, 17, 18, 24, 25(c): per-movement shares from perfile.tsv, mode and work from map.tsv.
use strict; use warnings;
my $D = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/dissonance-rhythm-sonority';
my (%mode, %work);
open my $mf, '<', "$D/map.tsv" or die $!; while (<$mf>) { chomp; my ($f, $m, $w) = split /\t/; $mode{$f} = $m; $work{$f} = $w } close $mf;
my %pf; open my $pf, '<', "$D/perfile.tsv" or die $!; my $h = <$pf>; chomp $h; my @h = split /\t/, $h;
while (<$pf>) { chomp; my @f = split /\t/; my %r; @r{@h} = @f; $pf{$r{File}} = \%r } close $pf;
my @MODES = qw(Dorian Mixolydian Aeolian Lydian Phrygian Ionian); my %ISMODE = map { $_ => 1 } @MODES;
my @files = sort keys %pf;
my $classified = grep { $ISMODE{$mode{$_}} } @files; my $withT = grep { $ISMODE{$mode{$_}} && $pf{$_}{T} > 0 } @files; my $withRC = grep { $ISMODE{$mode{$_}} && $pf{$_}{rc} > 0 } @files;
print "classified movements $classified ; with triad time $withT ; with a root change $withRC\n";
print "  no triad time: ", join(' ', grep { $pf{$_}{T} == 0 } @files), "\n";
print "  no root change: ", join(' ', grep { $pf{$_}{rc} == 0 } @files), "\n";
# per-movement quantities
sub maj { my $p = shift; $p->{T} > 0 ? 100*$p->{maj}/$p->{T} : undef }
sub tri { my $p = shift; $p->{sound} > 0 ? 100*$p->{T}/$p->{sound} : undef }
sub fif { my $p = shift; $p->{rc} > 0 ? 100*$p->{fifth}/$p->{rc} : undef }
sub minr { my $p = shift; $p->{T} > 0 ? 100*$p->{min}/$p->{T} : undef }
sub majall { my $p = shift; $p->{sound} > 0 ? 100*$p->{maj}/$p->{sound} : undef }

sub icc_anova { my ($groups, $n0mode) = @_; my ($N, $k, $grand) = (0, 0, 0);
    for my $g (values %$groups) { $N += @$g; $k++; $grand += $_ for @$g } $grand /= $N;
    my ($ssb, $ssw, $sumn2) = (0, 0, 0);
    for my $g (values %$groups) { my $n = @$g; my $m = 0; $m += $_ for @$g; $m /= $n; $ssb += $n*($m-$grand)**2; $ssw += ($_-$m)**2 for @$g; $sumn2 += $n*$n }
    my $msb = $ssb/($k-1); my $msw = $ssw/($N-$k);
    my $n0 = $n0mode eq 'mean' ? $N/$k : ($N - $sumn2/$N)/($k-1);
    return (($msb-$msw)/($msb+($n0-1)*$msw), $N, $k, $N/$k) }
sub icc_pairwise { my ($groups) = @_; my ($N, $grand) = (0, 0); for my $g (values %$groups) { $N += @$g; $grand += $_ for @$g } $grand /= $N;
    my $var = 0; for my $g (values %$groups) { $var += ($_-$grand)**2 for @$g } $var /= $N;
    my ($num, $pairs) = (0, 0); for my $g (values %$groups) { my $n = @$g; next if $n < 2; my $sum = 0; $sum += $_ - $grand for @$g; my $sq = 0; $sq += ($_-$grand)**2 for @$g; $num += $sum*$sum - $sq; $pairs += $n*($n-1) }
    return $num/($pairs*$var) }
sub groups { my ($qf, $filter, $workof) = @_; my %g; for my $f (@files) { next unless $filter->($f); my $v = $qf->($pf{$f}); next unless defined $v; push @{$g{$workof->($f)}}, $v } return \%g }
my %filters = (
    'classified, five unlabelled dropped' => sub { $ISMODE{$mode{$_[0]}} && $work{$_[0]} ne 'UNLABELLED' },
    'classified, five as one pseudo-work' => sub { $ISMODE{$mode{$_[0]}} },
    'all 1,319 movements, five as one pseudo-work' => sub { 1 },
    'classified, Masses only (motet dropped)' => sub { $ISMODE{$mode{$_[0]}} && $work{$_[0]} ne 'UNLABELLED' && $work{$_[0]} ne 'Motets' },
);
my $single = sub { my $f = shift; $work{$f} eq 'UNLABELLED' ? "single:$f" : $work{$f} };
my $wof = sub { $work{$_[0]} };
print "ICC (one-way ANOVA, unequal-size n0) for major share / triad share / 5th-class share:\n";
for my $fn (sort keys %filters) { my @v = map { my $q = $_; my ($icc, $N, $k, $mbar) = icc_anova(groups($q, $filters{$fn}, $wof), 'n0'); sprintf('%.4f (N=%d,k=%d)', $icc, $N, $k) } (\&maj, \&tri, \&fif); printf "  %-48s %s\n", $fn, join('  ', @v) }
{ my @v = map { my ($icc, $N, $k) = icc_anova(groups($_, $filters{'classified, five as one pseudo-work'}, $single), 'n0'); sprintf('%.4f (k=%d)', $icc, $k) } (\&maj, \&tri, \&fif); printf "  %-48s %s\n", 'classified, five as five singleton works', join('  ', @v) }
{ my @v = map { my ($icc) = icc_anova(groups($_, $filters{'classified, five unlabelled dropped'}, $wof), 'mean'); sprintf('%.4f', $icc) } (\&maj, \&tri, \&fif); printf "  %-48s %s\n", 'dropped, n0 = mean cluster size', join('  ', @v) }
{ my @v = map { sprintf('%.4f', icc_pairwise(groups($_, $filters{'classified, five unlabelled dropped'}, $wof))) } (\&maj, \&tri, \&fif); printf "  %-48s %s\n", 'dropped, pairwise (Fisher) estimator', join('  ', @v) }
{ my @v = map { my ($icc) = icc_anova(groups($_, $filters{'classified, five unlabelled dropped'}, $wof), 'n0'); sprintf('%.4f', $icc) } (\&minr, \&majall); printf "  %-48s minor share of triad time %s ; major share of sounding time %s\n", 'dropped, alternative quantities', @v }
# design effects under m-bar variants
for my $mbar (12.87, 12.9, 12.93) { printf "DEFF with m-bar %.2f and the PRINTED ICCs 0.668/0.289/0.119: %.3f / %.3f / %.3f\n", $mbar, map { 1 + ($mbar-1)*$_ } (0.668, 0.289, 0.119) }
my ($icc1) = icc_anova(groups(\&maj, $filters{'classified, five as one pseudo-work'}, $wof), 'n0'); my ($icc2) = icc_anova(groups(\&tri, $filters{'classified, five as one pseudo-work'}, $wof), 'n0'); my ($icc3) = icc_anova(groups(\&fif, $filters{'classified, five as one pseudo-work'}, $wof), 'n0');
printf "DEFF with m-bar 1313/102 = %.3f and my ICCs: %.3f / %.3f / %.3f\n", 1313/102, map { 1 + (1313/102 - 1)*$_ } ($icc1, $icc2, $icc3);

# per-mode means and standard errors
my @DEFFp = (8.97, 4.45, 2.42); my @DEFFm = map { 1 + (1313/102 - 1)*$_ } ($icc1, $icc2, $icc3);
my @Q = (['major share', \&maj], ['triad share', \&tri], ['5th-class', \&fif]);
my (%vals, %wk);
for my $f (@files) { my $m = $mode{$f}; next unless $ISMODE{$m}; for my $qi (0..2) { my $v = $Q[$qi][1]->($pf{$f}); next unless defined $v; push @{$vals{$m}[$qi]}, [$v, $work{$f}] } }
my @pooledSD; for my $qi (0..2) { my ($ss, $n, $k) = (0, 0, 0); for my $m (@MODES) { my @x = map { $_->[0] } @{$vals{$m}[$qi]}; my $mean = 0; $mean += $_ for @x; $mean /= @x; $ss += ($_-$mean)**2 for @x; $n += @x; $k++ } $pooledSD[$qi] = [ sqrt($ss/($n-$k)), sqrt($ss/$n) ] }
printf "pooled within-mode SD (df N-6 / N): %s\n", join('  ', map { sprintf('%.3f / %.3f', @{$pooledSD[$_]}) } 0..2);
print "mode  n  works | mean | SE readings: A = sqrt(printed DEFF) x pooled SD / sqrt(n) ; B = sqrt(printed DEFF) x own SD / sqrt(n) ; C = cluster-robust by work ; D = sqrt(my DEFF) x pooled SD / sqrt(n) ; E = plain SD/sqrt(n) | tick-pooled share\n";
my %pool; for my $f (@files) { my $m = $mode{$f}; next unless $ISMODE{$m}; my $p = $pf{$f}; $pool{$m}{$_} += $p->{$_} for qw(sound T maj rc fifth) }
for my $m (@MODES) { my @out;
    for my $qi (0..2) { my @x = @{$vals{$m}[$qi]}; my $n = @x; my $mean = 0; $mean += $_->[0] for @x; $mean /= $n; my $ss = 0; $ss += ($_->[0]-$mean)**2 for @x; my $sd = sqrt($ss/($n-1));
        my %w; for (@x) { push @{$w{$_->[1]}}, $_->[0] } my $k = keys %w; my $cr = 0; for my $g (values %w) { my $s = 0; $s += $_ - $mean for @$g; $cr += $s*$s } $cr = sqrt($cr)/$n * sqrt($k/($k-1));
        my $A = sqrt($DEFFp[$qi]) * $pooledSD[$qi][0] / sqrt($n); my $B = sqrt($DEFFp[$qi]) * $sd / sqrt($n); my $Dd = sqrt($DEFFm[$qi]) * $pooledSD[$qi][0] / sqrt($n); my $E = $sd/sqrt($n);
        my $tp = $qi == 0 ? 100*$pool{$m}{maj}/$pool{$m}{T} : $qi == 1 ? 100*$pool{$m}{T}/$pool{$m}{sound} : 100*$pool{$m}{fifth}/$pool{$m}{rc};
        push @out, sprintf('%s: n=%d k=%d mean %.2f A %.2f B %.2f C %.2f D %.2f E %.2f pooled %.2f', $Q[$qi][0], $n, $k, $mean, $A, $B, $cr, $Dd, $E, $tp) }
    print "$m\n  ", join("\n  ", @out), "\n" }
# families
my %FAM = (Lydian=>'major-leaning', Mixolydian=>'major-leaning', Ionian=>'major-leaning', Dorian=>'minor-leaning', Phrygian=>'minor-leaning', Aeolian=>'minor-leaning');
my %fam; for my $m (@MODES) { push @{$fam{$FAM{$m}}}, @{$vals{$m}[0]} }
for my $fn (sort keys %fam) { my @x = @{$fam{$fn}}; my $n = @x; my $mean = 0; $mean += $_->[0] for @x; $mean /= $n; my %w; $w{$_->[1]}++ for @x; my $k = keys %w;
    my %g; for (@x) { push @{$g{$_->[1]}}, $_->[0] } my $cr = 0; for my $gg (values %g) { my $s = 0; $s += $_ - $mean for @$gg; $cr += $s*$s } $cr = sqrt($cr)/$n*sqrt($k/($k-1));
    printf "%s: n=%d works=%d mean %.2f ; SE A %.2f ; cluster-robust %.2f\n", $fn, $n, $k, $mean, sqrt($DEFFp[0])*$pooledSD[0][0]/sqrt($n), $cr }
# per-work major share distribution (ticks pooled within the work) -- finding 24
my %wp; for my $f (@files) { next unless $work{$f} ne 'UNLABELLED'; $wp{$work{$f}}{maj} += $pf{$f}{maj}; $wp{$work{$f}}{T} += $pf{$f}{T} }
my @ws = sort { $a->[1] <=> $b->[1] } map { [$_, 100*$wp{$_}{maj}/$wp{$_}{T}] } grep { $wp{$_}{T} > 0 } keys %wp; my $nw = @ws;
printf "per-work major share (ticks pooled), %d works: min %.1f (%s) max %.1f (%s)\n", $nw, $ws[0][1], $ws[0][0], $ws[-1][1], $ws[-1][0];
for my $p (0.1, 0.5, 0.8, 0.9) { my $pos = $p*($nw-1); my $i = int($pos); my $v = $ws[$i][1] + ($pos-$i)*(($ws[$i+1][1] // $ws[$i][1]) - $ws[$i][1]); printf "  p%d = %.1f\n", 100*$p, $v }
for my $w (grep { /Papae Marcelli|Nigra sum/ } map { $_->[0] } @ws) { my ($i) = grep { $ws[$_][0] eq $w } 0..$#ws; printf "  %s today %.1f%%, rank %d of %d (%.0f%% of works below)\n", $w, $ws[$i][1], $i+1, $nw, 100*$i/($nw-1) }
for my $v (73.4, 38.6) { my $below = grep { $_->[1] < $v } @ws; printf "  the old-corpus value %.1f: %d of %d works lie below it (percentile %.0f)\n", $v, $below, $nw, 100*$below/$nw }
my $spread = $ws[-1][1] - $ws[0][1]; printf "  spread %.1f points\n", $spread;
