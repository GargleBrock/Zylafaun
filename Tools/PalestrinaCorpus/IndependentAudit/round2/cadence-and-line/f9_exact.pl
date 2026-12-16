#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`. Finding 9, third pass: the document's
# "29,642 of 45,026" is one off from "the two positions, rounded to three decimals,
# differ by two or more thousandths" (29,643). Try the rounding implementations a
# program might use, each with the tests "differ by > 1 thousandth" and "> 0.001
# in floating point", to see which lands on 29,642 exactly.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
open my $in, '<', "$R/notes.csv" or die; my $h = <$in>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %c; $c{$h[$_]} = $_ for 0..$#h;
my $curKey = ''; my @voice; my %N; my $n = 0;
sub r_sprintf { 0 + sprintf('%.3f', shift) }
sub r_halfup  { my $x = shift; int($x * 1000 + 0.5) / 1000 }
sub r_trunc   { my $x = shift; int($x * 1000) / 1000 }
sub r_halfeven { my $x = shift; my $y = $x * 1000; my $f = int($y); my $d = $y - $f; return ($d > 0.5 || ($d == 0.5 && $f % 2)) ? ($f + 1) / 1000 : $f / 1000 }
sub flush {
  return unless @voice;
  my %ph; push @{$ph{$_->[2]}}, $_ for @voice;
  for my $pi (keys %ph) {
    my @nn = @{$ph{$pi}}; next if @nn < 4; $n++;
    my $max = (sort { $b <=> $a } map { $_->[1] } @nn)[0];
    my ($fi) = grep { $nn[$_][1] == $max } 0..$#nn; my $span = $nn[-1][0] - $nn[0][0];
    my $t = $span ? ($nn[$fi][0] - $nn[0][0]) / $span : 0; my $i = $fi / (@nn - 1);
    for my $r (['sprintf', \&r_sprintf], ['half-up', \&r_halfup], ['truncate', \&r_trunc], ['half-even', \&r_halfeven]) {
      my ($nm, $f) = @$r; my ($rt, $ri) = ($f->($t), $f->($i));
      $N{"$nm: |rt-ri| > 0.001 (float)"}++ if abs($rt - $ri) > 0.001;
      $N{"$nm: |rt-ri| >= 0.0015"}++ if abs($rt - $ri) >= 0.0015;
      $N{"$nm: thousandths differ by >= 2"}++ if abs(sprintf('%.0f', $rt*1000) - sprintf('%.0f', $ri*1000)) >= 2;
      $N{"$nm: rt != ri"}++ if $rt != $ri;
    }
    $N{'raw |t-i| > 0.001 (float)'}++ if abs($t - $i) > 0.001;
    $N{'raw |t-i| > 0.0015'}++ if abs($t - $i) > 0.0015;
    $N{'raw |t-i| >= 0.0015'}++ if abs($t - $i) >= 0.0015;
    $N{'raw |t-i| > 1/640'}++ if abs($t - $i) > 1/640;
    $N{'raw |t-i| > 1/600'}++ if abs($t - $i) > 1/600;
    $N{'raw |t-i| > 1/700'}++ if abs($t - $i) > 1/700;
    $N{'raw |t-i| > 1/650'}++ if abs($t - $i) > 1/650;
    $N{'raw |t-i| > 1/660'}++ if abs($t - $i) > 1/660;
    $N{'raw |t-i| > 1/670'}++ if abs($t - $i) > 1/670;
    $N{'raw |t-i| > 1/680'}++ if abs($t - $i) > 1/680;
    $N{'raw |t-i| > 1/690'}++ if abs($t - $i) > 1/690;
  }
  @voice = ();
}
while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  my $k = "$r[$c{File}]|$r[$c{Rank}]"; if ($k ne $curKey) { flush(); $curKey = $k }
  push @voice, [@r[$c{OnTick},$c{Pitch},$c{PhraseIndex}]];
}
flush(); close $in;
print "n = $n qualifying phrases; document 29,642\n";
printf "  %-42s %d%s\n", $_, $N{$_}, ($N{$_} == 29642 ? '   <== exact' : '') for sort { $N{$a} <=> $N{$b} } keys %N;
