#!/usr/bin/perl
# dim.pl -- Findings 8, 9, 10, 11 from diminished_triads.csv: time totals (all / motet excluded / motet
# halved), the longest run, approach and departure classes under several interval readings.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = qr/\.mid$/;
open my $fh, '<', "$R/diminished_triads.csv" or die $!;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my ($n, $q, $q_x, $q_old, $qt) = (0,0,0,0,0); my (%qinv, %qinv_x, %qinv_old, %ninv); my $max = 0; my @long;
my (%la, %ua, %ld, %ud); my $near = 0; my $nmot = 0; my $slices = 0;
while (my $l = <$fh>) {
    chomp $l; $l =~ s/\r$//; next if $l eq '';
    my @f = split /,/, $l, -1; $n++;
    my ($file, $s, $e, $dq, $inv) = @f[ map { $ix{$_} } qw(File StartTick EndTick DurQuarters Inversion) ];
    my $mot = ($file =~ $MOTET) ? 1 : 0; $nmot += $mot;
    $q += $dq; $qt += ($e - $s)/192; $qinv{$inv} += $dq; $ninv{$inv}++; $slices += $f[$ix{Slices}];
    if ($mot) { $q_old += $dq/2; $qinv_old{$inv} += $dq/2 } else { $q_x += $dq; $qinv_x{$inv} += $dq; $q_old += $dq; $qinv_old{$inv} += $dq }
    $max = $dq if $dq > $max;
    push @long, join(' ', map { "$_=$f[$ix{$_}]" } qw(File Measure Beat BeatClass StartTick EndTick DurQuarters Slices RootPc Inversion BassName VoicesSounding Onset AttacksAtStart PrecedeClass FollowClass)) if $dq > 4;
    $la{$f[$ix{LowerApproach}]}++; $ua{$f[$ix{UpperApproach}]}++; $ld{$f[$ix{LowerDeparture}]}++; $ud{$f[$ix{UpperDeparture}]}++;
    $near++ if $f[$ix{NearCadence}] eq 'True';
}
close $fh;
printf "runs %d (motet %d) ; slices %d ; NearCadence True %d = %.2f%%\n", $n, $nmot, $slices, $near, 100*$near/$n;
printf "time: sum DurQuarters %.1f ; sum (End-Start)/192 %.1f ; motet excluded %.1f ; motet halved %.1f\n", $q, $qt, $q_x, $q_old;
for my $i (sort keys %qinv) { printf "  %-7s runs %d (%.2f%%) ; quarters %.1f (%.2f%%) ; motet excl %.1f (%.2f%%) ; motet halved %.1f (%.2f%%)\n",
    $i, $ninv{$i}, 100*$ninv{$i}/$n, $qinv{$i}, 100*$qinv{$i}/$q, $qinv_x{$i}, 100*$qinv_x{$i}/$q_x, $qinv_old{$i}, 100*$qinv_old{$i}/$q_old }
print "longest run: $max quarters ; runs longer than 4 quarters:\n"; print "  $_\n" for @long;

sub classify_app { my $v = shift; return $v if $v =~ /^[a-z]/; return 'held' if $v eq '0';
    my $a = abs($v); return $a <= 2 ? ($v > 0 ? 'step up' : 'step down') : $a <= 4 ? 'third' : "leap($v)" }
sub classify_dep { my $v = shift; return $v if $v =~ /^[a-z]/; return 'held' if $v eq '0';
    my $a = abs($v); return $a <= 2 ? ($v > 0 ? 'step up' : 'step down') : $a <= 4 ? 'third' : "leap($v)" }
for my $pair (['lower approach', \%la, \&classify_app], ['upper approach', \%ua, \&classify_app], ['lower departure', \%ld, \&classify_dep], ['upper departure', \%ud, \&classify_dep]) {
    my ($name, $t, $cf) = @$pair; my %c; my %leaps; my $leap = 0;
    for my $v (keys %$t) { my $k = $cf->($v); if ($k =~ /^leap/) { $leap += $t->{$v}; $leaps{$v} = $t->{$v}; $k = 'leap' } $c{$k} += $t->{$v} }
    print "$name: ", join('  ', map { sprintf("%s %.2f%% (%d)", $_, 100*$c{$_}/$n, $c{$_}) } sort { $c{$b} <=> $c{$a} } keys %c), "\n";
    print "   leaps by size: ", join(' ', map {"$_=$leaps{$_}"} sort { abs($a) <=> abs($b) || $a <=> $b } keys %leaps), "\n" if %leaps;
    my $stepsum = ($c{'step up'} // 0) + ($c{'step down'} // 0); printf "   steps combined %.2f%%\n", 100*$stepsum/$n;
}
# which leap subsets would print 0.3 (lower) and 0.2 (upper) on departure?
print "departure leap subsets, share of $n runs:\n";
my @subsets = (['|x|>=5 (every leap beyond a third)', sub { abs($_[0]) >= 5 }], ['4ths and 5ths only (|x| 5 or 7)', sub { abs($_[0]) == 5 || abs($_[0]) == 7 }],
    ['4ths only (|x|=5)', sub { abs($_[0]) == 5 }], ['5ths only (|x|=7)', sub { abs($_[0]) == 7 }], ['upward leaps only (x>=5)', sub { $_[0] >= 5 }],
    ['downward leaps only (x<=-5)', sub { $_[0] <= -5 }], ['|x|>=5 excluding octaves', sub { abs($_[0]) >= 5 && abs($_[0]) != 12 && abs($_[0]) != 8 }], ['|x|>=6', sub { abs($_[0]) >= 6 }]);
for my $sub (@subsets) { my ($nm, $test) = @$sub; my ($cl, $cu) = (0,0);
    for my $v (keys %ld) { next if $v =~ /^[a-z]/; $cl += $ld{$v} if $test->($v) } for my $v (keys %ud) { next if $v =~ /^[a-z]/; $cu += $ud{$v} if $test->($v) }
    printf "  %-40s lower %3d = %.3f%%   upper %3d = %.3f%%\n", $nm, $cl, 100*$cl/$n, $cu, 100*$cu/$n }
print "approach leaps (|x|>=5) + first-note, share of runs:\n";
for my $pair (['lower', \%la], ['upper', \%ua]) { my ($nm, $t) = @$pair; my ($leap, $oct, $first) = (0,0,0);
    for my $v (keys %$t) { if ($v eq 'first-note') { $first += $t->{$v} } elsif ($v !~ /^[a-z]/ && abs($v) >= 5) { $leap += $t->{$v}; $oct += $t->{$v} if abs($v) == 12 } }
    printf "  %s: leaps %d = %.3f%% (octaves %d) ; first-note %d = %.3f%%\n", $nm, $leap, 100*$leap/$n, $oct, $first, 100*$first/$n }
