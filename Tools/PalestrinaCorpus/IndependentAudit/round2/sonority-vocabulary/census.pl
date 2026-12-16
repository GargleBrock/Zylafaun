#!/usr/bin/perl
# Round-2 verifier `sonority-vocabulary`. Findings 2, 3, 6, 15 (census part).
# Figure = sorted distinct nonzero (pitch - lowest pitch) mod 12, from the Pitches column of slices.csv.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';

my %BASE = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11);
sub midi { my $n = shift; my ($l, $acc, $oct) = $n =~ /^([A-G])([#b]*)(-?\d+)$/ or die "bad pitch '$n'";
    my $pc = $BASE{$l} + ($acc =~ tr/#//) - ($acc =~ tr/b//); return 12 * ($oct + 1) + $pc; }
sub csvsplit { my $l = shift; my @f; push @f, defined $1 ? $1 : $2 while $l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g; pop @f if @f && $f[-1] eq '' && $l !~ /,$/; return @f; }

open my $fh, '<', "$R/slices.csv" or die;
my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;

my (%F, @held, $total, $rows, $pcsMismatch);
my ($prevFile, $prevFig, $prevEnd, $prevPitches) = ('', '', -1, '-');
my $DISS = qr/\b(1|2|5|6|10|11)\b/;
while (my $l = <$fh>) {
    chomp $l; $rows++;
    my @f = split /,/, $l, -1;
    my ($file, $st, $du, $meas, $beat, $voices, $att, $pitches, $pcs, $class) =
        @f[map { $ix{$_} } qw(File StartTick DurTicks Measure Beat Voices Attacks Pitches Pcs Class)];
    my @m = map { midi($_) } split / /, $pitches;
    my $L = $m[0]; for (@m) { $L = $_ if $_ < $L }
    my %iv; $iv{ ($_ - $L) % 12 } = 1 for @m; delete $iv{0};
    my $fig = join ',', sort { $a <=> $b } keys %iv; $fig = '(none)' if $fig eq '';
    my %pc; $pc{ $_ % 12 } = 1 for @m;
    $pcsMismatch++ if join('+', sort { $a <=> $b } keys %pc) ne join('+', sort { $a <=> $b } split /\+/, $pcs);
    $total += $du;
    my $r = $F{$fig} //= { slices => 0, ticks => 0, durs => {}, motet => 0, runs => 0, class => {} };
    $r->{slices}++; $r->{ticks} += $du; $r->{durs}{$du}++; $r->{class}{$class}++;
    my $cat = $att >= 2 ? 'st' : $att == 1 ? 'one' : 'held';
    $r->{"${cat}_t"} += $du; $r->{"${cat}_s"}++;
    $r->{motet}++ if $file !~ /\.krn$/;
    my $newrun = ($file ne $prevFile) || ($fig ne $prevFig) || ($st != $prevEnd);
    if ($newrun) { $r->{runs}++; $r->{"runs_$cat"}++; }
    push @held, [$file, $meas, $beat, $fig, $pitches, $class, $prevPitches, $prevFig, $att, $voices] if $att == 0;
    ($prevFile, $prevFig, $prevEnd, $prevPitches) = ($file, $fig, $st + $du, $pitches);
}
close $fh;
printf "rows=%d total sounding ticks=%d distinct figures=%d Pcs-column mismatches=%d\n", $rows, $total, scalar(keys %F), $pcsMismatch // 0;

sub pct { my ($a, $b) = @_; return $b ? 100 * $a / $b : 0 }
sub median { my $durs = shift; my $n = 0; $n += $_ for values %$durs; my @k = sort { $a <=> $b } keys %$durs;
    my ($lo, $hi) = (int(($n + 1) / 2), int($n / 2) + 1); my ($c, $vlo, $vhi) = (0);
    for my $k (@k) { $c += $durs->{$k}; $vlo = $k if !defined $vlo && $c >= $lo; $vhi = $k if !defined $vhi && $c >= $hi; }
    return ($vlo + $vhi) / 2 / 192; }

# ---- Finding 2: the eight figures of section 15.4, three weightings of "struck" and "one voice"
print "\n== Finding 2: struck / one-voice shares, three weightings (time = ticks; events = slices; runs = first slice of each figure-run)\n";
printf "%-8s %7s %6s | %6s %6s %6s | %6s %6s %6s | %6s %6s %6s | %5s\n", 'figure', 'slices', 'runs', 'st%T', 'st%E', 'st%R', 'one%T', 'one%E', 'one%R', 'held%T', 'held%E', 'held#', 'med q';
for my $fig ('5,7', '3,10', '2,7', '3,7,10', '4,7,11', '2,4,7', '3,5', '4,5,7') {
    my $r = $F{$fig};
    printf "%-8s %7d %6d | %6.2f %6.2f %6.2f | %6.2f %6.2f %6.2f | %6.3f %6.3f %6d | %5.2g\n", $fig, $r->{slices}, $r->{runs},
        pct($r->{st_t} // 0, $r->{ticks}), pct($r->{st_s} // 0, $r->{slices}), pct($r->{runs_st} // 0, $r->{runs}),
        pct($r->{one_t} // 0, $r->{ticks}), pct($r->{one_s} // 0, $r->{slices}), pct($r->{runs_one} // 0, $r->{runs}),
        pct($r->{held_t} // 0, $r->{ticks}), pct($r->{held_s} // 0, $r->{slices}), $r->{held_s} // 0, median($r->{durs});
}

# ---- Finding 6 and section 15.1 slice counts: the five stale ones, with the motet's part
print "\n== Finding 6: slice counts of the five figures the auditor calls stale (total; of which in the motet)\n";
for my $fig ('4', '3', '7', '(none)', '8') { my $r = $F{$fig}; printf "%-7s slices=%d motet=%d share=%.4f\n", $fig, $r->{slices}, $r->{motet}, pct($r->{ticks}, $total); }

# ---- Finding 15: the bands of the census
my (@hi, @mid, @lo); my ($shi, $smid, $slo) = (0, 0, 0);
for my $fig (keys %F) { my $s = pct($F{$fig}{ticks}, $total);
    if ($s >= 0.7) { push @hi, $fig; $shi += $s } elsif ($s >= 0.10) { push @mid, $fig; $smid += $s } else { push @lo, $fig; $slo += $s } }
printf "\n== Finding 15 (census bands): >=0.7%%: %d figures holding %.2f%%; 0.10-0.7%%: %d holding %.2f%%; <0.10%%: %d holding %.2f%%; all=%d\n",
    scalar @hi, $shi, scalar @mid, $smid, scalar @lo, $slo, scalar(@hi) + @mid + @lo;
my @sorted = sort { $F{$b}{ticks} <=> $F{$a}{ticks} } keys %F;
printf "   17th=%s %.4f%%  18th=%s %.4f%%  ; figures at the 0.10 edge: %s\n", $sorted[16], pct($F{$sorted[16]}{ticks}, $total), $sorted[17], pct($F{$sorted[17]}{ticks}, $total),
    join(' ', map { sprintf "%s=%.4f", $_, pct($F{$_}{ticks}, $total) } grep { my $s = pct($F{$_}{ticks}, $total); $s >= 0.095 && $s < 0.115 } @sorted);

# ---- Finding 3: slices that begin with no attack (Attacks = 0)
print "\n== Finding 3: slices beginning with Attacks = 0\n";
my %byClass; $byClass{ $_->[5] }++ for @held;
printf "total held-entry slices=%d; by Class: %s\n", scalar @held, join(' ', map { "$_=$byClass{$_}" } sort keys %byClass);
my @dissHeld = grep { $_->[3] =~ $DISS } @held;
printf "held-entry slices whose figure holds a 2nd/4th/tritone/7th above the bass: %d\n", scalar @dissHeld;
for (@dissHeld) { my ($file, $meas, $beat, $fig, $pitches, $class, $pp, $pf, $att, $v) = @$_;
    printf "   %s bar %s beat %s: figure %s [%s] class %s   <- previous slice %s [%s]\n", $file, $meas, $beat, $fig, $pitches, $class, $pf, $pp; }
my @xHeld = grep { $_->[5] eq 'X' } @held;
printf "held-entry slices of Class X: %d\n", scalar @xHeld;
for (@xHeld) { printf "   %s bar %s: %s [%s] <- %s [%s]\n", @$_[0, 1, 3, 4, 7, 6] }
my @dHeld = grep { $_->[5] eq 'D-dissonant' } @held;
printf "held-entry slices of Class D-dissonant: %d\n", scalar @dHeld;
for (@dHeld) { printf "   %s bar %s: %s [%s] <- %s [%s]\n", @$_[0, 1, 3, 4, 7, 6] }
print "held-entry counts for every figure that has any, with the figure's class mix:\n";
for my $fig (sort { ($F{$b}{held_s} // 0) <=> ($F{$a}{held_s} // 0) } grep { $F{$_}{held_s} } keys %F) {
    printf "   %-10s held=%d of %d slices (%.2f%% of slices, %.2f%% of ticks) classes=%s\n", $fig, $F{$fig}{held_s}, $F{$fig}{slices},
        pct($F{$fig}{held_s}, $F{$fig}{slices}), pct($F{$fig}{held_t}, $F{$fig}{ticks}), join('/', sort keys %{ $F{$fig}{class} }); }

# ---- compare with sonority_census.csv
print "\n== sonority_census.csv against my recount\n";
open my $cf, '<', "$R/sonority_census.csv" or die; my $ch = <$cf>; $ch =~ s/^\xEF\xBB\xBF//; chomp $ch; my @ch = split /,/, $ch; my %cix; $cix{$ch[$_]} = $_ for 0..$#ch;
my ($n, $mSl, $mTk, $mSt, $mOne, $mHeld, $mMed) = (0, 0, 0, 0, 0, 0, 0); my %seen;
while (my $l = <$cf>) { chomp $l; my @f = csvsplit($l); my $fig = $f[$cix{Figure}]; $fig = '(none)' if $fig eq '' || $fig eq 'none' || $fig =~ /none/;
    my $r = $F{$fig}; unless ($r) { print "   file figure '$fig' not in my census\n"; next } $seen{$fig}++; $n++;
    $mSl++ if $f[$cix{Slices}] != $r->{slices}; $mTk++ if $f[$cix{Ticks}] != $r->{ticks};
    $mSt++ if abs($f[$cix{StruckShare}] - pct($r->{st_t} // 0, $r->{ticks})) > 0.006;
    $mOne++ if abs($f[$cix{OneVoiceShare}] - pct($r->{one_t} // 0, $r->{ticks})) > 0.006;
    $mHeld++ if abs($f[$cix{HeldShare}] - pct($r->{held_t} // 0, $r->{ticks})) > 0.006;
    $mMed++ if abs($f[$cix{MedDurQuarters}] - median($r->{durs})) > 0.001; }
printf "file rows=%d; mismatches: slices=%d ticks=%d StruckShare(time)=%d OneVoiceShare(time)=%d HeldShare(time)=%d median=%d; my figures missing from file=%d\n",
    $n, $mSl, $mTk, $mSt, $mOne, $mHeld, $mMed, scalar(grep { !$seen{$_} } keys %F);
