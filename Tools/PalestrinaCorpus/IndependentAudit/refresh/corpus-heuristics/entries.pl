# Table 4 (rests before entries) from positional_entries.csv: rows all / imitative / free,
# breve-or-more shares, medians of the rest before a non-opening entry, entry decile shares.
# Usage: perl entries.pl <Results dir>
use strict; my $R = shift;
open my $f, '<', "$R/positional_entries.csv" or die; my $h=<$f>; $h=~s/^\xEF\xBB\xBF//; chomp $h; $h=~s/\r//;
my @c=split /,/,$h; my %i; @i{@c}=0..$#c;
my (%n,%cls,%rests,%dec,$nd);
while(<$f>){ s/\r?\n//; my @v=split /,/;
  my $imit = $v[$i{Imitative}] eq 'True' ? 'imitative' : 'free';
  my $rc=$v[$i{RestClass}];
  for my $row ('all',$imit){ $n{$row}++; $cls{$row}{$rc}++;
    push @{$rests{$row}}, $v[$i{RestTicks}]/192 if $v[$i{MovementOpening}] ne 'True'; }
  my $d=$v[$i{Decile}]; if($d ne '' && $d =~ /^\d+$/){ $dec{$d}++; $nd++; }
}
my %seen; for my $r (keys %cls){ $seen{$_}=1 for keys %{$cls{$r}} }
print "RestClass values: ", join(' | ', sort keys %seen), "\n";
for my $row ('all','imitative','free'){
  printf "%-10s n=%d ", $row, $n{$row};
  for my $k (sort keys %seen){ printf " %s=%.3f", $k, 100*($cls{$row}{$k}//0)/$n{$row} }
  my $bm = (($cls{$row}{breve}//0)+($cls{$row}{longer}//0));
  printf "  breve+=%.3f%%", 100*$bm/$n{$row};
  my @s = sort {$a<=>$b} @{$rests{$row}}; my $m=@s;
  my $le2 = grep { $_ <= 2 } @s;
  printf "  non-opening %d, median(lo)=%s median(hi)=%s, <=2q %.3f%%\n", $m, $s[int(($m-1)/2)], $s[int($m/2)], 100*$le2/$m;
}
print "decile n=$nd: ", join(' ', map { sprintf "%d:%.3f", $_, 100*$dec{$_}/$nd } sort {$a<=>$b} keys %dec), "\n";
