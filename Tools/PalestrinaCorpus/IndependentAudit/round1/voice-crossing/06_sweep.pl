#!/usr/bin/perl
# 06_sweep.pl -- recompute voice crossing from notes.csv alone, in both frames.
#   Score frame: a pair (A written above B, ScoreIndex a < b) is CROSSED at an instant when A's sounding
#   pitch is strictly below B's; UNISON when equal; WRITTEN when A is above. An episode is a maximal
#   continuously-crossed span; a rest in either voice ends it.
#   Rank frame: the same pair ordered by Rank (0 = highest mean pitch); 'inverted' = rank-upper sounds below.
#   For pairs whose rank order disagrees with written order, the rank-frame inverted runs are the score-frame
#   WRITTEN runs, so those are written out too.
# Outputs (in this folder): vc_pairs.csv, vc_episodes.csv, vc_station.csv, and a summary on stdout.
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $out = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/voice-crossing';
sub openCsv { my ($name) = @_; open my $fh, '<', "$res/$name" or die "$name: $!";
  my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix); }

# ---- section 13 spans -> arrival ticks per file (for station regimes) ----
my %arr;
{ my ($fh, $ix) = openCsv('positional_spans.csv');
  while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1; push @{$arr{$v[$ix->{File}]}}, $v[$ix->{EndTick}]; }
  close $fh;
  for (keys %arr) { my %u; @{$arr{$_}} = sort { $a <=> $b } grep { !$u{$_}++ } @{$arr{$_}}; } }
sub regime { my ($f, $t, $openWins) = @_;      # $t may be fractional (midpoint) -> no boundary ambiguity
  my $A = $arr{$f}; return 'no-arrivals' unless $A && @$A;
  return 'after-last-arrival' if $t >= $A->[-1];
  my $next; for my $a (@$A) { if ($a > $t) { $next = $a; last; } }
  my $d = $next - $t;
  my $prox = $d <= 384 ? 'arrival' : $d <= 768 ? 'suspension' : $d <= 1536 ? 'approach' : 'body';
  if ($t < $A->[0]) { return $openWins ? 'opening' : ($prox eq 'body' ? 'opening' : $prox); }
  return $prox; }

open my $PO, '>', "$out/vc_pairs.csv" or die; print $PO join(',', qw(File UpperSI LowerSI UpperName LowerName UpperRank LowerRank UpperPos LowerPos NVoices BothTicks CrossedTicks UnisonTicks WrittenTicks CrossedEpisodes WrittenEpisodes)), "\n";
open my $EO, '>', "$out/vc_episodes.csv" or die; print $EO join(',', qw(File UpperSI LowerSI State StartTick EndTick DurTicks MaxDepth AAttack BAttack AFromRest BFromRest ExitRest ExitAAttack ExitBAttack NextState SinceAEntry AEntryFirst SinceBEntry BEntryFirst PosATime PosAIdx PosAIdx2 PosBTime PosBIdx PosBIdx2 StationV1 StationV2)), "\n";

my ($fh, $ix) = openCsv('notes.csv');
my ($curFile, %V, %done, %stat, %reg);
while (my $l = <$fh>) {
  $l =~ s/\r?\n$//; next if $l eq '';
  my @v = split /,/, $l, -1;
  my $f = $v[$ix->{File}];
  if (!defined $curFile || $f ne $curFile) { process($curFile) if defined $curFile; die "notes.csv not grouped by File ($f reappears)" if $done{$f}++; $curFile = $f; %V = (); }
  my $si = $v[$ix->{ScoreIndex}];
  my $vv = $V{$si} ||= { rank=>$v[$ix->{Rank}], name=>$v[$ix->{Voice}], pos=>$v[$ix->{Position}], notes=>[] };
  push @{$vv->{notes}}, [ $v[$ix->{OnTick}], $v[$ix->{OnTick}] + $v[$ix->{DurTicks}], $v[$ix->{Pitch}], $v[$ix->{PhraseIndex}] ];
  $stat{rows}++;
}
process($curFile);
close $fh; close $PO; close $EO;

open my $SO, '>', "$out/vc_station.csv" or die; print $SO "Variant,Regime,BothTicks,CrossedTicks,UnisonTicks,EpisodesStartingLE,EpisodesStartingLT\n";
for my $var (sort keys %reg) { for my $r (sort keys %{$reg{$var}}) { my $x = $reg{$var}{$r};
  print $SO join(',', $var, $r, $x->{both}||0, $x->{cr}||0, $x->{un}||0, $x->{epLE}||0, $x->{epLT}||0), "\n"; } }
close $SO;
printf "rows %d; files %d; voices %d; files with Rank==ScoreIndex throughout %d; within-voice overlaps truncated %d; zero-length notes dropped %d; state changes without an attack %d; pairs %d; crossed episodes %d (adjacent %d); written runs output %d\n",
  $stat{rows}, $stat{files}, $stat{voices}, $stat{frameAgree}, $stat{overlap}||0, $stat{zero}||0, $stat{noAttack}||0, $stat{pairs}, $stat{crossedEp}||0, $stat{crossedEpAdj}||0, $stat{writtenEp}||0;

sub process {
  my ($f) = @_;
  my @sis = sort { $a <=> $b } keys %V; my $n = @sis;
  $stat{files}++; $stat{voices} += $n;
  for my $i (0..$n-1) { die "$f: ScoreIndex not dense" if $sis[$i] != $i; }
  my $agree = 1;
  for my $si (@sis) {
    my $vv = $V{$si}; $agree = 0 if $vv->{rank} != $si;
    my @notes = sort { $a->[0] <=> $b->[0] || $a->[1] <=> $b->[1] } @{$vv->{notes}};
    my (@seg, $lastEntry, $lastEntryFirst);
    for my $nt (@notes) {
      next if $nt->[1] <= $nt->[0];
      if (@seg && $seg[-1][1] > $nt->[0]) { $stat{overlap}++; $seg[-1][1] = $nt->[0]; if ($seg[-1][1] <= $seg[-1][0]) { pop @seg; $stat{zero}++; } }
      my $fromRest = (!@seg || $seg[-1][1] < $nt->[0]) ? 1 : 0;
      if ($fromRest) { $lastEntry = $nt->[0]; $lastEntryFirst = @seg ? 0 : 1; }
      # 0 start, 1 end, 2 pitch, 3 phrase, 4 fromRest, 5 noteIndexInPhrase (later), 6 lastEntry, 7 lastEntryFirst
      push @seg, [ $nt->[0], $nt->[1], $nt->[2], $nt->[3], $fromRest, 0, $lastEntry, $lastEntryFirst ];
    }
    my (%ph, %k);
    for my $s (@seg) { my $p = $ph{$s->[3]} ||= [ $s->[0], $s->[1], 0 ]; $p->[0] = $s->[0] if $s->[0] < $p->[0]; $p->[1] = $s->[1] if $s->[1] > $p->[1]; $p->[2]++; $s->[5] = $k{$s->[3]}++; }
    $vv->{seg} = \@seg; $vv->{ph} = \%ph;
  }
  $stat{frameAgree} += $agree;
  my @bnd; { my %u; for my $at (@{$arr{$f} || []}) { $u{$at - $_}++ for (0, 384, 768, 1536); } @bnd = sort { $a <=> $b } keys %u; }
  for my $i (0..$n-2) { for my $j ($i+1..$n-1) { sweep($f, $i, $j, $n, \@bnd); } }
}

sub phrasePos { my ($vv, $seg, $t) = @_; my $p = $vv->{ph}{$seg->[3]};
  my $len = $p->[1] - $p->[0]; my $pt = $len > 0 ? ($t - $p->[0]) / $len : 0;
  my $pi = $p->[2] > 1 ? $seg->[5] / ($p->[2] - 1) : 0; my $pi2 = $seg->[5] / $p->[2];
  return (sprintf('%.4f', $pt), sprintf('%.4f', $pi), sprintf('%.4f', $pi2)); }

sub sweep {
  my ($f, $ua, $ub, $n, $bnd) = @_;     # $ua/$ub: never $a/$b, which would shadow sort's variables
  my ($VA, $VB) = ($V{$ua}, $V{$ub}); my ($SA, $SB) = ($VA->{seg}, $VB->{seg});
  my $adjacent = ($ub - $ua == 1) ? 1 : 0;
  my $rankInverted = ($VA->{rank} > $VB->{rank}) ? 1 : 0;
  $stat{pairs}++;
  my %t; for (@$SA, @$SB) { $t{$_->[0]}++; $t{$_->[1]}++; } if ($adjacent) { $t{$_}++ for @$bnd; }
  my @T = sort { $a <=> $b } keys %t;
  my ($ia, $ib) = (0, 0);
  my ($both, $cr, $un, $wr, $crEp, $wrEp) = (0,0,0,0,0,0);
  my $run;   # current run: {state,start,depth,...}
  my $closeRun = sub { my ($t, $state, $sa, $sb) = @_;   # new state begins at $t
    return unless $run;
    my $exitRest = ($state eq 'none') ? 1 : 0;
    my $exA = ($sa && $sa->[0] == $t) ? 1 : 0; my $exB = ($sb && $sb->[0] == $t) ? 1 : 0;
    my $dur = $t - $run->{start};
    if ($run->{state} eq 'crossed') { $crEp++; $stat{crossedEp}++; $stat{crossedEpAdj}++ if $adjacent; } else { $wrEp++; }
    if ($run->{state} eq 'crossed' || $rankInverted) {
      $stat{writtenEp}++ if $run->{state} eq 'written';
      print $EO join(',', $f, $ua, $ub, $run->{state}, $run->{start}, $t, $dur, $run->{depth}, @{$run->{entry}}, $exitRest, $exA, $exB, $state, @{$run->{since}}, @{$run->{pos}}, @{$run->{station}}), "\n"; }
    if ($adjacent && $run->{state} eq 'crossed') {
      for my $ow (1, 0) { my $v = "v$ow"; $reg{$v}{$run->{station}[$ow ? 0 : 1]}{epLE}++;
        # strict (<) classification of the start tick
        my $A = $arr{$f}; my $st = $run->{start}; my $r;
        if (!$A || !@$A) { $r = 'no-arrivals' } elsif ($st >= $A->[-1]) { $r = 'after-last-arrival' } else {
          my $next; for my $x (@$A) { if ($x > $st) { $next = $x; last; } } my $d = $next - $st;
          my $prox = $d < 384 ? 'arrival' : $d < 768 ? 'suspension' : $d < 1536 ? 'approach' : 'body';
          $r = ($st < $A->[0]) ? ($ow ? 'opening' : ($prox eq 'body' ? 'opening' : $prox)) : $prox; }
        $reg{$v}{$r}{epLT}++; } }
    undef $run; };
  for my $k (0..$#T-1) {
    my ($t0, $t1) = ($T[$k], $T[$k+1]);
    while ($ia < @$SA && $SA->[$ia][1] <= $t0) { $ia++; }
    while ($ib < @$SB && $SB->[$ib][1] <= $t0) { $ib++; }
    my $sa = ($ia < @$SA && $SA->[$ia][0] <= $t0) ? $SA->[$ia] : undef;
    my $sb = ($ib < @$SB && $SB->[$ib][0] <= $t0) ? $SB->[$ib] : undef;
    my $state = (!$sa || !$sb) ? 'none' : $sa->[2] < $sb->[2] ? 'crossed' : $sa->[2] == $sb->[2] ? 'unison' : 'written';
    my $dur = $t1 - $t0;
    if ($state ne 'none') {
      $both += $dur; $cr += $dur if $state eq 'crossed'; $un += $dur if $state eq 'unison'; $wr += $dur if $state eq 'written';
      if ($adjacent) { my $mid = $t0 + 0.5; for my $ow (1, 0) { my $r = regime($f, $mid, $ow); my $x = $reg{"v$ow"}{$r} ||= {}; $x->{both} += $dur; $x->{cr} += $dur if $state eq 'crossed'; $x->{un} += $dur if $state eq 'unison'; } } }
    if ($run && $state ne $run->{state}) { $closeRun->($t0, $state, $sa, $sb); }
    if (!$run && ($state eq 'crossed' || $state eq 'written')) {
      my $aAt = ($sa->[0] == $t0) ? 1 : 0; my $bAt = ($sb->[0] == $t0) ? 1 : 0;
      $stat{noAttack}++ unless $aAt || $bAt;
      $run = { state => $state, start => $t0, depth => 0,
        entry => [ $aAt, $bAt, ($aAt && $sa->[4]) ? 1 : 0, ($bAt && $sb->[4]) ? 1 : 0 ],
        since => [ $t0 - $sa->[6], $sa->[7], $t0 - $sb->[6], $sb->[7] ],
        pos => [ phrasePos($VA, $sa, $t0), phrasePos($VB, $sb, $t0) ],
        station => [ regime($f, $t0, 1), regime($f, $t0, 0) ] }; }
    if ($run) { my $d = abs($sa->[2] - $sb->[2]); $run->{depth} = $d if $d > $run->{depth}; }
  }
  $closeRun->($T[-1], 'none', undef, undef) if $run;
  print $PO join(',', $f, $ua, $ub, $VA->{name}, $VB->{name}, $VA->{rank}, $VB->{rank}, $VA->{pos}, $VB->{pos}, $n, $both, $cr, $un, $wr, $crEp, $wrEp), "\n";
}
