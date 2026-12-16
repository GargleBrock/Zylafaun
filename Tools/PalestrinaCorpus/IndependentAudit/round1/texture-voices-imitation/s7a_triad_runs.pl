#!/usr/bin/perl
# §7.1, §7.2 (window columns), §7.4 placement/harmonic rhythm — from triad_runs.csv + slices.csv
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'NA' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2; }
sub pctl { my ($p, @v) = @_; my @s = sort { $a <=> $b } @v; my $n = @s; return 'NA' unless $n;
  my $nr = $s[ (int($p*$n + 0.999999) - 1) ]; # nearest-rank
  my $x = $p*($n-1); my $lo = int($x); my $hi = $lo < $n-1 ? $lo+1 : $lo; my $li = $s[$lo] + ($x-$lo)*($s[$hi]-$s[$lo]); # linear
  return $nr == $li ? "$nr" : "$nr (nearest-rank) / $li (interpolated)"; }
sub mean { my $s = 0; $s += $_ for @_; return @_ ? $s/@_ : 'NA'; }
sub f { sprintf('%.3f', shift) }
sub p { sprintf('%.2f%%', 100*shift) }

# ---- slices: total sounding time, per-file extents
my (%fstart, %fend, %fticks); my ($tot, $ttick) = (0,0); my $nsl = 0;
open my $S, '<', "$res/slices.csv" or die $!;
my $h = <$S>;
while (<$S>) { chomp; tr/\r//d; next unless length; my @c = split /,/; my ($file,$st,$du,$cls) = @c[0,1,2,9];
  $nsl++; $tot += $du; $ttick += $du if $cls eq 'T'; $fticks{$file} += $du;
  $fstart{$file} = $st if !defined $fstart{$file} || $st < $fstart{$file};
  my $e = $st + $du; $fend{$file} = $e if !defined $fend{$file} || $e > $fend{$file}; }
close $S;
printf "slices: %d rows, %d files, total sounding ticks %d, T ticks %d (T share %s)\n", $nsl, scalar(keys %fticks), $tot, $ttick, p($ttick/$tot);
# does sounding time equal span (any silence inside movements)?
my $span = 0; $span += $fend{$_} - $fstart{$_} for keys %fend; printf "sum of movement spans %d; silence inside movements %d ticks\n", $span, $span - $tot;

# ---- triad_runs
open my $T, '<', "$res/triad_runs.csv" or die $!;
$h = <$T>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ tr/\r//d; my @hdr = split /,/, $h; my %ix; $ix{$hdr[$_]} = $_ for 0..$#hdr;
my @runs;
while (<$T>) { chomp; tr/\r//d; next unless length; my @c = split /,/; push @runs, \@c; }
close $T;
my $N = @runs; print "\nruns: $N\n";
my ($sumdur, $bad) = (0,0); my @dq;
for (@runs) { my $d = $_->[$ix{EndTick}] - $_->[$ix{StartTick}]; $sumdur += $d; $bad++ if $d != $_->[$ix{DurQuarters}]*192; push @dq, $_->[$ix{DurQuarters}]; }
printf "all runs: share of sounding time %s; rows where End-Start != DurQ*192: %d\n", p($sumdur/$tot), $bad;
printf "all runs: median DurQ %s, p90 %s, max %d\n", median(@dq), pctl(0.9,@dq), (sort { $b <=> $a } @dq)[0];

# IsBlock consistency
my ($blk8, $blkflag, $mismatch) = (0,0,0);
for (@runs) { my $b8 = $_->[$ix{DurQuarters}] >= 8 ? 1 : 0; my $bf = $_->[$ix{IsBlock}] eq 'True' ? 1 : 0; $blk8 += $b8; $blkflag += $bf; $mismatch++ if $b8 != $bf; }
print "IsBlock True: $blkflag; DurQ>=8: $blk8; mismatches: $mismatch\n";

my @blocks = grep { $_->[$ix{IsBlock}] eq 'True' } @runs;
my $nb = @blocks; my $bdur = 0; $bdur += $_->[$ix{EndTick}] - $_->[$ix{StartTick}] for @blocks;
my @bdq = map { $_->[$ix{DurQuarters}] } @blocks; my @bcc = map { $_->[$ix{ChordChanges}] } @blocks;
my %bfiles; $bfiles{$_->[0]}++ for @blocks;
printf "\nBLOCKS (breve): n %d, share %s, median DurQ %s, p90 %s, max %d, per movement %.2f (over 1319) / %.2f (over %d movements with a block), median ChordChanges %s, mean %.2f\n",
  $nb, p($bdur/$tot), median(@bdq), pctl(0.9,@bdq), (sort { $b <=> $a } @bdq)[0], $nb/1319, $nb/scalar(keys %bfiles), scalar(keys %bfiles), median(@bcc), mean(@bcc);
# semibreve bound
my @sb = grep { $_->[$ix{DurQuarters}] >= 4 } @runs; my $sbdur = 0; $sbdur += $_->[$ix{EndTick}] - $_->[$ix{StartTick}] for @sb;
my @sbdq = map { $_->[$ix{DurQuarters}] } @sb;
printf "semibreve-minimum runs: n %d, share %s, median DurQ %s\n", scalar(@sb), p($sbdur/$tot), median(@sbdq);

# ---- 7.4 placement
my (%pre, %fol, $near) = ((), (), 0);
for (@blocks) { $pre{$_->[$ix{PrecedeClass}]}++; $fol{$_->[$ix{FollowClass}]}++; $near++ if $_->[$ix{NearCadence}] eq 'True'; }
print "\nblocks PrecedeClass: ", join(', ', map { "$_=$pre{$_} (".p($pre{$_}/$nb).")" } sort keys %pre), "\n";
print "blocks FollowClass: ", join(', ', map { "$_=$fol{$_} (".p($fol{$_}/$nb).")" } sort keys %fol), "\n";
printf "blocks NearCadence True: %d of %d = %s\n", $near, $nb, p($near/$nb);
# also for all runs and semibreve runs
my $nearsb = grep { $_->[$ix{NearCadence}] eq 'True' } @sb; printf "semibreve runs NearCadence True: %d of %d = %s\n", $nearsb, scalar(@sb), p($nearsb/@sb);

# harmonic rhythm inside blocks
for my $def ('A: DurQ/(ChordChanges+1)', 'B: DurQ/DistinctRoots', 'C: DurQ/ChordChanges (changes>0 only)') {
  my @q; for (@blocks) { my ($d,$cc,$dr) = ($_->[$ix{DurQuarters}], $_->[$ix{ChordChanges}], $_->[$ix{DistinctRoots}]);
    if ($def =~ /^A/) { push @q, $d/($cc+1) } elsif ($def =~ /^B/) { push @q, $d/$dr if $dr>0 } else { push @q, $d/$cc if $cc>0 } }
  my $n = @q; my $band = grep { $_ >= 1 && $_ <= 2 } @q; my $bandx = grep { $_ >= 1 && $_ < 2 } @q; my $under = grep { $_ < 1 } @q;
  printf "harmonic rhythm def %s: n %d, median %.3f q/chord, in [1,2] %s, in [1,2) %s, under 1q %d\n", $def, $n, median(@q), p($band/$n), p($bandx/$n), $under; }

# ---- 7.2 windows
my @W = qw(AttackDensity MeanSimul Simul3Share MeanVoices);
sub winstats { my ($label, @set) = @_; my $n = @set; printf "\n%s: n = %d\n", $label, $n; return unless $n;
  for my $w (@W) { my @m = map { my $r = $_; mean(map { $r->[$ix{$_.$w}] } qw(Pre Dur Post)) } ();
    my ($mp,$md,$mo) = (mean(map { $_->[$ix{"Pre$w"}] } @set), mean(map { $_->[$ix{"Dur$w"}] } @set), mean(map { $_->[$ix{"Post$w"}] } @set));
    my $din = mean(map { $_->[$ix{"Dur$w"}] - $_->[$ix{"Pre$w"}] } @set); my $dout = mean(map { $_->[$ix{"Post$w"}] - $_->[$ix{"Dur$w"}] } @set);
    printf "  %-14s before %.4f  during %.4f  after %.4f   | per-block delta in %+.4f, out %+.4f | medians %s / %s / %s\n", $w, $mp, $md, $mo, $din, $dout,
      median(map { $_->[$ix{"Pre$w"}] } @set), median(map { $_->[$ix{"Dur$w"}] } @set), median(map { $_->[$ix{"Post$w"}] } @set); } }

my @full = grep { my $f = $_->[0]; $_->[$ix{StartTick}] - 1536 >= $fstart{$f} && $_->[$ix{EndTick}] + 1536 <= $fend{$f} } @blocks;
winstats('blocks with full 2-semibreve windows inside movement extent', @full);
my @full0 = grep { my $f = $_->[0]; $_->[$ix{StartTick}] - 1536 >= 0 && $_->[$ix{EndTick}] + 1536 <= $fend{$f} } @blocks;
printf "\n(alternative: windows inside [0, end]: n = %d)\n", scalar(@full0);
winstats('ALL blocks (partial windows included)', @blocks);
my @fullsb = grep { my $f = $_->[0]; $_->[$ix{StartTick}] - 1536 >= $fstart{$f} && $_->[$ix{EndTick}] + 1536 <= $fend{$f} } @sb;
winstats('semibreve-minimum runs with full windows (old-bound comparison 56.0 vs 39.3)', @fullsb);
