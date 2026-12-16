# MV-11: semiminim-class flank appearances in within-phrase intervals (each interval has two flanks),
# and how many of them are plain semiminims (exactly 192 ticks). Class: 97..288 ticks.
# Also the shorter-flank class count per interval (the canonical conditioning), for a cross-check.
# Usage: perl flanks.pl <Results dir>
use strict; my $R = shift;
open my $f, '<', "$R/notes.csv" or die; <$f>;
my %v;  # voice key -> list of [on, dur, phrase]
while(<$f>){ s/\r?\n//; my @x=split /,/; push @{$v{"$x[0]|$x[1]|$x[2]"}}, [$x[4],$x[5],$x[10]]; }
my ($app,$plain,$intervals,%short)=(0,0,0);
sub cls { my $d=shift; return $d<=96?'fusa':$d<=288?'semiminim':$d<=576?'minim':$d<=1152?'semibreve':'breve+' }
for my $k (keys %v){ my @n = sort { $a->[0] <=> $b->[0] } @{$v{$k}};
  for my $j (1..$#n){ next unless $n[$j][2] == $n[$j-1][2]; $intervals++;
    for my $d ($n[$j-1][1], $n[$j][1]){ if(cls($d) eq 'semiminim'){ $app++; $plain++ if $d==192 } }
    my $s = $n[$j-1][1] < $n[$j][1] ? $n[$j-1][1] : $n[$j][1]; $short{cls($s)}++; } }
print "intervals $intervals; semiminim-class flank appearances $app, plain 192-tick $plain\n";
print "shorter-flank class: ", join(' ', map {"$_=$short{$_}"} sort keys %short), "\n";
