#!/usr/bin/perl
# Round 2 `voice-crossing`: my own re-derivation of voice crossing from notes.csv, written from
# the document's words (§17 header, the spec's Definition) and the CSV columns only.
# Writes sw_pairs.csv, sw_score_episodes.csv, sw_rank_episodes.csv, sw_regimes.txt in this folder.
use strict; use warnings;
my $R   = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $OUT = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/voice-crossing';
sub norm { my $n = lc shift; $n =~ s/\s+//g; $n =~ s/(\d+|i{1,3}|iv|v)$//; $n }

# ---------- §13 spans -> regime segments per file ----------
my %spans;
open my $S, '<', "$R/positional_spans.csv" or die; <$S>;
while (<$S>) { s/\r?\n$//; my @a = split /,/; push @{$spans{$a[0]}}, [$a[2]+0, $a[3]+0, $a[5] eq 'True' ? 1 : 0]; }
close $S;
my %regA; my %regB;   # A: opening span wins entirely; B: proximity wins inside the opening span
for my $f (keys %spans) {
    my @sp = sort { $a->[0] <=> $b->[0] } @{$spans{$f}};
    my (@A, @B);
    for my $s (@sp) {
        my ($S0, $E, $op) = @$s;
        my @cuts = ([$E-1536, 'body'], [$E-768, 'approach'], [$E-384, 'suspension'], [$E, 'arrival']);
        my $cur = $S0;
        for my $c (@cuts) { my ($to, $lab) = @$c; next unless $to > $cur;
            push @B, [$cur, $to, ($op && $lab eq 'body') ? 'opening' : $lab]; $cur = $to; }
    }
    # A = B with every segment inside an opening span relabelled 'opening'
    for my $seg (@B) { my $lab = $seg->[2];
        for my $s (@sp) { if ($s->[2] && $seg->[0] >= $s->[0] && $seg->[1] <= $s->[1]) { $lab = 'opening'; last; } }
        push @A, [$seg->[0], $seg->[1], $lab]; }
    push @A, [$sp[-1][1], 1e12, 'after-last-arrival']; push @B, [$sp[-1][1], 1e12, 'after-last-arrival'];
    $regA{$f} = \@A; $regB{$f} = \@B;
}
sub seg_at {   # label of the instant t under segments (half-open [s,e)); $strict: use (s,e] instead
    my ($segs, $t, $strict) = @_;
    return 'none' unless $segs;
    for my $s (@$segs) { if ($strict ? ($t > $s->[0] && $t <= $s->[1]) : ($t >= $s->[0] && $t < $s->[1])) { return $s->[2]; } }
    return $t < $segs->[0][0] ? 'before-first' : 'none';
}

# ---------- outputs ----------
open my $OP, '>', "$OUT/sw_pairs.csv" or die;
print $OP "File,SIu,SIl,NameU,NameL,RankU,RankL,EqNamed,ScoreAdj,RankAdj,Both,ScoreCrossed,Unison,RankInverted,ScoreEpisodes,RankEpisodes\n";
open my $OE, '>', "$OUT/sw_score_episodes.csv" or die;
print $OE "File,SIu,SIl,NameU,NameL,ScoreAdj,Start,Dur,Depth,UpAtk,LoAtk,UpFromRest,LoFromRest,UpFirst,LoFirst,UpGapTicks,LoGapTicks,Exit,ExitState,UpYieldAtk,LoYieldAtk,RegStartA,RegStartAstrict,RegMidA,RegEndA,RegMajA,RegStartB,RegMidB,RegMajB\n";
open my $OR, '>', "$OUT/sw_rank_episodes.csv" or die;
print $OR "File,RankU,RankL,NameU,NameL,RankAdj,Start,Dur,Depth,D1u,D1l,D2u,D2l,D3u,D3l,D4u,D4l,D5u,D5l,MidPhraseLastOnU,UpperPhraseNotes\n";

my (%regBoth, %regCrossed);   # [variant][label] tick sums, adjacent score pairs only
my ($nfiles, $overlapFix, $nonContig, $nnotes) = (0, 0, 0, 0);
my %seenFile; my $curFile = ''; my @buf;

sub note_at {   # index of the note of voice $v sounding at t, or -1
    my ($notes, $t) = @_; my ($lo, $hi) = (0, $#$notes);
    while ($lo < $hi) { my $m = int(($lo+$hi+1)/2); if ($notes->[$m][0] <= $t) { $lo = $m } else { $hi = $m-1 } }
    return ($notes->[$lo][0] <= $t && $notes->[$lo][1] > $t) ? $lo : -1;
}
sub pos_in {   # position of t within [a,b], capped to [0,1]; degenerate span -> 1 if t>=a
    my ($t, $a, $b) = @_; return $t >= $a ? 1 : 0 if $b <= $a; my $p = ($t-$a)/($b-$a); $p = 1 if $p > 1; $p = 0 if $p < 0; $p }

sub process_file {
    my ($file, $rows) = @_;
    $nfiles++;
    my %v;   # SI -> {name, rank, notes}
    for my $r (@$rows) {
        my ($voice, $rank, $on, $dur, $pitch, $phrase, $si) = @$r;
        $v{$si}{name} = $voice; $v{$si}{rank} = $rank;
        push @{$v{$si}{notes}}, [$on, $on+$dur, $pitch, $phrase];
    }
    my @si = sort { $a <=> $b } keys %v;
    for my $s (@si) {
        my $n = $v{$s}{notes}; @$n = sort { $a->[0] <=> $b->[0] || $a->[1] <=> $b->[1] } @$n;
        # monophonic repair: a note that starts before the previous ends truncates the previous
        for my $i (1..$#$n) { if ($n->[$i-1][1] > $n->[$i][0]) { $overlapFix++; $n->[$i-1][1] = $n->[$i][0]; } }
        @$n = grep { $_->[1] > $_->[0] } @$n;
        # prevEnd (index 4): end of the previous note, -1 for the first
        $n->[0][4] = -1; $n->[$_][4] = $n->[$_-1][1] for 1..$#$n;
        # phrase spans: idx -> [firstOn, lastOn, lastEnd, count]
        my %ph; for my $x (@$n) { my $p = $ph{$x->[3]} ||= [$x->[0], $x->[0], $x->[1], 0];
            $p->[0] = $x->[0] if $x->[0] < $p->[0]; $p->[1] = $x->[0] if $x->[0] > $p->[1]; $p->[2] = $x->[1] if $x->[1] > $p->[2]; $p->[3]++; }
        $v{$s}{ph} = \%ph;
    }
    my @byrank = sort { $v{$a}{rank} <=> $v{$b}{rank} || $a <=> $b } @si;
    my %rankpos; $rankpos{$byrank[$_]} = $_ for 0..$#byrank;
    my $segA = $regA{$file}; my $segB = $regB{$file};
    for my $i (0..$#si-1) { for my $j ($i+1..$#si) {
        my ($u, $l) = ($si[$i], $si[$j]);   # u = written upper (smaller ScoreIndex)
        my ($nu, $nl) = ($v{$u}{notes}, $v{$l}{notes});
        my $scoreAdj = ($j == $i+1) ? 1 : 0;
        my $rankAdj = (abs($rankpos{$u} - $rankpos{$l}) == 1) ? 1 : 0;
        my $rankUpperIsU = $rankpos{$u} < $rankpos{$l} ? 1 : 0;
        # ---- merge into both-sounding intervals: [a, b, pu, pl, iu, il]
        my @iv; my ($ia, $ib) = (0, 0);   # (not $a/$b: those would shadow the sort variables below)
        while ($ia <= $#$nu && $ib <= $#$nl) {
            my $s0 = $nu->[$ia][0] > $nl->[$ib][0] ? $nu->[$ia][0] : $nl->[$ib][0];
            my $e0 = $nu->[$ia][1] < $nl->[$ib][1] ? $nu->[$ia][1] : $nl->[$ib][1];
            push @iv, [$s0, $e0, $nu->[$ia][2], $nl->[$ib][2], $ia, $ib] if $e0 > $s0;
            if ($nu->[$ia][1] <= $nl->[$ib][1]) { $ia++ } else { $ib++ }
        }
        my ($both, $crossed, $unison, $inverted) = (0, 0, 0, 0);
        for my $x (@iv) { my $d = $x->[1]-$x->[0]; $both += $d;
            if ($x->[2] < $x->[3]) { $crossed += $d } elsif ($x->[2] == $x->[3]) { $unison += $d }
            my $inv = $rankUpperIsU ? ($x->[2] < $x->[3]) : ($x->[3] < $x->[2]); $inverted += $d if $inv;
            if ($scoreAdj) { my $st = $x->[2] < $x->[3] ? 'C' : ($x->[2] == $x->[3] ? 'U' : 'W');
                # split the interval over regime segments (variant A and B)
                for my $var (['A', $segA], ['B', $segB]) { my ($vn, $segs) = @$var;
                    if (!$segs) { $regBoth{$vn}{none} += $d; $regCrossed{$vn}{none} += $d if $st eq 'C'; next; }
                    for my $sg (@$segs) { my $lo = $x->[0] > $sg->[0] ? $x->[0] : $sg->[0]; my $hi = $x->[1] < $sg->[1] ? $x->[1] : $sg->[1];
                        next unless $hi > $lo; $regBoth{$vn}{$sg->[2]} += $hi-$lo; $regCrossed{$vn}{$sg->[2]} += $hi-$lo if $st eq 'C'; }
                }
            }
        }
        # ---- episodes in a frame: runs of contiguous intervals with predicate
        my ($nScoreEp, $nRankEp) = (0, 0);
        for my $frame ('score', 'rank') {
            my $upIsU = $frame eq 'score' ? 1 : $rankUpperIsU;
            my $k = 0;
            while ($k <= $#iv) {
                my $x = $iv[$k];
                my $cr = $upIsU ? ($x->[2] < $x->[3]) : ($x->[3] < $x->[2]);
                unless ($cr) { $k++; next; }
                my $start = $x->[0]; my $end = $x->[1]; my $depth = abs($x->[2]-$x->[3]); my $k0 = $k; my $k1 = $k;
                my %maj;
                while (1) {
                    my $y = $iv[$k1];
                    if ($frame eq 'score' && $scoreAdj) { for my $sg (@{$segA || []}) { my $lo = $y->[0] > $sg->[0] ? $y->[0] : $sg->[0]; my $hi = $y->[1] < $sg->[1] ? $y->[1] : $sg->[1]; $maj{A}{$sg->[2]} += $hi-$lo if $hi > $lo; }
                                                          for my $sg (@{$segB || []}) { my $lo = $y->[0] > $sg->[0] ? $y->[0] : $sg->[0]; my $hi = $y->[1] < $sg->[1] ? $y->[1] : $sg->[1]; $maj{B}{$sg->[2]} += $hi-$lo if $hi > $lo; } }
                    my $z = $iv[$k1+1];
                    last unless $z && $z->[0] == $y->[1];
                    my $crz = $upIsU ? ($z->[2] < $z->[3]) : ($z->[3] < $z->[2]);
                    last unless $crz;
                    $k1++; $end = $z->[1]; my $dz = abs($z->[2]-$z->[3]); $depth = $dz if $dz > $depth;
                }
                my $dur = $end - $start;
                if ($frame eq 'score') {
                    $nScoreEp++;
                    my ($iu, $il) = ($x->[4], $x->[5]);
                    my $upAtk = $nu->[$iu][0] == $start ? 1 : 0; my $loAtk = $nl->[$il][0] == $start ? 1 : 0;
                    my $upGap = $upAtk ? ($nu->[$iu][4] < 0 ? -1 : $start - $nu->[$iu][4]) : '';
                    my $loGap = $loAtk ? ($nl->[$il][4] < 0 ? -1 : $start - $nl->[$il][4]) : '';
                    my $upFromRest = ($upAtk && ($upGap eq '-1' || $upGap > 0)) ? 1 : 0; my $loFromRest = ($loAtk && ($loGap eq '-1' || $loGap > 0)) ? 1 : 0;
                    my $upFirst = ($upAtk && $upGap eq '-1') ? 1 : 0; my $loFirst = ($loAtk && $loGap eq '-1') ? 1 : 0;
                    # exit
                    my $z = $iv[$k1+1]; my ($exit, $state, $upY, $loY) = ('rest', 'rest', 0, 0);
                    if ($z && $z->[0] == $end) {
                        $state = $z->[2] == $z->[3] ? 'unison' : 'written';
                        $upY = $nu->[$z->[4]][0] == $end ? 1 : 0; $loY = $nl->[$z->[5]][0] == $end ? 1 : 0;
                        $exit = ($upY && $loY) ? 'both-yield' : $upY ? 'upper-yields' : $loY ? 'lower-yields' : 'none-moved';
                    }
                    my $mid = $start + int($dur/2);
                    my $majA = (sort { $maj{A}{$b} <=> $maj{A}{$a} || $a cmp $b } keys %{$maj{A} || {}})[0] // 'none';
                    my $majB = (sort { $maj{B}{$b} <=> $maj{B}{$a} || $a cmp $b } keys %{$maj{B} || {}})[0] // 'none';
                    print $OE join(',', $file, $u, $l, $v{$u}{name}, $v{$l}{name}, $scoreAdj, $start, $dur, $depth, $upAtk, $loAtk, $upFromRest, $loFromRest, $upFirst, $loFirst, $upGap, $loGap,
                        $exit, $state, $upY, $loY, seg_at($segA,$start,0), seg_at($segA,$start,1), seg_at($segA,$mid,0), seg_at($segA,$end-1,0), $majA, seg_at($segB,$start,0), seg_at($segB,$mid,0), $majB), "\n";
                } else {
                    $nRankEp++;
                    my ($ru, $rl) = $rankUpperIsU ? ($u, $l) : ($l, $u);
                    my ($nru, $nrl) = ($v{$ru}{notes}, $v{$rl}{notes});
                    my $mid = $start + int($dur/2);
                    my @pos;
                    my ($lastOnU, $cntU) = ('', '');
                    for my $def ([$mid, 'on'], [$start, 'on'], [$mid, 'end'], [$start, 'end']) {
                        my ($t, $kind) = @$def;
                        for my $vv ([$ru, $nru], [$rl, $nrl]) { my ($vid, $nn) = @$vv;
                            my $ni = note_at($nn, $t); if ($ni < 0) { push @pos, 'NA'; next; }
                            my $p = $v{$vid}{ph}{$nn->[$ni][3]};
                            push @pos, sprintf('%.3f', pos_in($t, $p->[0], $kind eq 'on' ? $p->[1] : $p->[2]));
                            if ($t == $mid && $kind eq 'on' && $vid == $ru) { $lastOnU = $p->[1]; $cntU = $p->[3]; }
                        }
                    }
                    # D5: phrase chosen at the START tick, position of the midpoint in its onset span
                    for my $vv ([$ru, $nru], [$rl, $nrl]) { my ($vid, $nn) = @$vv; my $ni = note_at($nn, $start);
                        if ($ni < 0) { push @pos, 'NA'; next; } my $p = $v{$vid}{ph}{$nn->[$ni][3]}; push @pos, sprintf('%.3f', pos_in($mid, $p->[0], $p->[1])); }
                    print $OR join(',', $file, $v{$ru}{rank}, $v{$rl}{rank}, $v{$ru}{name}, $v{$rl}{name}, $rankAdj, $start, $dur, $depth, @pos, $lastOnU, $cntU), "\n";
                }
                $k = $k1 + 1;
            }
        }
        my $eq = norm($v{$u}{name}) eq norm($v{$l}{name}) ? 1 : 0;
        print $OP join(',', $file, $u, $l, $v{$u}{name}, $v{$l}{name}, $v{$u}{rank}, $v{$l}{rank}, $eq, $scoreAdj, $rankAdj, $both, $crossed, $unison, $inverted, $nScoreEp, $nRankEp), "\n";
    }}
}

open my $N, '<', "$R/notes.csv" or die; my $hdr = <$N>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
my @need = @ix{qw(Voice Rank OnTick DurTicks Pitch PhraseIndex ScoreIndex)}; my $iF = $ix{File};
while (my $line = <$N>) { $line =~ s/\r?\n$//; my @a = split /,/, $line, -1; $nnotes++;
    if ($a[$iF] ne $curFile) { if (@buf) { process_file($curFile, \@buf); @buf = (); } $nonContig++ if $seenFile{$a[$iF]}++; $curFile = $a[$iF]; }
    push @buf, [@a[@need]];
}
process_file($curFile, \@buf) if @buf;
close $N; close $OP; close $OE; close $OR;
open my $T, '>', "$OUT/sw_regimes.txt" or die;
printf $T "notes %d, files %d, files not contiguous %d, overlap repairs %d\n", $nnotes, $nfiles, $nonContig, $overlapFix;
for my $vn ('A', 'B') { print $T "variant $vn (", ($vn eq 'A' ? 'opening span wins' : 'proximity wins inside opening span'), "):\n";
    for my $lab (sort keys %{$regBoth{$vn}}) { printf $T "  %-20s both %12d crossed %10d  %.2f%%\n", $lab, $regBoth{$vn}{$lab}, $regCrossed{$vn}{$lab}//0, 100*($regCrossed{$vn}{$lab}//0)/$regBoth{$vn}{$lab}; }
    my $b = ($regBoth{$vn}{'after-last-arrival'}//0) + ($regBoth{$vn}{none}//0); my $c = ($regCrossed{$vn}{'after-last-arrival'}//0) + ($regCrossed{$vn}{none}//0);
    printf $T "  after-last-arrival + none folded: %.2f%%\n", 100*$c/$b if $b; }
close $T;
print "done\n";
