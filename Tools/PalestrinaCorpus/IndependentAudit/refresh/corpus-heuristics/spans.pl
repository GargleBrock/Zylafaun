# §16.3 span census from value_span_divisions.csv: pooled pattern shares for minim and semibreve spans,
# the count of patterns outside the printed rows, and the station cells quoted in the text.
# Usage: perl spans.pl <Results dir>
use strict; my $R = shift;
open my $f, '<', "$R/value_span_divisions.csv" or die; <$f>;
my (%p,%t,%st,%stt);
while(<$f>){ s/\r?\n//; my ($sv,$pos,$sta,$pat,$c)=split /,/; $p{$sv}{$pat}+=$c; $t{$sv}+=$c; $st{$sv}{$sta}{$pat}+=$c; $stt{$sv}{$sta}+=$c; }
for my $sv ('minim','semibreve'){ print "$sv spans n=$t{$sv}\n";
  my @k = sort { $p{$sv}{$b} <=> $p{$sv}{$a} } keys %{$p{$sv}};
  my $i=0; for my $k (@k){ printf "  %-22s %8d %.3f%%\n", $k, $p{$sv}{$k}, 100*$p{$sv}{$k}/$t{$sv} if $i++ < 14 }
  print "  patterns: ", scalar(@k), "\n"; }
my @printed = qw(A2 H2 R2 A1A1 H1A1 H1A0.5A0.5); my %pr; @pr{@printed}=();
my ($o,$np)=(0,0); for my $k (keys %{$p{minim}}){ next if exists $pr{$k}; $o+=$p{minim}{$k}; $np++ }
printf "minim 'all other': %d = %.3f%% over %d patterns\n", $o, 100*$o/$t{minim}, $np;
for my $sv ('minim','semibreve'){ for my $sta (sort keys %{$stt{$sv}}){
  printf "%s %s n=%d", $sv, $sta, $stt{$sv}{$sta};
  for my $k ('A1A1','H2','A4','H2A2'){ printf " %s=%.2f", $k, 100*($st{$sv}{$sta}{$k}//0)/$stt{$sv}{$sta} } print "\n" } }
