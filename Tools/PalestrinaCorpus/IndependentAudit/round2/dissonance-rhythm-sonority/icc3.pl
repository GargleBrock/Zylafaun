#!/usr/bin/perl
# icc3.pl -- Finding 17: ICC under alternative quantity definitions read straight from slices.csv:
# shares by slice COUNT instead of ticks; major among major+minor only; biased sums of squares (divide by k and N).
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $D = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/dissonance-rhythm-sonority';
my (%mode, %work); open my $mf, '<', "$D/map.tsv" or die $!; while (<$mf>) { chomp; my ($f, $m, $w) = split /\t/; $mode{$f} = $m; $work{$f} = $w } close $mf;
my %ISMODE = map { $_ => 1 } qw(Dorian Mixolydian Aeolian Lydian Phrygian Ionian);
my %PC = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11); sub rootpc { my ($l, $acc) = $_[0] =~ /^([A-G])([#b]*)$/ or return undef; my $p = $PC{$l}; for (split //, $acc) { $p++ if $_ eq '#'; $p-- if $_ eq 'b' } return $p % 12 }
my %pf; open my $sf, '<', "$R/slices.csv" or die $!; my $h = <$sf>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my ($prevfile, $pe, $pcls, $proot) = ('', -1, '', '');
while (my $l = <$sf>) { chomp $l; my @f = split /,/, $l, -1; my ($file, $s, $d, $cls, $q, $root) = @f[ map { $ix{$_} } qw(File StartTick DurTicks Class Quality Root) ];
    my $p = $pf{$file} //= { nT=>0, nmaj=>0, nmin=>0, n=>0, tT=>0, tmaj=>0, tmin=>0, t=>0, rc=>0, fifth=>0 };
    $p->{n}++; $p->{t} += $d; if ($cls eq 'T') { $p->{nT}++; $p->{tT} += $d; if ($q eq 'maj') { $p->{nmaj}++; $p->{tmaj} += $d } elsif ($q eq 'min') { $p->{nmin}++; $p->{tmin} += $d } }
    if ($file eq $prevfile && $s == $pe && $pcls eq 'T' && $cls eq 'T' && $proot ne $root) { $p->{rc}++; my ($a, $b) = (rootpc($proot), rootpc($root)); my $iv = ($b - $a) % 12; $p->{fifth}++ if $iv == 5 || $iv == 7 }
    ($prevfile, $pe, $pcls, $proot) = ($file, $s + $d, $cls, $root) }
close $sf;
sub icc { my ($groups, $biased) = @_; my ($N, $k, $grand) = (0, 0, 0); for my $g (values %$groups) { $N += @$g; $k++; $grand += $_ for @$g } $grand /= $N;
    my ($ssb, $ssw, $sumn2) = (0, 0, 0); for my $g (values %$groups) { my $n = @$g; my $m = 0; $m += $_ for @$g; $m /= $n; $ssb += $n*($m-$grand)**2; $ssw += ($_-$m)**2 for @$g; $sumn2 += $n*$n }
    my ($msb, $msw) = $biased ? ($ssb/$k, $ssw/$N) : ($ssb/($k-1), $ssw/($N-$k)); my $n0 = ($N - $sumn2/$N)/($k-1); return ($msb-$msw)/($msb+($n0-1)*$msw) }
my %Q = (
    'major share of triad TICKS (baseline)' => sub { $_[0]{tT} > 0 ? 100*$_[0]{tmaj}/$_[0]{tT} : undef },
    'major share of triad SLICES (count)'   => sub { $_[0]{nT} > 0 ? 100*$_[0]{nmaj}/$_[0]{nT} : undef },
    'major among major+minor (ticks)'       => sub { $_[0]{tmaj}+$_[0]{tmin} > 0 ? 100*$_[0]{tmaj}/($_[0]{tmaj}+$_[0]{tmin}) : undef },
    'triad share of TICKS (baseline)'       => sub { 100*$_[0]{tT}/$_[0]{t} },
    'triad share of SLICES (count)'         => sub { 100*$_[0]{nT}/$_[0]{n} },
    '5th-class share (baseline)'            => sub { $_[0]{rc} > 0 ? 100*$_[0]{fifth}/$_[0]{rc} : undef },
);
for my $name (sort keys %Q) { my %g; for my $f (keys %pf) { next unless $ISMODE{$mode{$f}} && $work{$f} ne 'UNLABELLED'; my $v = $Q{$name}->($pf{$f}); push @{$g{$work{$f}}}, $v if defined $v }
    printf "%-42s ICC %.4f ; biased-SS variant %.4f\n", $name, icc(\%g, 0), icc(\%g, 1) }
