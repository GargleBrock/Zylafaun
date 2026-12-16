#!/usr/bin/perl
# dossier_agg.pl -- aggregate fusa_dossier.csv and leap_value_absence_inventory.csv as the document quotes them (check 1).
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub rows { my ($name) = @_; open my $fh, '<', "$dir/$name" or die "$name: $!"; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ s/\r$//; my @c = split /,/, $h;
  my @out; while (my $l = <$fh>) { chomp $l; $l =~ s/\r$//; next unless length $l; my @f = split /,/, $l, -1; my %r; @r{@c} = @f; push @out, \%r; } close $fh; return @out; }
sub pct { my ($a,$b) = @_; return $b ? sprintf("%.2f", 100*$a/$b) : 'n/a'; }
sub isStep { my $s = shift; return 0 unless defined $s && $s =~ /^-?\d+$/; return abs($s) == 1 || abs($s) == 2; }
my @d = rows('fusa_dossier.csv'); my $n = scalar @d;
print "=== fusa_dossier.csv: rows=$n ===\n";
my (%bc,%st,%run,%durq,$hasA,$aStep,$hasD,$dStep,$both,$through,$pass,$turn,@qta,%files,%appr);
for my $r (@d) { $bc{$r->{BeatClass}}++; $st{$r->{Station}}++; $run{$r->{RunLength}}++; $durq{$r->{DurQ}}++; $files{$r->{File}}++; $appr{$r->{ApproachSemis}}++;
  my $a = $r->{ApproachSemis}; my $dp = $r->{DepartureSemis}; my $ha = ($a =~ /^-?\d+$/); my $hd = ($dp =~ /^-?\d+$/);
  $hasA++ if $ha; $aStep++ if isStep($a); $hasD++ if $hd; $dStep++ if isStep($dp);
  if ($ha && $hd) { $both++; if (isStep($a) && isStep($dp)) { $through++; if (($a > 0) == ($dp > 0)) { $pass++ } else { $turn++ } } }
  push @qta, $r->{QuartersToArrival} if $r->{QuartersToArrival} =~ /^[\d.]+$/; }
print "BeatClass: ", join(", ", map { "$_=$bc{$_} (".pct($bc{$_},$n)."%)" } sort keys %bc), "\n";
print "Station: ", join(", ", map { "$_=$st{$_} (".pct($st{$_},$n)."%)" } sort keys %st), "\n";
print "RunLength: ", join(", ", map { "$_=$run{$_}" } sort { $a <=> $b } keys %run), "\n";
print "DurQ: ", join(", ", map { "$_=$durq{$_}" } sort keys %durq), "\n";
print "ApproachSemis values (non-numeric shown): ", join(", ", map { "'$_'=$appr{$_}" } grep { !/^-?\d+$/ } keys %appr), "\n";
printf "entered by step %d/%d (%s%%) [of all %s%%]; left by step %d/%d (%s%%) [of all %s%%]\n", $aStep, $hasA, pct($aStep,$hasA), pct($aStep,$n), $dStep, $hasD, pct($dStep,$hasD), pct($dStep,$n);
printf "both neighbours %d; stepwise through %d (%s%%); pass %d (%s%%) turn %d (%s%%)\n", $both, $through, pct($through,$both), $pass, pct($pass,$through), $turn, pct($turn,$through);
{ my @q = sort { $a <=> $b } @qta; my $m = @q % 2 ? $q[$#q/2] : ($q[@q/2-1]+$q[@q/2])/2; printf "QuartersToArrival: n=%d median=%s\n", scalar(@q), $m; }
print "fusae in Sicut cervus: ", eval { my $c = 0; for (keys %files) { $c += $files{$_} if /Sicut/ } $c }, "; files with fusae: ", scalar(keys %files), "\n";

print "\n=== leap_value_absence_inventory.csv ===\n";
my @ab = rows('leap_value_absence_inventory.csv');
my %byRule; push @{$byRule{$_->{Rule}}}, $_ for @ab;
for my $rule (sort keys %byRule) { my @r = @{$byRule{$rule}}; my (%size,%shape,$rise,$fall,$riseL,$sicut);
  for my $x (@r) { my $s = $x->{IntervalSemis}; my $a = abs($s); my $sz = $a == 5 ? '4th' : $a == 6 ? 'TT' : $a == 7 ? '5th' : $a == 8 ? 'm6' : $a == 9 ? 'M6' : $a <= 11 ? '7th' : $a == 12 ? '8ve' : '>8ve'; $size{$sz}++;
    $riseL++ if $s > 0 && $x->{NextDurQ} >= 2; $sicut++ if $x->{File} =~ /Sicut/;
    if ($s < 0 && $x->{PrevDurQ} > $x->{NextDurQ}) { $fall++ } elsif ($s > 0 && $x->{PrevDurQ} < $x->{NextDurQ}) { $rise++ }
    $shape{"$x->{PrevName}($x->{PrevDurQ}q) -> $x->{NextName}($x->{NextDurQ}q)"}++; }
  printf "rule '%s': n=%d; by size: %s; rise into >=minim: %d; longer falling onto shorter: %d; shorter rising into longer: %d; mixed: %d; Sicut: %d\n", $rule, scalar(@r), join(", ", map { "$_=$size{$_}" } sort keys %size), $riseL||0, $fall||0, $rise||0, scalar(@r)-($fall||0)-($rise||0), $sicut||0;
  my @s = sort { $shape{$b} <=> $shape{$a} } keys %shape; print "   top shapes: ", join("; ", map { "$_ x$shape{$_}" } @s[0..($#s<5?$#s:5)]), "\n"; }
