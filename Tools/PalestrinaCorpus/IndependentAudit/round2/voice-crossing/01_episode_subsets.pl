#!/usr/bin/perl
# Round 2 verifier `voice-crossing`: Findings 1, 2, 3 (partial), 8 (partial) from
# crossing_episodes.csv alone. Brute-force every plausible subset for the printed
# differently-named trio (median 3q / p90 12q / 18.6% longer than a breve).
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = qr/Sicut_cervus/;

sub read_csv {
    my ($path) = @_;
    open my $fh, '<', $path or die "$path: $!";
    my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr;
    my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    my @rows;
    while (my $l = <$fh>) { $l =~ s/\r?\n$//; my @a = split /,/, $l, -1; push @rows, \@a; }
    close $fh;
    return (\%ix, \@rows);
}

my ($ix, $rows) = read_csv("$R/crossing_episodes.csv");
printf "episodes rows: %d\n", scalar @$rows;

# ---- statistics helpers -------------------------------------------------
sub median_info {
    my @s = sort { $a <=> $b } @_;
    my $n = @s; return (undef) unless $n;
    if ($n % 2) { return ($s[($n-1)/2], $s[($n-1)/2]); }
    return ($s[$n/2-1], $s[$n/2]);
}
sub p90_variants {
    my @s = sort { $a <=> $b } @_;
    my $n = @s;
    # nearest rank: ceil(0.9 n)
    my $nr = $s[ int(0.9*$n + 0.999999) - 1 ];
    # R type 7 (linear interpolation, Excel PERCENTILE.INC)
    my $h = 0.9*($n-1); my $lo = int($h); my $fr = $h-$lo;
    my $t7 = $s[$lo] + ($lo+1 <= $n-1 ? $fr*($s[$lo+1]-$s[$lo]) : 0);
    # R type 6 (Excel PERCENTILE.EXC)
    my $h6 = 0.9*($n+1) - 1; my $lo6 = int($h6); my $fr6 = $h6-$lo6;
    my $t6 = $lo6+1 <= $n-1 ? $s[$lo6] + $fr6*($s[$lo6+1]-$s[$lo6]) : $s[$n-1];
    # floor rank
    my $fl = $s[ int(0.9*$n) - 1 ];
    return ($nr, $t7, $t6, $fl);
}
sub stats {
    my ($label, $list) = @_;   # list of [DurTicks, DurQuarters]
    my $n = @$list;
    unless ($n) { printf "%-60s n=0\n", $label; return; }
    my @q = map { $_->[1] } @$list;
    my @t = map { $_->[0] } @$list;
    my ($m1, $m2) = median_info(@q);
    my ($nr, $t7, $t6, $fl) = p90_variants(@q);
    my $gt  = grep { $_ > 1536 } @t;
    my $ge  = grep { $_ >= 1536 } @t;
    my $gtq = grep { $_ > 8 } @q;
    my $geq = grep { $_ >= 8 } @q;
    my $mean = 0; $mean += $_ for @q; $mean /= $n;
    my $hit = ($m1 == 3 || $m2 == 3) && (abs($nr-12) < 0.5 || abs($t7-12) < 0.5)
              && (abs(100*$gt/$n - 18.6) < 0.06 || abs(100*$ge/$n - 18.6) < 0.06) ? '  <<< TRIO MATCH' : '';
    my $flag = (abs(100*$gt/$n - 18.6) < 0.06 || abs(100*$ge/$n - 18.6) < 0.06) ? ' [18.6 hit]' : '';
    $flag .= ($m1 == 3 && $m2 == 3) ? ' [med3 hit]' : '';
    $flag .= (abs($nr-12) < 0.5 || abs($t7-12) < 0.5 || abs($t6-12) < 0.5) ? ' [p90=12 hit]' : '';
    printf "%-60s n=%6d med=%s/%s mean=%.2f p90 nr=%g t7=%.2f t6=%.2f fl=%g  >breve %.2f%% (%d)  >=breve %.2f%% (%d)  >8q %d >=8q %d%s%s\n",
        $label, $n, $m1, $m2, $mean, $nr, $t7, $t6, $fl, 100*$gt/$n, $gt, 100*$ge/$n, $ge, $gtq, $geq, $flag, $hit;
}

my $iF = $ix->{File}; my $iK = $ix->{PairKind}; my $iC = $ix->{PairClass}; my $iE = $ix->{EqualNamed};
my $iT = $ix->{DurTicks}; my $iQ = $ix->{DurQuarters}; my $iU = $ix->{UpperScoreIndex}; my $iL = $ix->{LowerScoreIndex};
my $iEn = $ix->{Entry}; my $iEx = $ix->{Exit}; my $iS = $ix->{ExitState};

# census of categorical columns
for my $c (qw(PairKind PairClass EqualNamed Entry Exit ExitState Station NearLowerEntry NearUpperEntry)) {
    my %h; $h{$_->[$ix->{$c}]}++ for @$rows;
    print "$c: ", join(', ', map { "$_=$h{$_}" } sort keys %h), "\n";
}
# PairKind adjacent vs ScoreIndex difference 1
my ($agree, $dis) = (0,0);
for (@$rows) { my $d = abs($_->[$iU]-$_->[$iL]); my $adj = $_->[$iK] eq 'adjacent'; (($d==1) == $adj) ? $agree++ : $dis++; }
print "PairKind==adjacent vs |ScoreIndex diff|==1: agree $agree disagree $dis\n";
# DurTicks vs DurQuarters consistency
my $bad = 0; for (@$rows) { $bad++ if abs($_->[$iT]/192 - $_->[$iQ]) > 0.01; } print "DurTicks/192 != DurQuarters: $bad rows\n";

print "\n==== DURATION STATISTICS BY SUBSET (quarters; >breve by ticks) ====\n";
my @sub;
my @kinds = ('*', 'adjacent', 'non-adjacent');
my @eqs   = ('*', 'False', 'True');
my %classes; $classes{$_->[$iC]}++ for @$rows;
my @cls   = ('*', sort keys %classes);
for my $k (@kinds) { for my $e (@eqs) { for my $c (@cls) {
    for my $mot ('with motet', 'without motet') {
        my @l = grep { ($k eq '*' || $_->[$iK] eq $k) && ($e eq '*' || $_->[$iE] eq $e) && ($c eq '*' || $_->[$iC] eq $c)
                       && ($mot eq 'with motet' || $_->[$iF] !~ $MOTET) } @$rows;
        next unless @l;
        stats("kind=$k eq=$e class=$c $mot", [ map { [$_->[$iT], $_->[$iQ]] } @l ]);
    }
}}}

print "\n==== 'differently-named' read as PairClass != internal/internal (adjacent) ====\n";
stats("adjacent, class ne internal/internal", [ map { [$_->[$iT], $_->[$iQ]] } grep { $_->[$iK] eq 'adjacent' && $_->[$iC] ne 'internal/internal' } @$rows ]);
stats("adjacent, class eq internal/internal", [ map { [$_->[$iT], $_->[$iQ]] } grep { $_->[$iK] eq 'adjacent' && $_->[$iC] eq 'internal/internal' } @$rows ]);

print "\n==== by Entry / Exit / ExitState subsets, adjacent differently-named ====\n";
for my $col ($iEn, $iEx, $iS) {
    my %h; push @{$h{$_->[$col]}}, $_ for grep { $_->[$iK] eq 'adjacent' && $_->[$iE] eq 'False' } @$rows;
    stats("adj False col$col=$_", [ map { [$_->[$iT], $_->[$iQ]] } @{$h{$_}} ]) for sort keys %h;
}

print "\n==== Finding 1 extra readings: differently-named adjacent ====\n";
my @dn = grep { $_->[$iK] eq 'adjacent' && $_->[$iE] eq 'False' } @$rows;
my @q = sort { $a <=> $b } map { $_->[$iQ] } @dn;
my $n = @q;
my %cnt; $cnt{$_}++ for @q;
print "distribution of DurQuarters (differently-named adjacent, n=$n):\n";
my $cum = 0; for (sort { $a <=> $b } keys %cnt) { $cum += $cnt{$_}; printf "  %6s  %5d  cum %.2f%%\n", $_, $cnt{$_}, 100*$cum/$n; last if $_ > 20; }
my $gt4 = grep { $_ > 4 } @q; my $gt6 = grep { $_ > 6 } @q; my $gt8 = grep { $_ > 8 } @q; my $gt12 = grep { $_ > 12 } @q; my $gt16 = grep { $_ > 16 } @q;
printf "share >4q %.2f  >6q %.2f  >8q %.2f  >12q %.2f  >16q %.2f\n", map { 100*$_/$n } $gt4, $gt6, $gt8, $gt12, $gt16;
# time-weighted median / p90
my $tot = 0; $tot += $_ for @q; my $acc = 0; my ($tm, $tp) = (undef, undef);
for (@q) { $acc += $_; $tm = $_ if !defined $tm && $acc >= $tot/2; $tp = $_ if !defined $tp && $acc >= 0.9*$tot; }
printf "time-weighted median %g, time-weighted p90 %g; share of crossed TIME in episodes > breve %.2f%%\n", $tm, $tp, 100*(eval { my $s=0; $s += $_ for grep { $_ > 8 } @q; $s })/$tot;
# per-movement medians: median of medians, mean of medians
my %bym; push @{$bym{$_->[$iF]}}, $_->[$iQ] for @dn;
my @meds; for (keys %bym) { my ($a1,$a2) = median_info(@{$bym{$_}}); push @meds, ($a1+$a2)/2; }
my ($mm1,$mm2) = median_info(@meds); printf "per-movement medians: median of medians %g/%g over %d movements\n", $mm1, $mm2, scalar @meds;
# per-movement share > breve, averaged
my $sum = 0; my $nm = 0; for (keys %bym) { my @l = @{$bym{$_}}; my $g = grep { $_ > 8 } @l; $sum += $g/@l; $nm++; } printf "mean of per-movement share > breve: %.2f%%\n", 100*$sum/$nm;

print "\n==== Finding 2: longer than a breve, adjacent ====\n";
my @adj = grep { $_->[$iK] eq 'adjacent' } @$rows;
my $c_gt = grep { $_->[$iT] > 1536 } @adj; my $c_ge = grep { $_->[$iT] >= 1536 } @adj; my $c_eq = grep { $_->[$iT] == 1536 } @adj;
printf "adjacent: >1536 %d, >=1536 %d, ==1536 %d, total %d\n", $c_gt, $c_ge, $c_eq, scalar @adj;
my @madj = grep { $_->[$iF] =~ $MOTET } @adj;
my $m_gt = grep { $_->[$iT] > 1536 } @madj; my $m_gt2 = grep { $_->[$iT] > 3072 } @madj; my $m_gth = grep { $_->[$iT] > 768 } @madj;
printf "motet adjacent episodes %d: >1536 %d, >3072 (old frame halved?) %d, >768 (old frame doubled?) %d\n", scalar @madj, $m_gt, $m_gt2, $m_gth;
printf "without motet: >1536 %d\n", $c_gt - $m_gt;
printf "all kinds >1536 %d; >=1536 %d\n", scalar(grep { $_->[$iT] > 1536 } @$rows), scalar(grep { $_->[$iT] >= 1536 } @$rows);
# in quarters with rounding?
printf "adjacent DurQuarters > 8: %d ; > 8.0 after rounding to int: %d\n", scalar(grep { $_->[$iQ] > 8 } @adj), scalar(grep { int($_->[$iQ]+0.5) > 8 } @adj);
print "motet adjacent episodes (DurTicks, Entry, Exit, ExitState):\n";
printf "  m%s t%s dur=%s %s/%s/%s %s-%s\n", $_->[$ix->{Measure}], $_->[$ix->{StartTick}], $_->[$iT], $_->[$iEn], $_->[$iEx], $_->[$iS], $_->[$ix->{UpperVoice}], $_->[$ix->{LowerVoice}] for @madj;

print "\n==== Finding 3: entry / exit counts, adjacent ====\n";
for my $col ('Entry', 'Exit', 'ExitState') {
    my %h; $h{$_->[$ix->{$col}]}++ for @adj;
    my %hm; $hm{$_->[$ix->{$col}]}++ for @madj;
    print "$col: ", join(', ', map { sprintf "%s=%d (motet %d)", $_, $h{$_}, $hm{$_}//0 } sort keys %h), "\n";
}
print "Entry x Exit (adjacent):\n";
my %ee; $ee{"$_->[$iEn] / $_->[$iEx]"}++ for @adj; printf "  %-28s %d\n", $_, $ee{$_} for sort keys %ee;

print "\n==== Finding 8 (score frame): episodes with outer-top above... i.e. class outer-top/outer-bottom ====\n";
my @oo = grep { $_->[$iC] eq 'outer-top/outer-bottom' } @$rows; printf "outer-top/outer-bottom episodes: %d\n", scalar @oo;
printf "  %s m%s dur=%s kind=%s %s/%s\n", $_->[$iF], $_->[$ix->{Measure}], $_->[$iT], $_->[$iK], $_->[$ix->{UpperVoice}], $_->[$ix->{LowerVoice}] for @oo;
