#!/usr/bin/perl
# §2.5 tenth means under shifted span boundaries: [a,b) ; [a+192,b) ; [a,b-192) ; [a+192,b+192) ; [a-192,b-192). Spans kept at 4..64 quarters measured as (b-a)/192.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my %rows;
{ open my $fh, '<', $dir.'tension_slices.csv' or die $!;
  my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//; my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
  while (my $l = <$fh>) { $l =~ s/[\r\n]+$//; next unless length $l; my @c = split /,/, $l, -1;
    push @{$rows{$c[0]}}, [$c[$i{Start}]+0, $c[$i{Start}]+$c[$i{DurTicks}], $c[$i{Tension}]+0]; }
  close $fh; $_ = [ sort { $a->[0] <=> $b->[0] } @$_ ] for values %rows; }
my %cad;
{ open my $fh, '<', $dir.'cadences.csv' or die $!;
  my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//; my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
  while (my $l = <$fh>) { $l =~ s/[\r\n]+$//; next unless length $l; my @c = split /,/, $l, -1;
    next if $c[$i{Evaded}] eq 'True' || $c[$i{Susp}] eq 'None'; $cad{$c[0]}{$c[$i{Tick}]+0} = 1; }
  close $fh; }
sub window { my ($r,$a,$b)=@_; my ($w,$s)=(0,0); my ($lo,$hi)=(0,$#$r); my $idx=@$r; while($lo<=$hi){my $m=int(($lo+$hi)/2); if($r->[$m][1]>$a){$idx=$m;$hi=$m-1}else{$lo=$m+1}}
  for (my $j=$idx;$j<@$r;$j++){my ($st,$en,$t)=@{$r->[$j]}; last if $st>=$b; my $ov=($en<$b?$en:$b)-($st>$a?$st:$a); next if $ov<=0; $w+=$ov; $s+=$t*$ov;} return ($w,$s); }
for my $shift ([0,0],[192,0],[0,-192],[192,192],[-192,-192],[384,0]) {
    my ($da,$db) = @$shift; my (%S,%Wt); my $n = 0;
    for my $f (keys %cad) { my $r = $rows{$f} or next; my @t = sort {$a<=>$b} keys %{$cad{$f}};
        for my $k (1..$#t) { my ($a,$b) = ($t[$k-1], $t[$k]); my $q = ($b-$a)/192; next unless $q >= 4 && $q <= 64; $n++;
            my ($A,$B) = ($a+$da, $b+$db); for my $i (0..9) { my ($w,$s) = window($r, $A+($B-$A)*$i/10, $A+($B-$A)*($i+1)/10); $S{$i} += $s; $Wt{$i} += $w; } } }
    printf "shift start %+d end %+d (n=%d): %s\n", $da, $db, $n, join(' ', map { sprintf("%.2f", $S{$_}/$Wt{$_}) } 0..9);
}
print "doc: 7.98 9.41 9.95 10.16 10.63 10.41 11.09 11.40 12.20 11.96\n";
