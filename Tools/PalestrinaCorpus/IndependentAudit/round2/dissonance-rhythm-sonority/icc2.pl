#!/usr/bin/perl
# icc2.pl -- Finding 17: more estimators for the within-Mass correlation: (1) values centred on their mode mean
# before the one-way ANOVA over works; (2) Pearson correlation over all ordered within-work pairs; (3) the five
# unlabelled movements attached to the largest Mass of their mode; (4) tick-weighted shares per movement.
use strict; use warnings;
my $D = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/dissonance-rhythm-sonority';
my (%mode, %work); open my $mf, '<', "$D/map.tsv" or die $!; while (<$mf>) { chomp; my ($f, $m, $w) = split /\t/; $mode{$f} = $m; $work{$f} = $w } close $mf;
my %pf; open my $pf, '<', "$D/perfile.tsv" or die $!; my $h = <$pf>; chomp $h; my @h = split /\t/, $h; while (<$pf>) { chomp; my @f = split /\t/; my %r; @r{@h} = @f; $pf{$r{File}} = \%r } close $pf;
my %ISMODE = map { $_ => 1 } qw(Dorian Mixolydian Aeolian Lydian Phrygian Ionian);
my @files = grep { $ISMODE{$mode{$_}} } sort keys %pf;
my @Q = (['major share', sub { $_[0]{T} > 0 ? 100*$_[0]{maj}/$_[0]{T} : undef }], ['triad share', sub { $_[0]{sound} > 0 ? 100*$_[0]{T}/$_[0]{sound} : undef }], ['5th-class', sub { $_[0]{rc} > 0 ? 100*$_[0]{fifth}/$_[0]{rc} : undef }]);
sub icc { my ($groups) = @_; my ($N, $k, $grand) = (0, 0, 0); for my $g (values %$groups) { $N += @$g; $k++; $grand += $_ for @$g } $grand /= $N;
    my ($ssb, $ssw, $sumn2) = (0, 0, 0); for my $g (values %$groups) { my $n = @$g; my $m = 0; $m += $_ for @$g; $m /= $n; $ssb += $n*($m-$grand)**2; $ssw += ($_-$m)**2 for @$g; $sumn2 += $n*$n }
    my $msb = $ssb/($k-1); my $msw = $ssw/($N-$k); my $n0 = ($N - $sumn2/$N)/($k-1); return ($msb-$msw)/($msb+($n0-1)*$msw) }
sub pearson_pairs { my ($groups) = @_; my (@x, @y); for my $g (values %$groups) { my $n = @$g; next if $n < 2; for my $i (0..$n-1) { for my $j (0..$n-1) { next if $i == $j; push @x, $g->[$i]; push @y, $g->[$j] } } }
    my $n = @x; my ($mx, $my) = (0, 0); $mx += $_ for @x; $my += $_ for @y; $mx /= $n; $my /= $n; my ($sxy, $sxx, $syy) = (0,0,0); for (0..$n-1) { $sxy += ($x[$_]-$mx)*($y[$_]-$my); $sxx += ($x[$_]-$mx)**2; $syy += ($y[$_]-$my)**2 } return $sxy/sqrt($sxx*$syy) }
# largest Mass per mode (by movement count) for assignment (3)
my %cnt; $cnt{$mode{$_}}{$work{$_}}++ for grep { $work{$_} ne 'UNLABELLED' } @files; my %big; for my $m (keys %cnt) { ($big{$m}) = sort { $cnt{$m}{$b} <=> $cnt{$m}{$a} } keys %{$cnt{$m}} }
for my $q (@Q) { my ($name, $fn) = @$q;
    my (%g_drop, %g_center, %g_big, %modemean, %modecnt);
    for my $f (@files) { my $v = $fn->($pf{$f}); next unless defined $v; $modemean{$mode{$f}} += $v; $modecnt{$mode{$f}}++ }
    $modemean{$_} /= $modecnt{$_} for keys %modemean;
    for my $f (@files) { my $v = $fn->($pf{$f}); next unless defined $v; my $w = $work{$f};
        if ($w ne 'UNLABELLED') { push @{$g_drop{$w}}, $v; push @{$g_center{$w}}, $v - $modemean{$mode{$f}} }
        push @{$g_big{$w eq 'UNLABELLED' ? $big{$mode{$f}} : $w}}, $v }
    printf "%-12s ANOVA dropped %.4f ; mode-centred %.4f ; five attached to largest Mass of mode %.4f ; pair-level Pearson %.4f ; pair-level Pearson mode-centred %.4f\n",
        $name, icc(\%g_drop), icc(\%g_center), icc(\%g_big), pearson_pairs(\%g_drop), pearson_pairs(\%g_center) }
print "largest Masses used for (3): ", join(' ; ', map { "$_ -> $big{$_}" } sort keys %big), "\n";
