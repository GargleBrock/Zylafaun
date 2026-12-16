#!/usr/bin/perl
# 11_position_midpoint.pl -- phrase position = (episode midpoint - phrase first onset) / (phrase last onset - first onset), capped at 1,
# phrase = the PhraseIndex of the note sounding at the episode start. Recomputed from notes.csv for all my rank-frame episodes
# and compared with crossing_rank_episodes.csv; then the section 8.1 decile claims from my own values.
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $out = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/voice-crossing';
sub openCsv { my ($path) = @_; open my $fh, '<', $path or die "$path: $!";
  my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix); }
sub row { my ($l, $ix) = @_; $l =~ s/\r?\n$//; return undef if $l eq ''; my @v = split /,/, $l, -1; my %r; $r{$_} = $v[$ix->{$_}] for keys %$ix; return \%r; }
sub norm { my $s = lc shift; $s =~ s/\s+//g; $s =~ s/\d+$//; return $s; }
sub pct { my ($x, $y) = @_; return $y ? sprintf('%.2f%%', 100*$x/$y) : 'n/a'; }

# pairs -> rank kind, inversion
my (@pairs, %ranks, %MP);
{ my ($fh, $ix) = openCsv("$out/vc_pairs.csv"); while (my $l = <$fh>) { my $r = row($l, $ix) or next; push @pairs, $r; $ranks{$r->{File}}{$r->{UpperRank}}++; $ranks{$r->{File}}{$r->{LowerRank}}++; } close $fh; }
my %ord; for my $f (keys %ranks) { my $i = 0; $ord{$f}{$_} = $i++ for sort { $a <=> $b } keys %{$ranks{$f}}; }
for my $r (@pairs) { my $f = $r->{File}; $r->{inv} = $r->{UpperRank} > $r->{LowerRank} ? 1 : 0;
  $r->{rkind} = norm($r->{UpperName}) eq norm($r->{LowerName}) ? 'equal-named' : abs($ord{$f}{$r->{UpperRank}} - $ord{$f}{$r->{LowerRank}}) == 1 ? 'adjacent' : 'non-adjacent';
  $r->{rkU} = $r->{inv} ? $r->{LowerName} : $r->{UpperName}; $r->{rkL} = $r->{inv} ? $r->{UpperName} : $r->{LowerName};
  $MP{"$f|$r->{UpperSI}|$r->{LowerSI}"} = $r; }
# my rank-frame episodes by file
my %EP;
{ my ($fh, $ix) = openCsv("$out/vc_episodes.csv");
  while (my $l = <$fh>) { my $r = row($l, $ix) or next; my $p = $MP{"$r->{File}|$r->{UpperSI}|$r->{LowerSI}"} or die;
    next unless ($r->{State} eq 'crossed' && !$p->{inv}) || ($r->{State} eq 'written' && $p->{inv});
    push @{$EP{$r->{File}}}, [ $r->{StartTick}, $r->{DurTicks}, $r->{MaxDepth}, $p->{inv} ? $r->{LowerSI} : $r->{UpperSI}, $p->{inv} ? $r->{UpperSI} : $r->{LowerSI}, $p ]; } close $fh; }
# analyzer rank episodes
my %RE; { my ($fh, $ix) = openCsv("$res/crossing_rank_episodes.csv");
  while (my $l = <$fh>) { my $r = row($l, $ix) or next; push @{$RE{"$r->{File}|$r->{UpperVoice}|$r->{LowerVoice}|$r->{StartTick}|$r->{DurTicks}|$r->{MaxDepthSemis}"}}, $r; } close $fh; }

my ($fh, $ix) = openCsv("$res/notes.csv");
my ($cur, %V, %stat, %dec, %one);
sub posOf { my ($vv, $t, $mid) = @_;
  my ($nt) = grep { $_->[0] <= $t && $_->[1] > $t } @{$vv->{notes}}; return undef unless $nt;
  my $p = $vv->{ph}{$nt->[3]}; my $len = $p->{lastOn} - $p->{s};
  return 1 if $len <= 0;            # one-note phrase: define as 1
  my $x = ($mid - $p->{s}) / $len; $x = 1 if $x > 1; $x = 0 if $x < 0; return $x; }
sub flush { my $f = shift; return unless defined $f;
  for my $si (keys %V) { my $vv = $V{$si}; @{$vv->{notes}} = sort { $a->[0] <=> $b->[0] } @{$vv->{notes}};
    for my $nt (@{$vv->{notes}}) { my $p = $vv->{ph}{$nt->[3]} ||= { s=>$nt->[0], lastOn=>$nt->[0] }; $p->{s} = $nt->[0] if $nt->[0] < $p->{s}; $p->{lastOn} = $nt->[0] if $nt->[0] > $p->{lastOn}; } }
  for my $e (@{$EP{$f} || []}) { my ($t, $dur, $dep, $uSI, $lSI, $p) = @$e; my $mid = $t + $dur/2;
    my $pu = posOf($V{$uSI}, $t, $mid); my $pl = posOf($V{$lSI}, $t, $mid);
    $stat{n}++; my $kind = $p->{rkind};
    for my $side (['U',$pu], ['L',$pl]) { my ($s,$x) = @$side; my $d = int($x*10); $d = 9 if $d > 9; $dec{$kind}{$s}[$d]++; $dec{ALL}{$s}[$d]++; $one{$kind}{$s}++ if $x == 1; $one{ALL}{$s}++ if $x == 1; }
    my $c = $RE{"$f|$p->{rkU}|$p->{rkL}|$t|$dur|$dep"}; if ($c && @$c) { my $ar = shift @$c; $stat{matched}++;
      $stat{uHit}++ if abs($ar->{PosInUpperPhrase} - $pu) < 0.0015; $stat{lHit}++ if abs($ar->{PosInLowerPhrase} - $pl) < 0.0015;
      push @{$stat{ex}}, sprintf('%s %s/%s t=%d dur=%d analyzer %s/%s mine %.3f/%.3f', $f, $p->{rkU}, $p->{rkL}, $t, $dur, $ar->{PosInUpperPhrase}, $ar->{PosInLowerPhrase}, $pu, $pl) if (abs($ar->{PosInUpperPhrase} - $pu) >= 0.0015 || abs($ar->{PosInLowerPhrase} - $pl) >= 0.0015) && @{$stat{ex}||[]} < 6; }
    else { $stat{unmatched}++; } } }
while (my $l = <$fh>) { my $r = row($l, $ix) or next;
  if (!defined $cur || $r->{File} ne $cur) { flush($cur); $cur = $r->{File}; %V = (); }
  push @{$V{$r->{ScoreIndex}}{notes}}, [ $r->{OnTick}, $r->{OnTick}+$r->{DurTicks}, $r->{Pitch}, $r->{PhraseIndex} ]; }
flush($cur); close $fh;
printf "rank-frame episodes %d; matched to analyzer rows %d (unmatched %d); PosInUpperPhrase reproduced within 0.0015: %d; PosInLowerPhrase: %d\n", $stat{n}, $stat{matched}||0, $stat{unmatched}||0, $stat{uHit}||0, $stat{lHit}||0;
print "   mismatch e.g. $_\n" for @{$stat{ex}||[]};
print "\nmy decile shares (midpoint definition; decile 0..9; last column = share exactly 1.0):\n";
for my $k (sort keys %dec) { for my $s (qw(U L)) { my $n = 0; $n += ($_||0) for @{$dec{$k}{$s}};
  printf "   %-12s %s n=%6d: %s   | exactly 1.0: %s\n", $k, $s eq 'U' ? 'upper' : 'lower', $n, join(' ', map { sprintf('%4.1f', 100*($dec{$k}{$s}[$_]||0)/$n) } 0..9), pct($one{$k}{$s}||0, $n); } }
