#!/usr/bin/perl
# Round-2 verifier `sonority-vocabulary`. Findings 1, 5, 8, 14: section 15.6 / 15.7.
# Streams: (a) raw from slices.csv, no filter; (b) raw + sandwich; (c) notes.csv minus ornaments, + sandwich (canonical); (d) removal only.
# Run = maximal stretch of one pitch-class set (inversions and re-voicings equal); a gap with nothing sounding is a general pause (GP) node that
# breaks runs, is never collapsed and never serves as the X of a sandwich. Sandwich: A-X-A, X sounding and <= 384 ticks, flanks equal -> one A.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MINIM = 384;
my %BASE = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11);
sub midi { my $n = shift; my ($l, $acc, $oct) = $n =~ /^([A-G])([#b]*)(-?\d+)$/ or die "bad pitch '$n'";
    return 12 * ($oct + 1) + $BASE{$l} + ($acc =~ tr/#//) - ($acc =~ tr/b//); }
sub csvsplit { my $l = shift; my @f; push @f, defined $1 ? $1 : $2 while $l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g; pop @f if @f && $f[-1] eq '' && $l !~ /,$/; return @f; }

# ---------- set class: most compact rotation (smallest span, then lexicographically smallest), written from 0
my %SC;
sub setclass { my $key = shift; return $SC{$key} if exists $SC{$key};
    my @s = split /\+/, $key; my $best;
    for my $r (@s) { my @v = sort { $a <=> $b } map { ($_ - $r) % 12 } @s;
        if (!defined $best) { $best = \@v; next }
        my $c = $v[-1] <=> $best->[-1]; if ($c == 0) { for my $i (0..$#v) { $c = $v[$i] <=> $best->[$i]; last if $c } } $best = \@v if $c < 0; }
    return $SC{$key} = join ',', @$best; }
my %TRIAD = ('0,4,7' => 'maj', '0,3,7' => 'min', '0,3,6' => 'dim', '0,4,8' => 'aug');
sub root { my ($key, $bassPc) = @_; my @s = split /\+/, $key; my $sc = setclass($key);
    return undef unless $TRIAD{$sc};
    if ($sc eq '0,4,8') { my $min = $s[0]; for (@s) { $min = $_ if $_ < $min } return ($min, $bassPc) }   # ambiguous: (lowest pc number, bass pc)
    for my $r (@s) { my $v = join ',', sort { $a <=> $b } map { ($_ - $r) % 12 } @s; return ($r, $r) if $v eq $sc } die "no root for $key"; }
sub motionClass { my $i = shift; return $i == 0 ? 'same' : ($i == 6 ? 'tritone' : ($i == 5 || $i == 7 ? 'fifth' : ($i == 3 || $i == 4 || $i == 8 || $i == 9 ? 'third' : 'step'))); }

# ---------- runs from segments [start, dur, pcset-key or '' for silence, bassPc]
sub runs_from_segments { my $segs = shift; my @runs;   # run = [key, dur, bassPc]; GP = ['GP', dur]
    for my $s (@$segs) { my ($st, $du, $key, $bass) = @$s;
        if ($key eq '') { if (@runs && $runs[-1][0] eq 'GP') { $runs[-1][1] += $du } else { push @runs, ['GP', $du] } next }
        if (@runs && $runs[-1][0] eq $key) { $runs[-1][1] += $du } else { push @runs, [$key, $du, $bass] } }
    return \@runs; }
sub sandwich { my ($runs, $mode) = @_; my @r = map { [@$_] } @$runs; my $coll = 0;
    if ($mode eq 'single' || $mode eq 'chain') { my $i = 0;
        while ($i + 2 <= $#r) { if ($r[$i][0] ne 'GP' && $r[$i+1][0] ne 'GP' && $r[$i+1][1] <= $MINIM && $r[$i][0] eq $r[$i+2][0]) {
                $r[$i][1] += $r[$i+1][1] + $r[$i+2][1]; splice @r, $i + 1, 2; $coll++; $i++ if $mode eq 'single'; } else { $i++ } } }
    elsif ($mode eq 'fixpoint') { my $changed = 1; while ($changed) { $changed = 0; my $i = 0;
            while ($i + 2 <= $#r) { if ($r[$i][0] ne 'GP' && $r[$i+1][0] ne 'GP' && $r[$i+1][1] <= $MINIM && $r[$i][0] eq $r[$i+2][0]) {
                    $r[$i][1] += $r[$i+1][1] + $r[$i+2][1]; splice @r, $i + 1, 2; $coll++; $changed = 1; } else { $i++ } } } }
    return (\@r, $coll); }

# ---------- tallies
my %T;   # per variant: runs, gp, trans, coll, matrix{from}{to}, rm (root motion) ...
sub tally { my ($var, $runs, $file, $mode, $final) = @_; my $t = $T{$var} //= {};
    my $isMotet = $file !~ /\.krn$/ ? 'motet' : 'kern';
    for my $i (0..$#$runs) { my $r = $runs->[$i];
        if ($r->[0] eq 'GP') { $t->{gp}++; $t->{gp_src}{$isMotet}++; } else { $t->{runs}++; $t->{runs_src}{$isMotet}++; }
        next if $i == $#$runs; my $n = $runs->[$i+1];
        $t->{trans}++; $t->{trans_src}{$isMotet}++;
        my $fc = $r->[0] eq 'GP' ? 'GP' : setclass($r->[0]); my $tc = $n->[0] eq 'GP' ? 'GP' : setclass($n->[0]);
        $t->{m}{$fc}{$tc}++; $t->{rowtot}{$fc}++;
        next if $r->[0] eq 'GP' || $n->[0] eq 'GP';
        next unless $TRIAD{$fc} && $TRIAD{$tc};
        my ($r1, $b1) = root($r->[0], $r->[2]); my ($r2, $b2) = root($n->[0], $n->[2]);
        my $hasAug = ($fc eq '0,4,8' || $tc eq '0,4,8') ? 1 : 0;
        for my $conv ('minpc', 'bass', 'noaug') { next if $conv eq 'noaug' && $hasAug;
            my $iv = $conv eq 'bass' ? ($b2 - $b1) % 12 : ($r2 - $r1) % 12; my $mc = motionClass($iv);
            $t->{rm}{$conv}{all}{n}++; $t->{rm}{$conv}{all}{$mc}++;
            $t->{rm}{$conv}{"src:$isMotet"}{n}++;
            $t->{rm}{$conv}{"mode:$mode"}{n}++; $t->{rm}{$conv}{"mode:$mode"}{$mc}++;
            $t->{rm}{$conv}{"final:$final"}{n}++; $t->{rm}{$conv}{"final:$final:$isMotet"}{n}++; }
        $t->{augpairs}++ if $hasAug; } }

# ---------- ornament keys, modes, finals
my (%orn, %kind);
{ open my $fh, '<', "$R/dissonance_events.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
  my %ORN = map { $_ => 1 } qw(passing neighbor cambiata escape anticipation);
  while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1; my $k = $f[$ix{Kind}]; next unless $ORN{$k}; $kind{$k}++;
      $orn{ join '|', $f[$ix{File}], $f[$ix{Rank}], $f[$ix{Tick}], $f[$ix{Pitch}] }++; } }
my $ornRows = 0; $ornRows += $_ for values %kind;
printf "ornament rows=%d distinct (File,Rank,Tick,Pitch) keys=%d  by kind: %s\n", $ornRows, scalar keys %orn, join(' ', map { "$_=$kind{$_}" } sort keys %kind);
my %mode; { open my $fh, '<', "$R/skeleton_entries.csv" or die; <$fh>; while (my $l = <$fh>) { my @f = split /,/, $l; $mode{$f[0]} = $f[1] } }
my %final; { open my $fh, '<', "$R/cadences.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
  while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1; $final{ $f[0] } = ($f[$ix{Pc}] - $f[$ix{DegreeRelFinal}]) % 12; } }

# ---------- (a)/(b): raw from slices.csv; also adjacent-triad SLICE pairs
my (%lastBass, $slicePairsAll, $slicePairsDiffSet, $slicePairsDiffRoot, $slicePairsNoAug);
{ open my $fh, '<', "$R/slices.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
  my ($cur, @segs, $prevEnd, $prevKey, $prevBass);
  my $flush = sub { return unless @segs; my $fin = $final{$cur} // $lastBass{$cur};
      my $runs = runs_from_segments(\@segs); tally('a_raw_nofilter', $runs, $cur, $mode{$cur}, $fin);
      my ($rs, $c) = sandwich($runs, 'chain'); tally('b_raw_sandwich_chain', $rs, $cur, $mode{$cur}, $fin); $T{b_raw_sandwich_chain}{coll} += $c;
      ($rs, $c) = sandwich($runs, 'single'); tally('b_raw_sandwich_single', $rs, $cur, $mode{$cur}, $fin); $T{b_raw_sandwich_single}{coll} += $c;
      ($rs, $c) = sandwich($runs, 'fixpoint'); tally('b_raw_sandwich_fixpoint', $rs, $cur, $mode{$cur}, $fin); $T{b_raw_sandwich_fixpoint}{coll} += $c;
      @segs = (); };
  while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1; my ($file, $st, $du, $pitches) = @f[ $ix{File}, $ix{StartTick}, $ix{DurTicks}, $ix{Pitches} ];
      if (defined $cur && $file ne $cur) { $flush->(); $prevEnd = undef; $prevKey = undef; }
      $cur = $file;
      my @m = map { midi($_) } split / /, $pitches; my $L = $m[0]; for (@m) { $L = $_ if $_ < $L } my %pc; $pc{ $_ % 12 } = 1 for @m;
      my $key = join '+', sort { $a <=> $b } keys %pc; $lastBass{$file} = $L % 12;
      if (defined $prevEnd && $st > $prevEnd) { push @segs, [$prevEnd, $st - $prevEnd, '', undef]; $prevKey = undef; }
      push @segs, [$st, $du, $key, $L % 12];
      # adjacent triad slice pairs (no gap between)
      if (defined $prevKey && $TRIAD{ setclass($prevKey) } && $TRIAD{ setclass($key) }) { $slicePairsAll++; $slicePairsDiffSet++ if $prevKey ne $key;
          my ($r1) = root($prevKey, $prevBass); my ($r2) = root($key, $L % 12); $slicePairsDiffRoot++ if $r1 != $r2;
          $slicePairsNoAug++ if setclass($prevKey) ne '0,4,8' && setclass($key) ne '0,4,8'; }
      $prevEnd = $st + $du; $prevKey = $key; $prevBass = $L % 12; }
  $flush->(); }
printf "adjacent complete-triad SLICE pairs in the raw slice stream: all=%d, different pc-set=%d, different root=%d, neither augmented=%d\n", $slicePairsAll, $slicePairsDiffSet, $slicePairsDiffRoot, $slicePairsNoAug;

# ---------- (c)/(d): rebuilt from notes.csv, with and without ornament removal
my ($removed, $notesSeen) = (0, 0);
{ open my $fh, '<', "$R/notes.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
  my ($cur, @notes);
  my $timeline = sub { my $notes = shift; my %ev; for (@$notes) { my ($on, $du, $p) = @$_; push @{ $ev{$on} }, [1, $p]; push @{ $ev{$on + $du} }, [-1, $p]; }
      my @t = sort { $a <=> $b } keys %ev; my (%snd, @seg);
      for my $i (0..$#t) { for (@{ $ev{ $t[$i] } }) { my ($d, $p) = @$_; $snd{$p} += $d; delete $snd{$p} if $snd{$p} <= 0; }
          last if $i == $#t; my @ps = sort { $a <=> $b } keys %snd;
          if (@ps) { my %pc; $pc{ $_ % 12 } = 1 for @ps; push @seg, [$t[$i], $t[$i+1] - $t[$i], join('+', sort { $a <=> $b } keys %pc), $ps[0] % 12]; }
          else { push @seg, [$t[$i], $t[$i+1] - $t[$i], '', undef] } }
      return \@seg; };
  my $flush = sub { return unless @notes; my $fin = $final{$cur} // $lastBass{$cur};
      my $rawRuns = runs_from_segments($timeline->(\@notes)); tally('a2_raw_from_notes', $rawRuns, $cur, $mode{$cur}, $fin);
      my @kept = grep { !$orn{ join '|', $cur, $_->[3], $_->[0], $_->[2] } } @notes; $removed += @notes - @kept;
      my $runs = runs_from_segments($timeline->(\@kept)); tally('d_removal_only', $runs, $cur, $mode{$cur}, $fin);
      my ($rs, $c) = sandwich($runs, 'chain'); tally('c_canonical_chain', $rs, $cur, $mode{$cur}, $fin); $T{c_canonical_chain}{coll} += $c;
      ($rs, $c) = sandwich($runs, 'single'); tally('c_canonical_single', $rs, $cur, $mode{$cur}, $fin); $T{c_canonical_single}{coll} += $c;
      ($rs, $c) = sandwich($runs, 'fixpoint'); tally('c_canonical_fixpoint', $rs, $cur, $mode{$cur}, $fin); $T{c_canonical_fixpoint}{coll} += $c;
      @notes = (); };
  while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1; my $file = $f[$ix{File}];
      if (defined $cur && $file ne $cur) { $flush->() } $cur = $file; $notesSeen++;
      push @notes, [ $f[$ix{OnTick}], $f[$ix{DurTicks}], $f[$ix{Pitch}], $f[$ix{Rank}] ]; }
  $flush->(); }
printf "notes read=%d; ornament notes removed=%d\n", $notesSeen, $removed;

# ---------- report
print "\n== Finding 1 / 5: run, GP, transition and collapse counts by variant (document: canonical 205,424 / 204,252 / 147 GP / 21,706 collapses; raw 220,101 / 218,917; file: canonical 204,259 with 146 GP, raw 218,924 with 134 GP)\n";
for my $v (sort keys %T) { my $t = $T{$v};
    printf "   %-26s runs=%d (motet %d) GP=%d transitions=%d (motet %d) collapses=%s\n", $v, $t->{runs}, $t->{runs_src}{motet} // 0, $t->{gp} // 0, $t->{trans}, $t->{trans_src}{motet} // 0, $t->{coll} // '-'; }
printf "   raw/canonical run ratio: with sandwich %.3f; without %.3f\n", $T{b_raw_sandwich_chain}{runs} / $T{c_canonical_chain}{runs}, $T{a_raw_nofilter}{runs} / $T{c_canonical_chain}{runs};

# file matrix
my (%FM, %Frow, %Fname);
{ open my $fh, '<', "$R/sonority_transitions.csv" or die; <$fh>; while (my $l = <$fh>) { chomp $l; my ($rd, $fs, $fn, $ts, $tn, $c) = csvsplit($l);
    $fs = 'GP' if $fn =~ /pause/i; $ts = 'GP' if $tn =~ /pause/i; $FM{$rd}{$fs}{$ts} = $c; $Frow{$rd}{$fs} += $c; $Fname{$fs} = $fn; $Fname{$ts} = $tn; } }
sub compare { my ($var, $rd) = @_; my $m = $T{$var}{m}; my ($cells, $match, $missing) = (0, 0, 0);
    for my $f (keys %{ $FM{$rd} }) { for my $t (keys %{ $FM{$rd}{$f} }) { $cells++; $match++ if ($m->{$f}{$t} // 0) == $FM{$rd}{$f}{$t}; } }
    for my $f (keys %$m) { for my $t (keys %{ $m->{$f} }) { $missing++ unless exists $FM{$rd}{$f}{$t} } }
    my $rowsMatch = 0; my $rows = 0; for my $f (keys %{ $Frow{$rd} }) { $rows++; $rowsMatch++ if ($T{$var}{rowtot}{$f} // 0) == $Frow{$rd}{$f} }
    printf "   %-26s vs file '%s': cells %d of %d equal; my cells absent from file %d; row totals %d of %d equal\n", $var, $rd, $match, $cells, $missing, $rowsMatch, $rows; }
print "\n== cell-by-cell comparison with sonority_transitions.csv\n";
compare('a_raw_nofilter', 'raw'); compare('b_raw_sandwich_chain', 'raw'); compare('b_raw_sandwich_single', 'raw'); compare('b_raw_sandwich_fixpoint', 'raw');
compare('d_removal_only', 'canonical'); compare('c_canonical_chain', 'canonical'); compare('c_canonical_single', 'canonical'); compare('c_canonical_fixpoint', 'canonical');

my @EIGHT = ('0,4,7', '0,3,7', '0,4', '0,3', '0,5', '0,2,7', '0', '0,3,6');
my %DOCROW = ('0,4,7' => 53872, '0,3,7' => 41790, '0,4' => 20588, '0,3' => 18982, '0,5' => 18663, '0,2,7' => 8911, '0' => 7670, '0,3,6' => 5874);
my $CAN = 'c_canonical_fixpoint'; my $RAW = 'b_raw_sandwich_fixpoint';
print "\n== Finding 5: the eight row totals, canonical (document / file / mine [fixpoint], of which motet)\n";
for my $c (@EIGHT) { printf "   %-6s %-22s doc=%6d file=%6d mine=%6d\n", $c, $Fname{$c} // '?', $DOCROW{$c}, $Frow{canonical}{$c} // 0, $T{$CAN}{rowtot}{$c} // 0; }
print "   file class names: ", join('; ', map { "$_=$Fname{$_}" } sort keys %Fname), "\n";
print "   rows where my fixpoint total differs from the file's (class: mine / file):\n";
for my $spec ([$CAN, 'canonical'], [$RAW, 'raw']) { my ($v, $rd) = @$spec; my %all = (%{ $Frow{$rd} }, %{ $T{$v}{rowtot} });
    for my $c (sort keys %all) { my ($m, $f) = ($T{$v}{rowtot}{$c} // 0, $Frow{$rd}{$c} // 0); printf "      %-9s %-14s %s: mine=%d file=%d\n", $rd, $c, $Fname{$c} // '(not in file)', $m, $f if $m != $f; } }

print "\n== Finding 8: root motion between adjacent complete triads (canonical, fixpoint sandwich = the file's construction)\n";
for my $conv ('minpc', 'bass', 'noaug') { my $a = $T{$CAN}{rm}{$conv}{all}; my $n = $a->{n};
    printf "   %-6s n=%d  fifth %.2f%% step %.2f%% third %.2f%% tritone %.2f%% same %.2f%%  | kern-only n=%d motet n=%d | final G kern-only n=%d, G all n=%d\n", $conv, $n,
        map({ 100 * ($a->{$_} // 0) / $n } qw(fifth step third tritone same)), $T{$CAN}{rm}{$conv}{'src:kern'}{n} // 0, $T{$CAN}{rm}{$conv}{'src:motet'}{n} // 0,
        $T{$CAN}{rm}{$conv}{'final:7:kern'}{n} // 0, $T{$CAN}{rm}{$conv}{'final:7'}{n} // 0; }
printf "   pairs involving an augmented triad: %d\n", $T{$CAN}{augpairs} // 0;
print "   by mode (n with aug admitted, minpc root / n without aug; fifth-class % both):\n";
for my $m (qw(Dorian Mixolydian Aeolian Lydian Ionian Phrygian unclassified unknown)) { my $a = $T{$CAN}{rm}{minpc}{"mode:$m"}; my $b = $T{$CAN}{rm}{noaug}{"mode:$m"}; next unless $a;
    printf "      %-12s n=%d fifth %.1f%% step %.1f%% third %.1f%% tritone %.1f%%  | no-aug n=%d fifth %.1f%%\n", $m, $a->{n}, map({ 100 * ($a->{$_} // 0) / $a->{n} } qw(fifth step third tritone)), $b->{n}, 100 * ($b->{fifth} // 0) / $b->{n}; }
for my $v ($RAW, 'a_raw_nofilter') { for my $conv ('minpc', 'noaug') { my $a = $T{$v}{rm}{$conv}{all}; printf "   %-24s %-6s n=%d fifth %.2f%%\n", $v, $conv, $a->{n}, 100 * ($a->{fifth} // 0) / $a->{n}; } }

print "\n== Finding 14: major-triad row, share sent to 'other' under two column sets\n";
sub topEight { my $rowtot = shift; my @c = sort { $rowtot->{$b} <=> $rowtot->{$a} } grep { $_ ne 'GP' } keys %$rowtot; return @c[0..7]; }
for my $spec ([$CAN, 'canonical'], [$RAW, 'raw']) { my ($v, $rd) = @$spec;
    my @mine = topEight($T{$v}{rowtot}); my @file = topEight($Frow{$rd});
    printf "   %s eight commonest (mine): %s\n   %s eight commonest (file): %s\n", $rd, join(' ', @mine), $rd, join(' ', @file); }
my @rawEight = topEight($Frow{raw}); my @canEight = topEight($Frow{canonical});
for my $spec (['raw', \@rawEight, 'raw-own eight'], ['raw', \@canEight, 'canonical eight'], ['canonical', \@canEight, 'canonical eight']) { my ($rd, $set, $label) = @$spec;
    my $row = $FM{$rd}{'0,4,7'}; my $n = $Frow{$rd}{'0,4,7'}; my $in = 0; $in += $row->{$_} // 0 for @$set;
    printf "   file %-9s major-triad row n=%d: other against %-16s = %.2f%%\n", $rd, $n, $label, 100 * ($n - $in) / $n; }
printf "   file raw row totals: 4/2 set (0,2,6,9? see names) and unison: %s\n", join(' ', map { "$_=" . ($Frow{raw}{$_} // 0) } ('0,2,5,8', '0,2,6,9', '0,3,5,8', '0,2,5,9', '0'));
