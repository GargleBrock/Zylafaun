# Table 3 (suspension preparations): written reading (HiddenByRestrike False) and combined reading,
# entry-category shares, cadential/body n. Usage: perl preps.pl <Results dir>
use strict; my $R = shift;
open my $f, '<', "$R/positional_suspension_preparations.csv" or die; my $h=<$f>; $h=~s/^\xEF\xBB\xBF//; $h=~s/\r?\n//;
my @c=split /,/,$h; my %i; @i{@c}=0..$#c;
my (%n,%e);
while(<$f>){ s/\r?\n//; my @v=split /,/;
  my $w = $v[$i{HiddenByRestrike}] eq 'True' ? 0 : 1;
  my @rows = ('combined'); push @rows, 'written', ($v[$i{Cadential}] eq 'True' ? 'written-cadential' : 'written-body') if $w;
  for my $r (@rows){ $n{$r}++; $e{$r}{$v[$i{Entry}]}++ } }
for my $r (sort keys %n){ printf "%-18s n=%d", $r, $n{$r};
  for my $k (sort keys %{$e{$r}}){ printf "  %s=%.3f", $k, 100*$e{$r}{$k}/$n{$r} }
  my $sung = ($e{$r}{'sung-moving'}//0)+($e{$r}{'sung-same-pitch'}//0);
  printf "  sung=%.3f\n", 100*$sung/$n{$r}; }
