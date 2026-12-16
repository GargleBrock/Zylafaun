#!/usr/bin/perl
# v05_imitation.pl - Findings 1 (imitation counts), 14, 15, 16, 17, 18, 19, 20
use strict; use warnings;
my $dir = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = 'Palestrina_Curated_MIDI\Motets\Sicut_cervus_and_Sitivit_anima_mea.mid';
sub med { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }
sub pct { my ($p, @v) = @_; my @s = sort { $a <=> $b } @v; return $s[int($p*(@s-1)+0.5)]; }

# ---------- phrases
my ($nphr, $nphr5) = (0,0);
open my $P, '<', "$dir/phrases.csv" or die; my $h = <$P>;
while (my $l = <$P>) { $l =~ s/\r?\n$//; my @c = split /,/, $l; $nphr++; $nphr5++ if $c[6] >= 5; }
close $P;
printf "phrases %d; with >= 5 notes %d (doc 43,753)\n", $nphr, $nphr5;

# ---------- imitation entries
my (%clu, %clusterval, $nent, $nmotet_ent, $npart_motet);
open my $E, '<', "$dir/imitation_entries.csv" or die; $h = <$E>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @H = split /,/, $h; my %ix; $ix{$H[$_]} = $_ for 0..$#H;
my $order = 0;
while (my $l = <$E>) {
    $l =~ s/\r?\n$//; my @c = split /,/, $l, -1;
    $nent++; $nmotet_ent++ if $c[0] eq $MOTET;
    my $cl = $c[$ix{Cluster}]; $clusterval{ $cl =~ /^-/ ? 'negative' : 'nonneg' }++;
    next if $cl =~ /^-/ || $cl eq '';
    push @{$clu{$c[0]}{$cl}}, { tick => $c[$ix{Tick}], rank => $c[$ix{Rank}], pitch => $c[$ix{Pitch}], head => [split ' ', $c[$ix{Head}]], durs => [split ' ', $c[$ix{HeadDurs}]], voice => $c[$ix{Voice}], ord => $order++, headstr => $c[$ix{Head}], durstr => $c[$ix{HeadDurs}] };
}
close $E;
printf "entries %d; Cluster values: %s; motet entries %d\n", $nent, join(', ', map {"$_=$clusterval{$_}"} sort keys %clusterval), $nmotet_ent;
my ($npoints, $npart, $singletons, %lag, @lags, @sizes, %movs) = (0,0,0);
my (%rhythm, %order_cnt, %order_cnt_rankties, %order_strict, %order_pitch, %rulefail);
my ($maxgap, $maxspan, $gap_over_64q) = (0, 0, 0);
my %points_by_cluster_size;
for my $f (sort keys %clu) {
    for my $cl (keys %{$clu{$f}}) {
        my @e = sort { $a->{tick} <=> $b->{tick} || $a->{ord} <=> $b->{ord} } @{$clu{$f}{$cl}};
        if (@e < 2) { $singletons++; next; }
        $npoints++; $npart += @e; $npart_motet += @e if $f eq $MOTET; push @sizes, scalar @e; $movs{$f} = 1;
        my $span = $e[-1]{tick} - $e[0]{tick}; $maxspan = $span if $span > $maxspan;
        for my $i (1..$#e) {
            my $lag = ($e[$i]{tick} - $e[$i-1]{tick}) / 192; $lag{$lag}++; push @lags, $lag;
            $maxgap = $lag if $lag > $maxgap; $gap_over_64q++ if $lag > 64;
            # rhythm preserved (successive pairs)
            my ($d1, $d2) = ($e[$i-1]{durs}, $e[$i]{durs});
            for my $k (2, 3, 4) {
                my $n = $k; $n = @$d1 if @$d1 < $n; $n = @$d2 if @$d2 < $n;
                my $ok = (@$d1 >= $k || @$d2 >= $k || @$d1 == @$d2) ? 1 : 0; # compare what both carry
                my $same = 1; for my $j (0..$n-1) { $same = 0 if $d1->[$j] != $d2->[$j]; } $same = 0 if $k == 4 && @$d1 != @$d2;
                $rhythm{"successive_first$k"}[0] += $same; $rhythm{"successive_first$k"}[1]++;
            }
            # proportional (same ratios) on first 3
            { my $n = 3; $n = @$d1 if @$d1 < $n; $n = @$d2 if @$d2 < $n; my $same = 1; for my $j (1..$n-1) { $same = 0 if abs($d1->[$j]/$d1->[0] - $d2->[$j]/$d2->[0]) > 1e-9; } $rhythm{successive_first3_proportional}[0] += $same; $rhythm{successive_first3_proportional}[1]++; }
            # versus first entry of the point
            my $d0 = $e[0]{durs};
            for my $k (3, 4) { my $n = $k; $n = @$d0 if @$d0 < $n; $n = @$d2 if @$d2 < $n; my $same = 1; for my $j (0..$n-1) { $same = 0 if $d0->[$j] != $d2->[$j]; } $same = 0 if $k == 4 && @$d0 != @$d2; $rhythm{"vs_first_entry_first$k"}[0] += $same; $rhythm{"vs_first_entry_first$k"}[1]++; }
        }
        # entry order by rank, ties in file order (non-strict and strict)
        my @r = map { $_->{rank} } @e;
        my ($desc, $asc, $sdesc, $sasc) = (1,1,1,1);
        for my $i (1..$#r) { $desc = 0 if $r[$i] < $r[$i-1]; $asc = 0 if $r[$i] > $r[$i-1]; $sdesc = 0 if $r[$i] <= $r[$i-1]; $sasc = 0 if $r[$i] >= $r[$i-1]; }
        my $allsame = (grep { $_ != $r[0] } @r) ? 0 : 1;
        $order_cnt{ $allsame ? 'single-voice' : ($desc && $asc) ? 'both?' : $desc ? 'descending' : $asc ? 'ascending' : 'mixed' }++;
        $order_strict{ $sdesc ? 'descending' : $sasc ? 'ascending' : 'mixed' }++;
        # ties ordered by rank (top first) instead of file order
        my @e2 = sort { $a->{tick} <=> $b->{tick} || $a->{rank} <=> $b->{rank} } @e; my @r2 = map { $_->{rank} } @e2; my ($d2, $a2) = (1,1);
        for my $i (1..$#r2) { $d2 = 0 if $r2[$i] < $r2[$i-1]; $a2 = 0 if $r2[$i] > $r2[$i-1]; }
        $order_cnt_rankties{ $allsame ? 'single-voice' : $d2 ? 'descending' : $a2 ? 'ascending' : 'mixed' }++;
        # by pitch (non-strict)
        my @p = map { $_->{pitch} } @e; my ($pd, $pa) = (1,1); for my $i (1..$#p) { $pd = 0 if $p[$i] > $p[$i-1]; $pa = 0 if $p[$i] < $p[$i-1]; }
        $order_pitch{ ($pd && $pa) ? 'level' : $pd ? 'descending' : $pa ? 'ascending' : 'mixed' }++;
        # detector rule: first four intervals match an earlier entry in direction and within one semitone
        my %fail_here;
        for my $i (1..$#e) {
            my $hb = $e[$i]{head};
            for my $variant (qw(earlier_dir_strict0 earlier_dir_zero_wild earlier_nodir any_other_dir_strict0 any_other_within_8bars_dir_strict0 earlier_first3_dir_strict0 earlier_within_8bars_dir_strict0)) {
                $rulefail{$variant}{entries} //= 0; $rulefail{$variant}{points} //= 0;
                my @cands = ($variant =~ /^any_other/) ? (grep { $_ != $i } 0..$#e) : (0..$i-1);
                @cands = grep { abs($e[$i]{tick} - $e[$_]{tick}) <= 12288 } @cands if $variant =~ /within_8bars/;
                my $nint = ($variant =~ /first3/) ? 3 : 4;
                my $matched = 0;
                for my $j (@cands) {
                    my $ha = $e[$j]{head}; my $ok = 1;
                    for my $k (0..$nint-1) {
                        my ($x, $y) = ($ha->[$k], $hb->[$k]);
                        if (!defined $x || !defined $y) { $ok = 0; last; }
                        if (abs($x - $y) > 1) { $ok = 0; last; }
                        if ($variant !~ /nodir/) {
                            if ($variant =~ /zero_wild/) { if ($x != 0 && $y != 0 && ($x > 0) != ($y > 0)) { $ok = 0; last; } }
                            else { if (($x <=> 0) != ($y <=> 0)) { $ok = 0; last; } }
                        }
                    }
                    if ($ok) { $matched = 1; last; }
                }
                unless ($matched) { $rulefail{$variant}{entries}++; $fail_here{$variant} = 1; }
            }
        }
        $rulefail{$_}{points}++ for keys %fail_here;
    }
}
printf "\n== Finding 1 (imitation part) ==\n";
printf "points (clusters of >= 2 entries) %d (doc 7,330); participating entries %d (doc 26,497) = %.2f%% of %d (doc 60.6); singleton clusters %d; movements with a point %d (doc 1,296); motet participating entries %d\n", $npoints, $npart, 100*$npart/$nphr5, $nphr5, $singletons, scalar(keys %movs), $npart_motet;
printf "entries per point median %s max %s\n", med(@sizes), (sort { $b <=> $a } @sizes)[0];
printf "lags: n %d, median %s (doc 12); counts at 4/8/12/16/20/24: %s (doc 2,826 / 2,330 / 2,195 / 2,053 / 1,301 / 1,256)\n", scalar(@lags), med(@lags), join(' / ', map { $lag{$_}||0 } (4,8,12,16,20,24));
my @toplags = sort { $lag{$b} <=> $lag{$a} } keys %lag; printf "commonest lags: %s\n", join(', ', map { "$_=$lag{$_}" } @toplags[0..9]);
printf "max successive gap %s quarters (8 bars = 64q; gaps over 64q: %d); max point span %s quarters\n", $maxgap, $gap_over_64q, $maxspan/192;
printf "\n== Finding 15 (rhythm preserved; doc 70.3%%) ==\n";
printf "  %-32s %.2f%% (%d of %d)\n", $_, 100*$rhythm{$_}[0]/$rhythm{$_}[1], $rhythm{$_}[0], $rhythm{$_}[1] for sort keys %rhythm;
printf "\n== Finding 16 (entry order; doc descending 1,749 / ascending 1,935 / mixed 3,646) ==\n";
printf "  rank, non-strict, ties in file order: %s\n", join(', ', map {"$_=$order_cnt{$_}"} sort keys %order_cnt);
printf "  rank, non-strict, ties by rank:       %s\n", join(', ', map {"$_=$order_cnt_rankties{$_}"} sort keys %order_cnt_rankties);
printf "  rank, strict:                         %s\n", join(', ', map {"$_=$order_strict{$_}"} sort keys %order_strict);
printf "  pitch, non-strict:                    %s\n", join(', ', map {"$_=$order_pitch{$_}"} sort keys %order_pitch);
printf "\n== Finding 14 (detector rule as stated; entries whose first four intervals match no other entry of the point) ==\n";
printf "  %-36s entries %5d  points %5d of %d\n", $_, $rulefail{$_}{entries}||0, $rulefail{$_}{points}||0, $npoints for sort keys %rulefail;
my %durlen; for my $f (keys %clu) { for my $cl (keys %{$clu{$f}}) { for my $e (@{$clu{$f}{$cl}}) { $durlen{scalar @{$e->{durs}}}++; } } }
printf "HeadDurs lengths over clustered entries: %s\n", join(', ', map {"$_=$durlen{$_}"} sort keys %durlen);
my $motet_points = grep { @{$clu{$MOTET}{$_}} >= 2 } keys %{$clu{$MOTET} || {}};
printf "motet points today %d (census row of 2026-08-15 says 12)\n", $motet_points;

# ---------- subject_head_shapes.csv
my (%span, %first, %dir, $nheads, $nint, %intclass, $spanbad, %todayhead, %todaydurs); $spanbad = 0; $nheads = 0; $nint = 0;
for my $f (keys %clu) { for my $cl (keys %{$clu{$f}}) { for my $e (@{$clu{$f}{$cl}}) { $todayhead{$f}{$cl}{$e->{headstr}} = 1; $todaydurs{$f}{$cl}{$e->{durstr}} = 1; } } }
my ($hs_rows, $hs_head_match, $hs_durs_match, $hs_cluster_exists, $hs_motet, $hs_motet_match, $hs_motet_dursmatch) = (0)x7;
open my $S, '<', "$dir/subject_head_shapes.csv" or die; $h = <$S>;
while (my $l = <$S>) {
    $l =~ s/\r?\n$//; my @c = map { s/^"//; s/"$//; $_ } split /,/, $l, -1;
    my ($f, $cl, $head, $durs, $spans, $dc, $fi, $fd, $lf) = @c;
    $hs_rows++; $nheads++;
    my @iv = split ' ', $head; $nint += @iv;
    my ($lo, $hi, $p) = (0, 0, 0); for my $i (@iv) { $p += $i; $lo = $p if $p < $lo; $hi = $p if $p > $hi; }
    $spanbad++ if $hi - $lo != $spans;
    $span{$spans}++; $first{$fi}++;
    for my $i (@iv) { my $a = abs($i); $intclass{$a}++; $dir{$a}{ $i > 0 ? 'up' : $i < 0 ? 'down' : 'level' }++; }
    if ($clu{$f} && $clu{$f}{$cl}) { $hs_cluster_exists++; $hs_head_match++ if $todayhead{$f}{$cl}{$head}; $hs_durs_match++ if $todaydurs{$f}{$cl}{$durs}; }
    if ($f eq $MOTET) { $hs_motet++; $hs_motet_match++ if $todayhead{$f}{$cl} && $todayhead{$f}{$cl}{$head}; $hs_motet_dursmatch++ if $todaydurs{$f}{$cl} && $todaydurs{$f}{$cl}{$durs}; }
}
close $S;
printf "\n== Finding 20 (vintage of subject_head_shapes.csv against today's imitation_entries.csv) ==\n";
printf "head-shape rows %d (doc 7,330); rows whose (File, Cluster) exists today %d; whose Head is one of that cluster's heads today %d; whose HeadDurs likewise %d\n", $hs_rows, $hs_cluster_exists, $hs_head_match, $hs_durs_match;
printf "motet rows %d: Head matches today %d, HeadDurs matches today %d\n", $hs_motet, $hs_motet_match, $hs_motet_dursmatch;
my $ncen = 0; open my $CE, '<', "$dir/subject_census.csv" or die; $h = <$CE>; $ncen++ while <$CE>; close $CE; printf "subject_census rows %d (doc 1,296)\n", $ncen;
printf "\n== Finding 18 (head ambitus; doc: fourth 39.5, fifth 27.4, <=4 semitones 11.9, octave 3.6, 'sixth' 127) ==\n";
printf "SpanSemitones disagreeing with the Head's own range: %d\n", $spanbad;
for my $s (sort { $a <=> $b } keys %span) { printf "  span %2d semitones: %5d heads  %5.2f%%\n", $s, $span{$s}, 100*$span{$s}/$nheads; }
my $le4 = 0; $le4 += $span{$_}||0 for 0..4; printf "  <= 4: %d = %.2f%%; 5: %.2f%%; 7: %.2f%%; 5+7: %.2f%%; 6: %d; 8+9 (a sixth): %d = %.2f%%; 10+11 (a seventh): %d; 12: %d = %.2f%%; median %s p10 %s p90 %s max %s\n",
  $le4, 100*$le4/$nheads, 100*($span{5}||0)/$nheads, 100*($span{7}||0)/$nheads, 100*(($span{5}||0)+($span{7}||0))/$nheads, $span{6}||0, ($span{8}||0)+($span{9}||0), 100*(($span{8}||0)+($span{9}||0))/$nheads, ($span{10}||0)+($span{11}||0), $span{12}||0, 100*($span{12}||0)/$nheads,
  med(map { ($_) x $span{$_} } keys %span), pct(0.1, map { ($_) x $span{$_} } keys %span), pct(0.9, map { ($_) x $span{$_} } keys %span), (sort { $b <=> $a } keys %span)[0];
printf "\n== Finding 17 (opening octave; doc 0.1%%, all up) ==\n";
printf "FirstInterval +12: %d, -12: %d; all first intervals with |i|=12: %d of %d = %.2f%%\n", $first{12}||0, $first{-12}||0, ($first{12}||0)+($first{-12}||0), $nheads, 100*(($first{12}||0)+($first{-12}||0))/$nheads;
printf "\n== Finding 19 (direction balance; doc 'minor thirds and steps are balanced') ==\n";
printf "intervals %d (doc 43,075)\n", $nint;
for my $a (sort { $a <=> $b } keys %dir) { my $u = $dir{$a}{up}||0; my $d = $dir{$a}{down}||0; printf "  |%2d|: up %5d down %5d  (%.1f%% up)  share %.2f%%\n", $a, $u, $d, ($u+$d) ? 100*$u/($u+$d) : 0, 100*$intclass{$a}/$nint; }
