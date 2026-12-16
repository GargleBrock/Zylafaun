#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`. Finding 10: the §3.5 medians (span and
# tessitura by position, and by rank) from ambitus.csv, with their interval names.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
open my $in, '<', "$R/ambitus.csv" or die; my $h = <$in>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %c; $c{$h[$_]} = $_ for 0..$#h;
my (%span, %tess, %rspan, %lo, %hi); my $n = 0; my $tw_ok = 0;
while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1; $n++;
  my ($pos,$rank,$s,$tw,$p10,$p90,$lo,$hi) = @r[$c{Position},$c{Rank},$c{SpanSemis},$c{TessituraWidth},$c{P10},$c{P90},$c{MinPitch},$c{MaxPitch}];
  push @{$span{$pos}}, $s; push @{$tess{$pos}}, $tw; push @{$rspan{$rank}}, $s;
  $tw_ok++ if $tw == $p90 - $p10;
  $lo{$pos} = $lo if !defined $lo{$pos} || $lo < $lo{$pos}; $hi{$pos} = $hi if !defined $hi{$pos} || $hi > $hi{$pos};
}
close $in;
sub median { my @s = sort { $a <=> $b } @_; return @s % 2 ? $s[$#s/2] : ($s[@s/2-1] + $s[@s/2]) / 2 }
my %name = (0=>'unison',1=>'minor 2nd',2=>'major 2nd',3=>'minor 3rd',4=>'major 3rd',5=>'perfect 4th',6=>'tritone',7=>'perfect 5th',8=>'minor 6th',9=>'major 6th',10=>'minor 7th',11=>'major 7th',12=>'octave',13=>'minor 9th',14=>'major 9th',15=>'minor 10th',16=>'major 10th',17=>'perfect 11th',18=>'augmented 11th / dim 12th',19=>'perfect 12th',20=>'minor 13th');
my @pn = ('C','C#','D','Eb','E','F','F#','G','Ab','A','Bb','B'); sub pname { my $p = shift; $pn[$p % 12] . (int($p/12) - 1) }
print "rows $n; TessituraWidth == P90 - P10 in $tw_ok rows\n\n";
printf "%-13s %6s  span med [min..max]       tessitura med    range\n", 'position', 'voices';
for my $p ('outer-top','internal','outer-bottom') {
  my @s = sort { $a <=> $b } @{$span{$p}}; my $m = median(@s); my $t = median(@{$tess{$p}});
  printf "%-13s %6d  %2d [%d..%d] = %-12s  %2d = %-12s  %s..%s\n", $p, scalar @s, $m, $s[0], $s[-1], $name{$m}, $t, $name{$t}, pname($lo{$p}), pname($hi{$p});
}
print "\nby rank: "; printf "r%d=%d ", $_, median(@{$rspan{$_}}) for sort { $a <=> $b } keys %rspan; print "\n";
print "\nfor the record: 12 semitones = $name{12}; 13 = $name{13}; 14 = $name{14}; 15 = $name{15}; 16 = $name{16}; 7 = $name{7}; 8 = $name{8}; 10 = $name{10}\n";
