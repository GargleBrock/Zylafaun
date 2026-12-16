#!/usr/bin/perl
# slices.pl -- recompute from slices.csv: the section 4 rules (struck dissonant slices by metric class,
# dissonant-vertical durations, vocabulary against the bass), section 6.1/6.3/6.4/6.5, the section 14
# baselines (struck sonorities by metric class, cadence-proximity baseline), the section 4.0 cadence
# beat figures from cadences.csv, and per-movement figures for section 6.2 (perfile.tsv).
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/dissonance-rhythm-sonority";
sub header { my ($fh) = @_; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %i; $i{$h[$_]} = $_ for 0..$#h; return %i; }
sub pct { my ($a, $b) = @_; return $b ? sprintf("%.2f%%", 100*$a/$b) : 'n/a'; }
sub split_csv { my ($line) = @_; my @f; my $cur = ''; my $q = 0;
    for my $ch (split //, $line) { if ($q) { if ($ch eq '"') { $q = 0 } else { $cur .= $ch } } else { if ($ch eq '"') { $q = 1 } elsif ($ch eq ',') { push @f, $cur; $cur = '' } else { $cur .= $ch } } }
    push @f, $cur; return @f; }
sub dist { my ($h, $tot, @keys) = @_; @keys = sort keys %$h unless @keys; return join(', ', map { sprintf("%s %d (%s)", $_, $h->{$_}//0, pct($h->{$_}//0, $tot)) } @keys); }
sub sum { my $s = 0; $s += $_ for @_; $s }

# ---- bars and metric class
my %bar; open my $B, '<', "$OUT/bars.tsv" or die; <$B>;
while (<$B>) { chomp; my ($f, $m, $s, $len) = split /\t/; $bar{$f}{$m} = [$s, $len]; } close $B;
sub beatClass { my ($f, $m, $t) = @_; my $b = $bar{$f}{$m} or return '?nobar'; my ($s, $len) = @$b; my $q = ($t - $s) / 192;
    return '?outside' if $q < 0 || $q >= $len/192; return 'off' if abs($q - int($q + 0.5)) > 1e-6; $q = int($q + 0.5);
    return 'off' if $q % 2; my $minims = $len / 384; if ($minims == 3) { return $q == 0 ? 'strong' : 'weak'; } return ($q % 4 == 0) ? 'strong' : 'weak'; }

# ---- cadences: resolved suspension-cadence arrivals, and the beat-5 shares of section 4.0
my %arr; my (%cadN, %cadB5);
open my $C, '<', "$R/cadences.csv" or die; my $ch = <$C>; $ch =~ s/^\xEF\xBB\xBF//; $ch =~ s/\r?\n$//; my @chh = split_csv($ch); my %ci; $ci{$chh[$_]} = $_ for 0..$#chh;
while (my $l = <$C>) { $l =~ s/\r?\n$//; my @f = split_csv($l); my ($file, $tick, $beat, $susp, $ev) = @f[ $ci{File}, $ci{Tick}, $ci{Beat}, $ci{Susp}, $ci{Evaded} ];
    my $isS = $susp ne 'None'; my $res = $ev eq 'False'; my $b5 = $beat == 5;
    $cadN{all}++; $cadB5{all}++ if $b5;
    if ($isS) { $cadN{susp}++; $cadB5{susp}++ if $b5; if ($res) { $cadN{suspResolved}++; $cadB5{suspResolved}++ if $b5; push @{$arr{$file}}, $tick; } else { $cadN{suspEvaded}++ } }
    if ($res) { $cadN{resolved}++; $cadB5{resolved}++ if $b5 } else { $cadN{evaded}++; $cadB5{evaded}++ if $b5 } }
close $C;
$arr{$_} = [ sort { $a <=> $b } @{$arr{$_}} ] for keys %arr;
print "cadences.csv: ", join('; ', map { "$_ $cadN{$_} (beat 5: ".pct($cadB5{$_}//0, $cadN{$_}).")" } sort keys %cadN), "\n";
printf "files with a resolved suspension cadence: %d\n", scalar keys %arr;
sub nearStart { my ($f, $s, $w) = @_; my $a = $arr{$f} or return 0; for my $t (@$a) { return 1 if abs($t - $s) <= $w; last if $t > $s + $w; } return 0; }
sub nearOverlap { my ($f, $s, $e, $w) = @_; my $a = $arr{$f} or return 0; for my $t (@$a) { return 1 if $t - $w <= $e && $t + $w >= $s; last if $t - $w > $e; } return 0; }

# ---- diminished runs: which proximity definition reproduces NearCadence?
open my $D, '<', "$R/diminished_triads.csv" or die; my %di = header($D); my (%dimNear, $dimN);
while (my $l = <$D>) { $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; $dimN++; my ($file, $s, $e, $nc) = @f[ $di{File}, $di{StartTick}, $di{EndTick}, $di{NearCadence} ];
    $dimNear{column}++ if $nc eq 'True'; $dimNear{start384}++ if nearStart($file, $s, 384); $dimNear{overlap384}++ if nearOverlap($file, $s, $e, 384);
    $dimNear{start768}++ if nearStart($file, $s, 768); $dimNear{end384}++ if nearStart($file, $e, 384); $dimNear{startOrEnd384}++ if nearStart($file, $s, 384) || nearStart($file, $e, 384); }
close $D;
print "diminished runs near a resolved suspension cadence: ", join(', ', map { "$_ $dimNear{$_} (".pct($dimNear{$_}, $dimN).")" } sort keys %dimNear), "\n";

# ---- pitch parsing
my %base = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11);
sub midi { my ($n) = @_; $n =~ /^([A-G])([#b\-]*)(\d+)$/ or die "cannot parse pitch '$n'"; my $pc = $base{$1}; for (split //, $2) { $pc += ($_ eq '#') ? 1 : -1 } return $pc + 12 * ($3 + 1); }
sub rootPc { my ($n) = @_; $n =~ /^([A-G])([#b\-]*)$/ or die "cannot parse root '$n'"; my $pc = $base{$1}; for (split //, $2) { $pc += ($_ eq '#') ? 1 : -1 } return $pc % 12; }
my %third = (maj=>4, min=>3, dim=>3, aug=>4); my %fifth = (maj=>7, min=>7, dim=>6, aug=>8);
my %rmName = (5=>'up4/down5', 7=>'up5/down4', 2=>'up step', 10=>'down step', 1=>'up semitone', 11=>'down semitone', 3=>'up m3', 9=>'down m3', 4=>'up M3', 8=>'down M3', 6=>'tritone');

# ---- accumulators
my ($all, $v3all, $v3T, $outOfOrder, $beatMismatch, $nslices) = (0,0,0,0,0,0);
my (%classT, %classN, %qualT, %invT, %strT, %strInv, %onsInv, %onsT, %bmA, %bmB, %strAll, %allBC, %dissStr, %dissDur, %dissRun, %voc, %vocAll, %exitT, %exitX, %afterGap, %firstCls, %rm, %qs, %rmSame, $rmC, %rmCount, %dimPart, %near, %bcOfAll);
my ($dblAll, $dblRoot, $dblThird, $dblFifth) = (0,0,0,0); my %gapHist;
open my $PF, '>', "$OUT/perfile.tsv" or die; print $PF "File\tSoundingTicks\tTriadTicks\tMajTicks\tRootMotions\tFifthClass\tSlices\n";

sub process {
    my ($file, $rows) = @_;
    my @r = sort { $a->[0] <=> $b->[0] } @$rows; $outOfOrder++ if join(',', map { $_->[0] } @$rows) ne join(',', map { $_->[0] } @r);
    my ($pfAll, $pfT, $pfMaj, $pfRM, $pfF) = (0,0,0,0,0); my $lastTroot; my $runStart; my $runGroup = ''; my $runDur = 0;
    for my $i (0..$#r) {
        my ($s, $d, $meas, $beat, $v, $att, $pitches, $pcs, $cls, $qual, $root, $inv) = @{$r[$i]};
        my $bc = beatClass($file, $meas, $s); $bcOfAll{$bc}++;
        my $myBeat = ($s - $bar{$file}{$meas}[0]) / 192 + 1; $beatMismatch++ if abs($myBeat - $beat) > 0.02;
        my @p = sort { $a <=> $b } map { midi($_) } split / /, $pitches; my $bass = $p[0];
        my $next = $i < $#r ? $r[$i+1] : undef; my $adj = $next && $next->[0] == $s + $d;
        my $prev = $i > 0 ? $r[$i-1] : undef; my $adjPrev = $prev && $prev->[0] + $prev->[1] == $s;
        $nslices++; $all += $d; $pfAll += $d; $classT{$cls} += $d; $classN{$cls}++;
        if ($v >= 3) { $v3all += $d; $v3T += $d if $cls eq 'T' }
        $allBC{$bc}++; $strAll{$bc}++ if $att >= 1;
        if ($i == 0) { $firstCls{$cls}++ } elsif (!$adjPrev) { $afterGap{$cls}++; $gapHist{ $s - ($prev->[0] + $prev->[1]) }++ }
        my $nearS = nearStart($file, $s, 384); if ($nearS) { $near{slices}++; $near{ticks} += $d; $near{Tslices}++ if $cls eq 'T'; $near{Tticks} += $d if $cls eq 'T'; }
        if (nearOverlap($file, $s, $s + $d, 384)) { $near{slicesOverlap}++; $near{ticksOverlap} += $d; }
        if ($cls eq 'T') {
            my $rpc = rootPc($root); $pfT += $d; $pfMaj += $d if $qual eq 'maj'; $qualT{$qual} += $d; $invT{$inv} += $d;
            if ($v >= 4) { my (%cnt); $cnt{$_ % 12}++ for @p; $dblAll += $d; $dblRoot += $d if ($cnt{$rpc}//0) >= 2; $dblThird += $d if ($cnt{($rpc + $third{$qual}) % 12}//0) >= 2; $dblFifth += $d if ($cnt{($rpc + $fifth{$qual}) % 12}//0) >= 2; }
            if ($att >= 1) { $strT{$bc}++; $strInv{$inv}{$bc}++ }
            my $newChord = !$prev || !$adjPrev || $prev->[8] ne 'T' || $prev->[10] ne $root || $prev->[9] ne $qual || $prev->[11] ne $inv;
            if ($newChord) { $onsT{$bc}++; $onsInv{$inv}{$bc}++ }
            # bass motion A: every T slice -> next adjacent slice
            my $cat = 'end/silence';
            if ($adj) { my @np = sort { $a <=> $b } map { midi($_) } split / /, $next->[6]; my $dd = abs($np[0] - $bass); $cat = $dd == 0 ? 'hold' : $dd <= 2 ? 'step' : $dd <= 4 ? 'third' : $dd <= 7 ? '4th/5th' : 'larger'; }
            $bmA{$inv}{$cat}++;
            my $runEnd = !$adj || $next->[8] ne 'T' || $next->[10] ne $root || $next->[9] ne $qual || $next->[11] ne $inv;
            $bmB{$inv}{$cat}++ if $runEnd;
            if ($adj && $next->[8] ne 'T') { $exitT{$next->[8]}++ }
            if ($adj && $next->[8] eq 'T') { my $nr = rootPc($next->[10]); my $nq = $next->[9];
                if ($nr != $rpc) { my $iv = ($nr - $rpc) % 12; $rm{$iv}++; $rmCount{adjRootChange}++; $pfRM++; $pfF++ if $iv == 5 || $iv == 7;
                    $qs{"$qual->$nq"}++; $dimPart{either}++ if $qual eq 'dim' || $nq eq 'dim'; $dimPart{dimdim}++ if $qual eq 'dim' && $nq eq 'dim'; }
                elsif ($nq ne $qual || $next->[11] ne $inv) { $rmCount{adjSameRootOtherChange}++; $rmSame{"$qual->$nq"}++ } }
            if (defined $lastTroot && (!$adjPrev || $prev->[8] ne 'T') && $lastTroot != $rpc) { $rmC++ }
            $lastTroot = $rpc;
        }
        if ($cls eq 'X' && $adj && $next->[8] ne 'X') { $exitX{$next->[8]}++ }
        for my $g ('X', 'XDd') { next unless $cls eq 'X' || ($g eq 'XDd' && $cls eq 'D-dissonant');
            $dissStr{$g}{$bc}++ if $att >= 1; $dissDur{$g}{$d}++;
            my %iv; $iv{ ($_ - $bass) % 12 }++ for @p[1..$#p]; delete $iv{0}; my @k = keys %iv;
            $vocAll{$g} += $d; $voc{$g}{'4th(5)'} += $d if $iv{5}; $voc{$g}{'4th+5th both'} += $d if $iv{5} && $iv{7};
            $voc{$g}{'exactly {5,7}'} += $d if $iv{5} && $iv{7} && @k == 2; $voc{$g}{'2nd/9th (1|2)'} += $d if $iv{1} || $iv{2}; $voc{$g}{'maj2nd only (2)'} += $d if $iv{2};
            $voc{$g}{'7th (10|11)'} += $d if $iv{10} || $iv{11}; $voc{$g}{'tritone(6)'} += $d if $iv{6}; $voc{$g}{'4th or tritone (5|6)'} += $d if $iv{5} || $iv{6}; }
        # dissonant runs (X and D-dissonant together, and X alone) -- contiguous dissonant slices merged
        for my $g ('X', 'XDd') { my $in = $cls eq 'X' || ($g eq 'XDd' && $cls eq 'D-dissonant');
            if ($in) { my $prevIn = $adjPrev && ($prev->[8] eq 'X' || ($g eq 'XDd' && $prev->[8] eq 'D-dissonant'));
                my $nextIn = $adj && ($next->[8] eq 'X' || ($g eq 'XDd' && $next->[8] eq 'D-dissonant'));
                $runDur = 0 unless $prevIn; $runDur += $d; # accumulate per group via hash keyed by group
                $dissRun{$g}{acc} = ($prevIn ? ($dissRun{$g}{acc} // 0) : 0) + $d;
                unless ($nextIn) { $dissRun{$g}{hist}{ $dissRun{$g}{acc} }++; } } }
    }
    print $PF join("\t", $file, $pfAll, $pfT, $pfMaj, $pfRM, $pfF, scalar @r), "\n";
}

open my $S, '<', "$R/slices.csv" or die; my %si = header($S); my ($cur, @rows);
while (my $l = <$S>) { $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; my $file = $f[$si{File}];
    if (defined $cur && $file ne $cur) { process($cur, \@rows); @rows = (); } $cur = $file;
    push @rows, [ @f[ $si{StartTick}, $si{DurTicks}, $si{Measure}, $si{Beat}, $si{Voices}, $si{Attacks}, $si{Pitches}, $si{Pcs}, $si{Class}, $si{Quality}, $si{Root}, $si{Inversion} ] ]; }
process($cur, \@rows) if @rows; close $S; close $PF;

print "\nslices $nslices; files out of time order: $outOfOrder; Beat column mismatches vs bars.tsv: $beatMismatch; metric classes of all slices: ", dist(\%bcOfAll, $nslices), "\n";
printf "sounding ticks %d = %.1f quarters\n", $all, $all/192;
print "\n== 6.1 inventory (time share, slices)\n"; printf "  %-12s %7s  %d slices\n", $_, pct($classT{$_}, $all), $classN{$_} for sort { $classT{$b} <=> $classT{$a} } keys %classT;
printf "  T share when >= 3 voices sound: %s (ticks %d of %d)\n", pct($v3T, $v3all), $v3T, $v3all;
my $T = $classT{T}; print "  quality by time: ", join(', ', map { "$_ ".pct($qualT{$_}, $T) } sort { $qualT{$b} <=> $qualT{$a} } keys %qualT), "\n";
print "  inversion by time: ", join(', ', map { "$_ ".pct($invT{$_}, $T) } sort { $invT{$b} <=> $invT{$a} } keys %invT), "\n";
print "\n== 6.3 struck on strong minim by inversion\n";
for my $inv (qw(root first second)) { my $h = $strInv{$inv}; my $t = sum(values %$h); printf "  struck slices (Attacks>=1) %-6s n=%6d: %s\n", $inv, $t, dist($h, $t, qw(strong weak off)); }
for my $inv (qw(root first second)) { my $h = $onsInv{$inv}; my $t = sum(values %$h); printf "  chord onsets (new root/quality/inv) %-6s n=%6d: %s\n", $inv, $t, dist($h, $t, qw(strong weak off)); }
print "== 6.3 bass motion out of a triad slice, by inversion\n";
for my $inv (qw(root first second)) { my $h = $bmA{$inv}; my $t = sum(values %$h); my $tm = $t - ($h->{'end/silence'}//0); printf "  A per slice   %-6s n=%6d: %s | of adjacent only: step %s hold %s 4th/5th %s\n", $inv, $t, dist($h, $t), pct($h->{step}//0,$tm), pct($h->{hold}//0,$tm), pct($h->{'4th/5th'}//0,$tm); }
for my $inv (qw(root first second)) { my $h = $bmB{$inv}; my $t = sum(values %$h); my $tm = $t - ($h->{'end/silence'}//0); printf "  B per chord   %-6s n=%6d: %s | of adjacent only: step %s hold %s 4th/5th %s\n", $inv, $t, dist($h, $t), pct($h->{step}//0,$tm), pct($h->{hold}//0,$tm), pct($h->{'4th/5th'}//0,$tm); }
print "\n== 6.4 doubling (T, >=4 voices, time-weighted): ", sprintf("root %s, fifth %s, third %s (ticks %d)", pct($dblRoot,$dblAll), pct($dblFifth,$dblAll), pct($dblThird,$dblAll), $dblAll), "\n";
print "\n== 6.5 class succession\n"; my $et = sum(values %exitT); print "  T exits (adjacent, to non-T) n=$et: ", dist(\%exitT, $et), "\n";
my $ex = sum(values %exitX); print "  X exits (adjacent, to non-X) n=$ex: ", dist(\%exitX, $ex), "\n";
my $ag = sum(values %afterGap); print "  first slice after a gap (silence) n=$ag: ", dist(\%afterGap, $ag), "\n";
my $fc = sum(values %firstCls); print "  first slice of a movement n=$fc: ", dist(\%firstCls, $fc), "\n";
my %both = %afterGap; $both{$_} += $firstCls{$_} for keys %firstCls; my $bt = sum(values %both); print "  after gap or movement start n=$bt: ", dist(\%both, $bt), "\n";
print "  gap length histogram (ticks): ", join(', ', map { "$_:$gapHist{$_}" } sort { $gapHist{$b} <=> $gapHist{$a} } keys %gapHist), "\n";
print "== 6.5 root motion (adjacent T->T with root change)\n"; my $rn = sum(values %rm); print "  n = $rn; other counts: ", join(', ', map { "$_ $rmCount{$_}" } sort keys %rmCount), "; consecutive-T-across-non-T root changes: ", $rmC // 0, "\n";
printf "  %-14s %6d %s\n", $rmName{$_}, $rm{$_}//0, pct($rm{$_}//0, $rn) for (5,7,2,10,1,11,3,9,4,8,6);
printf "  5th-class %s; steps %s; M3 both %s\n", pct(($rm{5}//0)+($rm{7}//0), $rn), pct(($rm{2}//0)+($rm{10}//0), $rn), pct(($rm{4}//0)+($rm{8}//0), $rn);
print "  quality succession: ", dist(\%qs, $rn), "\n"; print "  dim participates: ", pct($dimPart{either}//0, $rn), "; dim->dim: ", $dimPart{dimdim}//0, "\n";
print "  same-root changes (quality/inversion only): ", dist(\%rmSame, sum(values %rmSame)), "\n";
print "== 6.5 metric\n"; my $st = sum(values %strT); print "  struck T slices (Attacks>=1) n=$st: ", dist(\%strT, $st, qw(strong weak off)), "\n";
my $ot = sum(values %onsT); print "  T chord onsets n=$ot: ", dist(\%onsT, $ot, qw(strong weak off)), "\n";
my $sa = sum(values %strAll); print "  all struck slices (Attacks>=1) n=$sa [section 14 baseline]: ", dist(\%strAll, $sa, qw(strong weak off)), "\n";
print "  all slices n=$nslices: ", dist(\%allBC, $nslices, qw(strong weak off)), "\n";
print "\n== 4 rules\n";
for my $g ('X', 'XDd') { my $h = $dissStr{$g}; my $t = sum(values %$h); printf "  struck dissonant slices [%s] n=%d: %s\n", $g, $t, dist($h, $t, qw(strong weak off));
    my $dh = $dissDur{$g}; my $dn = sum(values %$dh); my ($le1, $le05, $max) = (0,0,0); for (keys %$dh) { $le1 += $dh->{$_} if $_ <= 192; $le05 += $dh->{$_} if $_ <= 96; $max = $_ if $_ > $max }
    printf "  dissonant slices [%s] n=%d: <=1q %s, <=0.5q %s, max %.2f q; >4q: %d\n", $g, $dn, pct($le1,$dn), pct($le05,$dn), $max/192, sum(map { $dh->{$_} } grep { $_ > 768 } keys %$dh);
    my $rh = $dissRun{$g}{hist}; my $rnn = sum(values %$rh); my ($r1, $r05, $rmax) = (0,0,0); for (keys %$rh) { $r1 += $rh->{$_} if $_ <= 192; $r05 += $rh->{$_} if $_ <= 96; $rmax = $_ if $_ > $rmax }
    printf "  dissonant RUNS  [%s] n=%d: <=1q %s, <=0.5q %s, max %.2f q; >4q: %d\n", $g, $rnn, pct($r1,$rnn), pct($r05,$rnn), $rmax/192, sum(map { $rh->{$_} } grep { $_ > 768 } keys %$rh);
    printf "  vocabulary vs bass [%s], time-weighted over %d ticks: %s\n", $g, $vocAll{$g}, join(', ', map { "$_ ".pct($voc{$g}{$_}, $vocAll{$g}) } sort keys %{$voc{$g}}); }
print "\n== 14.5 cadence-proximity baseline (resolved suspension cadences, +-2 quarters)\n";
printf "  slices by count (start in window) %s; by ticks %s; T slices by count %s; T by ticks %s; slices overlap-window by count %s; by ticks %s\n", pct($near{slices}//0,$nslices), pct($near{ticks}//0,$all), pct($near{Tslices}//0,$classN{T}), pct($near{Tticks}//0,$T), pct($near{slicesOverlap}//0,$nslices), pct($near{ticksOverlap}//0,$all);
