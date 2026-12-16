#!/usr/bin/perl
# round-2 verifier `melodic-values`: pass / turn from fusa_dossier.csv read both ways (finding 10)
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
open my $f, '<', "$R/fusa_dossier.csv" or die $!; my $h = <$f>;
my ($n,$through,$pass,$turn,$stepIn,$stepOut,%run) = (0,0,0,0,0,0);
while (<$f>) { s/\r?\n$//; my @r = split /,/; my ($ap,$dp) = ($r[10],$r[11]); $n++;
  my $si = (abs($ap) >= 1 && abs($ap) <= 2); my $so = (abs($dp) >= 1 && abs($dp) <= 2); $stepIn++ if $si; $stepOut++ if $so;
  if ($si && $so) { $through++; if (($ap > 0) == ($dp > 0)) { $pass++ } else { $turn++ } } }
printf "dossier rows=%d step-in=%d (%.2f%%) step-out=%d (%.2f%%) stepwise-through=%d (%.2f%%)\n", $n, $stepIn, 100*$stepIn/$n, $stepOut, 100*$stepOut/$n, $through, 100*$through/$n;
printf "pass=%d turn=%d; of stepwise-through: pass %.2f%% turn %.2f%%; of all fusae: pass %.2f%% turn %.2f%% not-pass %.2f%%\n", $pass, $turn, 100*$pass/$through, 100*$turn/$through, 100*$pass/$n, 100*$turn/$n, 100*($n-$pass)/$n;
