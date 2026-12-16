# §16.6 leap recovery by class, folded from leap_recovery_by_value.csv (per-size rows: N and three shares).
# Usage: perl recovery.pl <Results dir>
use strict; my $R = shift;
open my $f, '<', "$R/leap_recovery_by_value.csv" or die; <$f>;
my (%n,%o,%s,%os);
while(<$f>){ s/\r?\n//; my ($c,$sz,$n,$op,$st,$ost)=split /,/;
  $n{$c}+=$n; $o{$c}+=$n*$op/100; $s{$c}+=$n*$st/100; $os{$c}+=$n*$ost/100; }
for my $c (sort keys %n){ printf "%-10s n=%d opp=%.3f step=%.3f oppstep=%.3f (counts %.1f %.1f %.1f)\n",
  $c, $n{$c}, 100*$o{$c}/$n{$c}, 100*$s{$c}/$n{$c}, 100*$os{$c}/$n{$c}, $o{$c}, $s{$c}, $os{$c}; }
