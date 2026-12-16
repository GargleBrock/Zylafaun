# Strict block share (triad runs >= one breve = 1536 ticks) of sounding time; T share as a check.
# Usage: perl blocks.pl <Results dir>
use strict; my $R = shift;
my ($tot,$t)=(0,0);
open my $s, '<', "$R/slices.csv" or die; <$s>;
while(<$s>){ my @f=split /,/; $tot+=$f[2]; $t+=$f[2] if $f[9] eq 'T'; }
my ($n,$b,$nb,$all)=(0,0,0,0);
open my $r, '<', "$R/triad_runs.csv" or die; <$r>;
while(<$r>){ my @f=split /,/; my $d=$f[2]-$f[1]; $all++; $n+=$d; if($d>=1536){$b+=$d;$nb++} }
printf "slice ticks %d  T share %.4f%%  runs %d (%.4f%%)  blocks %d share %.4f%%\n",$tot,100*$t/$tot,$all,100*$n/$tot,$nb,100*$b/$tot;
