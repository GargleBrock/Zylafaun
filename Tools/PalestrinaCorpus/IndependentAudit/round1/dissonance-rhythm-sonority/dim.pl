#!/usr/bin/perl
# dim.pl -- recompute section 14 (and the diminished-triad figures of 6.3) from diminished_triads.csv,
# plus the two time shares (of triad time, of sounding time) from slices.csv.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub header { my ($fh) = @_; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %i; $i{$h[$_]} = $_ for 0..$#h; return %i; }
sub pct { my ($a, $b) = @_; return $b ? sprintf("%.2f%%", 100*$a/$b) : 'n/a'; }

open my $D, '<', "$R/diminished_triads.csv" or die; my %i = header($D);
my ($n, $slices, $quarters) = (0, 0, 0); my (%files, %inv, %invQ, %beat, %voices, %tol, %tolByInv, %voicing, %dbl, %res, %resByVoicing, %pre, %fol, %onset, %near, %durHist);
my (%appL, %appU, %depL, %depU); my $maxDur = 0; my $maxRow = '';
my @cat = ();
sub approachCat { my ($v) = @_; return $v if $v =~ /^[a-z]/; my $s = abs($v); return 'held(0)' if $s == 0; return 'step' . ($v > 0 ? '-up' : '-down') if $s <= 2; return 'third' if $s <= 4; return 'leap>=5'; }
while (my $l = <$D>) {
    $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; $n++;
    my $q = ($f[$i{EndTick}] - $f[$i{StartTick}]) / 192; $quarters += $q; $slices += $f[$i{Slices}]; $files{$f[$i{File}]}++;
    if ($q > $maxDur) { $maxDur = $q; $maxRow = "$f[$i{File}] m.$f[$i{Measure}] beat $f[$i{Beat}]"; }
    $durHist{$q}++;
    my $inv = $f[$i{Inversion}]; $inv{$inv}++; $invQ{$inv} += $q;
    $beat{$f[$i{BeatClass}]}++; $voices{$f[$i{VoicesSounding}]}++;
    $tol{$f[$i{TritoneOverLowestVoice}]}++; $tolByInv{$inv}{$f[$i{TritoneOverLowestVoice}]}++;
    $voicing{$f[$i{TritoneVoicing}]}++; $dbl{$f[$i{DoubledMember}]}++;
    $res{$f[$i{Resolution}]}++; $resByVoicing{$f[$i{TritoneVoicing}]}{$f[$i{Resolution}]}++;
    $pre{$f[$i{PrecedeClass}]}++; $fol{$f[$i{FollowClass}]}++; $onset{$f[$i{Onset}]}++; $near{$f[$i{NearCadence}]}++;
    $appL{approachCat($f[$i{LowerApproach}])}++; $appU{approachCat($f[$i{UpperApproach}])}++;
    $depL{approachCat($f[$i{LowerDeparture}])}++; $depU{approachCat($f[$i{UpperDeparture}])}++;
}
close $D;
printf "runs %d, slices %d, movements with a run %d, quarters %.1f\n", $n, $slices, scalar(keys %files), $quarters;
printf "longest run %.2f quarters at %s\n", $maxDur, $maxRow;
my $le2 = 0; my $le1 = 0; for (keys %durHist) { $le2 += $durHist{$_} if $_ <= 2; $le1 += $durHist{$_} if $_ <= 1; }
printf "duration <= 2q: %d (%s); <= 1q: %d (%s)\n", $le2, pct($le2,$n), $le1, pct($le1,$n);
print "duration histogram: ", join(', ', map { "$_ q: $durHist{$_}" } sort { $a <=> $b } keys %durHist), "\n";
print "inversion runs: ", join(', ', map { "$_ $inv{$_} (".pct($inv{$_},$n).")" } sort keys %inv), "\n";
print "inversion quarters: ", join(', ', map { sprintf("%s %.1f (%s)", $_, $invQ{$_}, pct($invQ{$_},$quarters)) } sort keys %invQ), "\n";
print "beat class: ", join(', ', map { "$_ $beat{$_} (".pct($beat{$_},$n).")" } sort keys %beat), "\n";
print "voices sounding: ", join(', ', map { "${_}v $voices{$_} (".pct($voices{$_},$n).")" } sort keys %voices), "\n";
print "tritone over lowest voice: ", join(', ', map { "$_ $tol{$_} (".pct($tol{$_},$n).")" } sort keys %tol), "\n";
for my $inv (sort keys %tolByInv) { my $t = 0; $t += $_ for values %{$tolByInv{$inv}}; printf "  tritone over lowest, %s: True %d of %d (%s)\n", $inv, $tolByInv{$inv}{True} // 0, $t, pct($tolByInv{$inv}{True} // 0, $t); }
print "voicing: ", join(', ', map { "$_ $voicing{$_} (".pct($voicing{$_},$n).")" } sort keys %voicing), "\n";
print "doubled member: ", join(', ', map { "$_ $dbl{$_} (".pct($dbl{$_},$n).")" } sort keys %dbl), "\n";
my $tri = ($dbl{fifth}//0) + ($dbl{root}//0) + ($dbl{several}//0); printf "tritone member doubled (fifth+root+several): %d (%s); fifth+root only: %s\n", $tri, pct($tri,$n), pct(($dbl{fifth}//0)+($dbl{root}//0), $n);
print "resolution: ", join(', ', map { "$_ $res{$_} (".pct($res{$_},$n).")" } sort keys %res), "\n";
for my $v (sort keys %resByVoicing) { my $t = 0; $t += $_ for values %{$resByVoicing{$v}}; print "  $v (n=$t): ", join(', ', map { "$_ ".pct($resByVoicing{$v}{$_},$t) } sort keys %{$resByVoicing{$v}}), "\n"; }
print "precede: ", join(', ', map { "$_ $pre{$_} (".pct($pre{$_},$n).")" } sort keys %pre), "\n";
print "follow: ", join(', ', map { "$_ $fol{$_} (".pct($fol{$_},$n).")" } sort keys %fol), "\n";
print "onset: ", join(', ', map { "$_ $onset{$_} (".pct($onset{$_},$n).")" } sort keys %onset), "\n";
print "near cadence: ", join(', ', map { "$_ $near{$_} (".pct($near{$_},$n).")" } sort keys %near), "\n";
for my $pair (['lower approach', \%appL], ['upper approach', \%appU], ['lower departure', \%depL], ['upper departure', \%depU]) {
    my ($nm, $h) = @$pair; print "$nm: ", join(', ', map { "$_ $h->{$_} (".pct($h->{$_},$n).")" } sort keys %$h), "\n";
    my $step = ($h->{'step-up'}//0) + ($h->{'step-down'}//0); printf "   combined step %s\n", pct($step,$n);
}

# time shares from slices.csv
open my $S, '<', "$R/slices.csv" or die; my %si = header($S);
my ($all, $T, $dim, $Tv3, $allv3) = (0,0,0,0,0);
while (my $l = <$S>) { $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; my $d = $f[$si{DurTicks}]; $all += $d;
    if ($f[$si{Class}] eq 'T') { $T += $d; $dim += $d if $f[$si{Quality}] eq 'dim'; } }
close $S;
printf "slices: sounding ticks %d (%.1f q); triad ticks %d; dim ticks %d (%.1f q) = %s of triad time, %s of sounding time\n", $all, $all/192, $T, $dim, $dim/192, pct($dim,$T), pct($dim,$all);
