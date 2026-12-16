# §16.10: repetition runs by class and length; oscillation chains by class; successive leaps by class.
# Usage: perl reps.pl <Results dir>
use strict; my $R = shift;
open my $f, '<', "$R/repetition_runs.csv" or die; <$f>;
my (%n,%l,%mx,%st,$tot);
while(<$f>){ s/\r?\n//; my @x=split /,/; my ($len,$c,$s)=@x[8,9,10]; $tot++; $n{$c}++; $st{$s}++;
  my $b = $len>=5 ? '5+' : $len; $l{$c}{$b}++; $mx{$c}=$len if $len>($mx{$c}//0); }
print "repetition runs $tot\n";
for my $c (sort keys %n){ printf "  %-10s %6d", $c, $n{$c}; printf "  %s=%.2f", $_, 100*($l{$c}{$_}//0)/$n{$c} for (2,3,4,'5+'); print "  longest $mx{$c}\n"; }
printf "  station %s=%.2f\n", $_, 100*$st{$_}/$tot for sort keys %st;
open my $o, '<', "$R/oscillation_runs.csv" or die; my $h=<$o>; $h=~s/^\xEF\xBB\xBF//; $h=~s/\r?\n//; print "osc header: $h\n";
my @c=split /,/,$h; my %i; @i{@c}=0..$#c; my (%oc,$ot);
while(<$o>){ s/\r?\n//; my @x=split /,/; $ot++; $oc{$x[$i{ValueClass}]}++ }
print "oscillation chains $ot: ", join(' ', map {"$_=$oc{$_}"} sort keys %oc), "\n";
open my $s, '<', "$R/successive_leaps_by_value.csv" or die; <$s>; my %sl;
while(<$s>){ s/\r?\n//; my @x=split /,/; $sl{$x[0]}+=$x[3] }
print "successive leaps: ", join(' ', map {"$_=$sl{$_}"} sort keys %sl), "\n";
