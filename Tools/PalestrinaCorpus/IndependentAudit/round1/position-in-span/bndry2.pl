#!/usr/bin/perl
# bndry2.pl - is the analyzer's boundary-tick choice homogeneous per arrival (file, tick) or does it
# vary between voices at the same tick? Also list features per arrival for A-only vs B-only arrivals.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my (%ends, %lastEnd, %spanIdx, %spanDq);
{ my ($fh, $ix) = openhdr("$res/positional_spans.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $i, $s, $e, $dq) = @f[$ix->{File}, $ix->{Index}, $ix->{StartTick}, $ix->{EndTick}, $ix->{DurQuarters}]; $ends{$file}{$e} = $i; $spanDq{$file}{$i} = $dq; $lastEnd{$file} = $e if !defined $lastEnd{$file} || $e > $lastEnd{$file} } }
my ($fh, $ix) = openhdr("$res/positional_entries.csv"); my %byArr;
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $rank, $t, $dec, $bk) = @f[$ix->{File}, $ix->{Rank}, $ix->{Tick}, $ix->{Decile}, $ix->{Bucket}];
  next unless exists $ends{$file}{$t}; next if $t == $lastEnd{$file};
  my $c = $bk eq '0-2' ? 'B' : $bk eq '8+' ? 'A' : 'o'; push @{$byArr{"$file|$t"}}, "$rank:$c" }
my (%homog, @mixed, %aOnly, %bOnly);
for my $k (keys %byArr) { my @c = map { (split /:/)[1] } @{$byArr{$k}}; my %s; $s{$_}++ for @c; my $kind = scalar(keys %s) == 1 ? "all-" . (keys %s)[0] : 'mixed'; $homog{$kind}++; push @mixed, "$k => @{$byArr{$k}}" if $kind eq 'mixed' && @mixed < 10;
  my ($file, $t) = split /\|/, $k; my $i = $ends{$file}{$t}; my $feat = sprintf("spanIdx=%d dq=%d nextdq=%s", $i, $spanDq{$file}{$i}, $spanDq{$file}{$i+1} // 'none');
  if ($kind eq 'all-A') { $aOnly{"idx parity " . ($i % 2)}++; $aOnly{"idx==0 " . ($i == 0 ? 1 : 0)}++; $aOnly{"ending span dq<8 " . ($spanDq{$file}{$i} < 8 ? 1 : 0)}++ }
  if ($kind eq 'all-B') { $bOnly{"idx parity " . ($i % 2)}++; $bOnly{"idx==0 " . ($i == 0 ? 1 : 0)}++; $bOnly{"ending span dq<8 " . ($spanDq{$file}{$i} < 8 ? 1 : 0)}++ } }
print "arrivals with entries at the boundary tick: ", scalar(keys %byArr), "; ", join(' ', map {"$_=$homog{$_}"} sort keys %homog), "\n";
print "mixed examples:\n  ", join("\n  ", @mixed), "\n";
print "A-only arrivals: ", join(' ', map {"$_=$aOnly{$_}"} sort keys %aOnly), "\n";
print "B-only arrivals: ", join(' ', map {"$_=$bOnly{$_}"} sort keys %bOnly), "\n";
# per-file: does a whole movement go one way?
my %perFile; for my $k (keys %byArr) { my ($file) = split /\|/, $k; my @c = map { (split /:/)[1] } @{$byArr{$k}}; $perFile{$file}{$_}++ for @c }
my %fk; for my $f (keys %perFile) { my $h = $perFile{$f}; my $kind = (exists $h->{A} && exists $h->{B}) ? 'both' : exists $h->{A} ? 'A-only' : exists $h->{B} ? 'B-only' : 'other'; $fk{$kind}++ }
print "per movement: ", join(' ', map {"$_=$fk{$_}"} sort keys %fk), "\n";
