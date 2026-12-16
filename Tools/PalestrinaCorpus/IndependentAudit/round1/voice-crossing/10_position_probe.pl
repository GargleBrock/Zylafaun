#!/usr/bin/perl
# 10_position_probe.pl -- probe the analyzer's PosInUpperPhrase / PosInLowerPhrase definition on one movement:
# for each analyzer rank episode in the motet, print candidate positions computed from notes.csv phrases.
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $motet = 'Sicut_cervus';
sub openCsv { my ($path) = @_; open my $fh, '<', $path or die "$path: $!";
  my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix); }
sub row { my ($l, $ix) = @_; $l =~ s/\r?\n$//; return undef if $l eq ''; my @v = split /,/, $l, -1; my %r; $r{$_} = $v[$ix->{$_}] for keys %$ix; return \%r; }
my %N;   # voice -> list of notes [on, end, pitch, phrase]
{ my ($fh, $ix) = openCsv("$res/notes.csv");
  while (my $l = <$fh>) { next unless $l =~ /\Q$motet\E/; my $r = row($l, $ix) or next; push @{$N{$r->{Voice}}}, [ $r->{OnTick}, $r->{OnTick}+$r->{DurTicks}, $r->{Pitch}, $r->{PhraseIndex} ]; } close $fh; }
my %PH;  # voice -> phrase -> {s, eEnd, eOn, n, notes=>[...]}
for my $v (keys %N) { my @ns = sort { $a->[0] <=> $b->[0] } @{$N{$v}}; $N{$v} = \@ns; my %k;
  for my $nt (@ns) { my $p = $PH{$v}{$nt->[3]} ||= { s=>$nt->[0], eEnd=>$nt->[1], eOn=>$nt->[0], n=>0 }; $p->{s} = $nt->[0] if $nt->[0] < $p->{s}; $p->{eEnd} = $nt->[1] if $nt->[1] > $p->{eEnd}; $p->{eOn} = $nt->[0] if $nt->[0] > $p->{eOn}; $nt->[4] = $p->{n}++; } }
print "phrases per voice (phrase: start..lastOnset..end, notes):\n";
for my $v (sort keys %PH) { print "   $v: ", join(' | ', map { "$_: $PH{$v}{$_}{s}..$PH{$v}{$_}{eOn}..$PH{$v}{$_}{eEnd} n=$PH{$v}{$_}{n}" } sort { $a <=> $b } keys %{$PH{$v}}), "\n"; }
sub cands { my ($v, $t) = @_;
  my ($nt) = grep { $_->[0] <= $t && $_->[1] > $t } @{$N{$v}}; return 'not sounding' unless $nt;
  my $p = $PH{$v}{$nt->[3]}; my $n = $p->{n}; my $k = $nt->[4];
  my $lenEnd = $p->{eEnd} - $p->{s}; my $lenOn = $p->{eOn} - $p->{s};
  # also: the previous phrase (if the tick is in a later phrase) -- is the analyzer looking at the previous note's phrase?
  return sprintf('phr %d n=%d idx=%d | time/end %.3f | time/lastOnset %s | idx/(n-1) %.3f | idx/n %.3f | (idx+1)/n %.3f | noteEnd/end %.3f | elapsedTicksIncl/len %.3f',
    $nt->[3], $n, $k, $lenEnd ? ($t-$p->{s})/$lenEnd : -1, $lenOn ? sprintf('%.3f', ($t-$p->{s})/$lenOn) : 'n/a', $n>1 ? $k/($n-1) : -1, $k/$n, ($k+1)/$n, $lenEnd ? ($nt->[1]-$p->{s})/$lenEnd : -1, $lenEnd ? ($nt->[1]-$p->{s})/$lenEnd : -1); }
my ($fh, $ix) = openCsv("$res/crossing_rank_episodes.csv"); my $shown = 0;
while (my $l = <$fh>) { next unless $l =~ /\Q$motet\E/; my $r = row($l, $ix) or next; last if ++$shown > 14;
  printf "\nepisode %s over %s start %d dur %d  analyzer PosU %s PosL %s\n   U: %s\n   L: %s\n", $r->{UpperVoice}, $r->{LowerVoice}, $r->{StartTick}, $r->{DurTicks}, $r->{PosInUpperPhrase}, $r->{PosInLowerPhrase}, cands($r->{UpperVoice}, $r->{StartTick}), cands($r->{LowerVoice}, $r->{StartTick}); }
close $fh;
