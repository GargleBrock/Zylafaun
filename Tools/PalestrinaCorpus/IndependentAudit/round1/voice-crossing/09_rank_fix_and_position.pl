#!/usr/bin/perl
# 09_rank_fix_and_position.pl -- (1) rank-frame pair kind with adjacency by rank ORDER (the motet's ranks are 0,2,4,6),
# (2) what the analyzer's PosInUpperPhrase == 1.0 rows are: do they begin on the first note of a new phrase of that voice?
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $out = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/voice-crossing';
sub openCsv { my ($path) = @_; open my $fh, '<', $path or die "$path: $!";
  my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix); }
sub row { my ($l, $ix) = @_; $l =~ s/\r?\n$//; return undef if $l eq ''; my @v = split /,/, $l, -1; my %r; $r{$_} = $v[$ix->{$_}] for keys %$ix; return \%r; }
sub pct { my ($x, $y) = @_; return $y ? sprintf('%.2f%%', 100*$x/$y) : 'n/a'; }
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }
sub norm { my $s = lc shift; $s =~ s/\s+//g; $s =~ s/\d+$//; return $s; }

# ---- pairs: two passes (ranks per file first) ----
my (@pairs, %ranks);
{ my ($fh, $ix) = openCsv("$out/vc_pairs.csv"); while (my $l = <$fh>) { my $r = row($l, $ix) or next; push @pairs, $r; $ranks{$r->{File}}{$r->{UpperRank}}++; $ranks{$r->{File}}{$r->{LowerRank}}++; } close $fh; }
my %ord; for my $f (keys %ranks) { my $i = 0; $ord{$f}{$_} = $i++ for sort { $a <=> $b } keys %{$ranks{$f}}; }
my (%MP, %rk);
for my $r (@pairs) {
  my $f = $r->{File}; my $inv = $r->{UpperRank} > $r->{LowerRank} ? 1 : 0;
  my $eq = norm($r->{UpperName}) eq norm($r->{LowerName});
  my $kind = $eq ? 'equal-named' : abs($ord{$f}{$r->{UpperRank}} - $ord{$f}{$r->{LowerRank}}) == 1 ? 'adjacent' : 'non-adjacent';
  $r->{inv} = $inv; $r->{rkind} = $kind; $r->{rkU} = $inv ? $r->{LowerName} : $r->{UpperName}; $r->{rkL} = $inv ? $r->{UpperName} : $r->{LowerName};
  $MP{"$f|$r->{UpperSI}|$r->{LowerSI}"} = $r;
  my $x = $rk{$kind} ||= {}; $x->{rows}++; $x->{both} += $r->{BothTicks}; $x->{inv} += $inv ? $r->{WrittenTicks} : $r->{CrossedTicks}; $x->{un} += $r->{UnisonTicks}; $x->{ep} += $inv ? $r->{WrittenEpisodes} : $r->{CrossedEpisodes}; }
print "=== RANK FRAME with adjacency by rank order (doc 8.1: equal-named 36.0/9.5/11,937; adjacent 5.8/5.5/11,824; non-adjacent 1.3/2.1/5,761):\n";
for my $k (sort keys %rk) { my $x = $rk{$k}; printf "   %-14s rows %5d both %12d inverted %s unison %s episodes %d\n", $k, $x->{rows}, $x->{both}, pct($x->{inv},$x->{both}), pct($x->{un},$x->{both}), $x->{ep}; }

# ---- analyzer rank episodes ----
my %RE; { my ($fh, $ix) = openCsv("$res/crossing_rank_episodes.csv");
  while (my $l = <$fh>) { my $r = row($l, $ix) or next; push @{$RE{"$r->{File}|$r->{UpperVoice}|$r->{LowerVoice}|$r->{StartTick}|$r->{DurTicks}|$r->{MaxDepthSemis}"}}, $r; } close $fh; }
my (%rke, %tab, $matched, $unmatched, %decAll, %decNo1, $nAll);
{ my ($fh, $ix) = openCsv("$out/vc_episodes.csv");
  while (my $l = <$fh>) { my $r = row($l, $ix) or next;
    my $p = $MP{"$r->{File}|$r->{UpperSI}|$r->{LowerSI}"} or die;
    my $isRank = ($r->{State} eq 'crossed' && !$p->{inv}) || ($r->{State} eq 'written' && $p->{inv}); next unless $isRank;
    my $kind = $p->{rkind}; push @{$rke{$kind}{dq}}, $r->{DurTicks}/192; push @{$rke{$kind}{dep}}, $r->{MaxDepth}; $rke{$kind}{n}++;
    my $cands = $RE{"$r->{File}|$p->{rkU}|$p->{rkL}|$r->{StartTick}|$r->{DurTicks}|$r->{MaxDepth}"};
    if (!$cands || !@$cands) { $unmatched++; next; }
    my $ar = shift @$cands; $matched++;
    # which of my voices is the rank-upper?
    my ($uIdx, $uFromRest, $uAttack, $lIdx, $lFromRest, $lAttack) = $p->{inv} ? ($r->{PosBIdx}, $r->{BFromRest}, $r->{BAttack}, $r->{PosAIdx}, $r->{AFromRest}, $r->{AAttack}) : ($r->{PosAIdx}, $r->{AFromRest}, $r->{AAttack}, $r->{PosBIdx}, $r->{BFromRest}, $r->{BAttack});
    # for a 'written' run my AFromRest/BFromRest flags were computed for the run start as well, so they are valid here
    my $u1 = $ar->{PosInUpperPhrase} == 1 ? 'analyzer upper pos == 1.0' : 'analyzer upper pos < 1.0';
    my $l1 = $ar->{PosInLowerPhrase} == 1 ? 'analyzer lower pos == 1.0' : 'analyzer lower pos < 1.0';
    $tab{upper}{$u1}{ $uIdx == 0 ? 'episode starts on first note of the upper voice phrase' : 'not first note' }++;
    $tab{upperRest}{$u1}{ $uFromRest ? 'upper voice enters from rest at episode start' : 'upper voice not entering from rest' }++;
    $tab{lower}{$l1}{ $lIdx == 0 ? 'episode starts on first note of the lower voice phrase' : 'not first note' }++;
    $tab{lowerRest}{$l1}{ $lFromRest ? 'lower voice enters from rest at episode start' : 'lower voice not entering from rest' }++;
    # analyzer deciles with and without the exactly-1.0 rows
    $nAll++;
    for my $side (['U', $ar->{PosInUpperPhrase}], ['L', $ar->{PosInLowerPhrase}]) { my ($s, $pos) = @$side; my $d = int($pos*10); $d = 9 if $d > 9; $decAll{$s}[$d]++; $decNo1{$s}[$d]++ unless $pos == 1; $decNo1{$s.'n'}++ unless $pos == 1; }
  } close $fh; }
print "\n   rank-frame episodes from my sweep by kind: ", join('; ', map { sprintf('%s n=%d median length %sq median depth %s', $_, $rke{$_}{n}, median(@{$rke{$_}{dq}}), median(@{$rke{$_}{dep}})) } sort keys %rke), "\n";
print "   matched to analyzer rank episodes (File+names+StartTick+DurTicks+depth): $matched; unmatched ", $unmatched||0, "\n";
print "\n=== What are the analyzer's phrase-position 1.0 rows?\n";
for my $t (qw(upper upperRest lower lowerRest)) { for my $k (sort keys %{$tab{$t}}) { my $tot = 0; $tot += $_ for values %{$tab{$t}{$k}};
  print "   $k (n=$tot): ", join('; ', map { sprintf('%s %d (%s)', $_, $tab{$t}{$k}{$_}, pct($tab{$t}{$k}{$_}, $tot)) } sort keys %{$tab{$t}{$k}}), "\n"; } }
print "\n=== analyzer deciles, all episodes vs excluding the exactly-1.0 rows (share of the remaining):\n";
for my $s (qw(U L)) { printf "   %s all      (n=%d): %s\n", $s, $nAll, join(' ', map { sprintf('%4.1f', 100*($decAll{$s}[$_]||0)/$nAll) } 0..9);
  printf "   %s pos<1.0  (n=%d): %s\n", $s, $decNo1{$s.'n'}, join(' ', map { sprintf('%4.1f', 100*($decNo1{$s}[$_]||0)/$decNo1{$s.'n'}) } 0..9); }
