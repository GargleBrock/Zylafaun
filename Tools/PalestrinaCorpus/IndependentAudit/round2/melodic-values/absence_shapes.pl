#!/usr/bin/perl
# round-2 verifier `melodic-values`: the absence inventory's shapes under two 'longer' definitions,
# the list of fusa-rule events, and the motet's events in the pre-correction (halved) frame.
use strict; use warnings;
my $frame = shift // 'current';
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my @CN = qw(fusa semiminim minim semibreve breve+);
sub cls { my $d = shift; return $d <= 96 ? 0 : $d <= 288 ? 1 : $d <= 576 ? 2 : $d <= 1152 ? 3 : 4; }
my (%S,@F,$nIvl,%tact);
sub process_voice { my ($file,$voice,$on,$dur,$pit,$ph,$name) = @_; my $n = @$on; my $mot = $file !~ /\.krn$/;
  for my $i (0..$n-2) { next unless $ph->[$i+1] == $ph->[$i]; $nIvl++;
    my $d = $pit->[$i+1]-$pit->[$i]; my ($c1,$c2) = (cls($dur->[$i]),cls($dur->[$i+1])); my $cs = $c1 < $c2 ? $c1 : $c2;
    if (abs($d) >= 5 && ($c1 == 0 || $c2 == 0)) { push @F, sprintf('%s %s tick=%d %s(%gq) -> %s(%gq) ivl=%+d%s', ($file =~ /([^\\]+)$/)[0], $voice, $on->[$i], $name->[$i], $dur->[$i]/192, $name->[$i+1], $dur->[$i+1]/192, $d, $mot ? ' MOTET' : ''); }
    if (abs($d) >= 7 && $cs <= 1) { $S{n}++;
      if ($d < 0 && $c1 > $c2) { $S{fallClass}++ } if ($d > 0 && $c1 < $c2) { $S{riseClass}++ }
      if ($d < 0 && $dur->[$i] > $dur->[$i+1]) { $S{fallDur}++ } if ($d > 0 && $dur->[$i] < $dur->[$i+1]) { $S{riseDur}++ }
      if ($d < 0 && $c1 == 1 && $c2 == 1) { $S{fallSameClass}++ } } } }
open my $nf, '<', "$R/notes.csv" or die $!; { my $h = <$nf>; }
my ($ck,$cfile,$cvoice) = ('','',''); my (@on,@dur,@pit,@ph,@nm);
while (<$nf>) { chomp; my @r = split /,/; my ($file,$voice,$rank,$pos,$on,$dur,$pitch,$name,$meas,$beat,$phr) = @r; my $mot = $file !~ /\.krn$/;
  if ($mot && $frame eq 'half') { $on /= 2; $dur /= 2; }
  if ($dur == 384) { $tact{ ($beat =~ /^(1|3|5|7)$/) ? 'on' : 'off' }++; }
  if ($dur >= 576) { $tact{ ($beat =~ /^(1|3|5|7)$/) ? 'longOn' : 'longOff' }++; }
  my $k = "$file|$voice|$rank";
  if ($k ne $ck) { process_voice($cfile,$cvoice,\@on,\@dur,\@pit,\@ph,\@nm) if @on; @on=(); @dur=(); @pit=(); @ph=(); @nm=(); $ck=$k; $cfile=$file; $cvoice=$voice; }
  push @on,$on; push @dur,$dur; push @pit,$pitch; push @ph,$phr; push @nm,$name; }
process_voice($cfile,$cvoice,\@on,\@dur,\@pit,\@ph,\@nm) if @on; close $nf;
print "frame=$frame intervals=$nIvl\n";
print "5th+ against semiminim-class: n=$S{n}; falling, first note of a LONGER CLASS=".($S{fallClass}//0)."; falling, first note LONGER IN DURATION=".($S{fallDur}//0)." (of which same class=".($S{fallSameClass}//0)."); rising class=".($S{riseClass}//0)." rising duration=".($S{riseDur}//0)."\n";
print "4th+ against a fusa: ".scalar(@F)." events\n"; print "  $_\n" for @F;
print "minims (384 ticks) on a tactus beat (1,3,5,7): ".($tact{on}//0).", off: ".($tact{off}//0)."; notes of 3q+ on: ".($tact{longOn}//0).", off: ".($tact{longOff}//0)."\n";
