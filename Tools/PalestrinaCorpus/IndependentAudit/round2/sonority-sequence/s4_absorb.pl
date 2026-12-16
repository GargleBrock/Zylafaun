#!/usr/bin/perl
# Round 2 verifier `sonority-sequence` -- findings 5 and 7.
# My own short-sonority rule over skeleton_entries.csv: an entry shorter than a minim whose
# two neighbours (inside one pause-free run) share a class is removed and the neighbours
# merge. Reports absorptions, entries removed, the resulting entry count and the statement
# histogram, and the =4 / >=4 statement counts for finding 7.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';

my %runs; my @order; my %hist_plain; my $total = 0;
open my $fh, '<', "$R/skeleton_entries.csv" or die $!; <$fh>;
my $prev = ''; my $runid = 0;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$mode,$class,$rootpc,$basis,$start,$dur,$st,$pause) = split /,/, $line;
    $total++; $hist_plain{$st}++;
    $runid++ if $file ne $prev || $pause eq 'True';
    push @{$runs{$runid}}, [$class, $dur+0, $st+0];
    $prev = $file;
}
close $fh;
printf "plain entries %d in %d pause-free runs\n", $total, $runid;

sub absorb {
    my ($thresh_strict, $count_absorbed_statements) = @_;
    my ($absorptions, $remaining) = (0, 0); my %hist;
    for my $r (keys %runs) {
        my @e = map { [@$_] } @{$runs{$r}};
        my $i = 1;
        while ($i <= $#e - 1) {
            my $short = $thresh_strict ? ($e[$i][1] < 384) : ($e[$i][1] <= 384);
            if ($short && $e[$i-1][0] eq $e[$i+1][0]) {
                my $st = $e[$i-1][2] + $e[$i+1][2] + ($count_absorbed_statements ? $e[$i][2] : 0);
                my $merged = [$e[$i-1][0], $e[$i-1][1]+$e[$i][1]+$e[$i+1][1], $st];
                splice @e, $i-1, 3, $merged;
                $absorptions++;
                $i = $i-1 < 1 ? 1 : $i-1;
            } else { $i++; }
        }
        $remaining += @e; $hist{$_->[2]}++ for @e;
    }
    return ($absorptions, $remaining, \%hist);
}

# the file's short-absorbed histogram
my %file_hist;
open $fh, '<', "$R/statement_histogram.csv" or die $!; <$fh>;
while (my $line = <$fh>) { $line =~ s/\r?\n$//; my ($v,$s,$n) = split /,/, $line; $file_hist{$v}{$s} = $n; }
close $fh;

for my $variant ([1,0,'strict <384, merged statements exclude absorbed'],[1,1,'strict <384, merged statements include absorbed'],[0,0,'<=384, exclude absorbed']) {
    my ($abs, $rem, $h) = absorb($variant->[0], $variant->[1]);
    my $match = 1; my %all = (%{$file_hist{'short-absorbed'}}, %$h);
    for my $s (keys %all) { $match = 0 if ($h->{$s}||0) != ($file_hist{'short-absorbed'}{$s}||0); }
    printf "\n[%s] absorptions %d, entries removed %d (%.3f per absorption), remaining %d; plain-minus-absorptions = %d; histogram matches file: %s\n",
        $variant->[2], $abs, $total-$rem, ($total-$rem)/$abs, $rem, $total-$abs, $match ? 'YES' : 'no';
}

# finding 7 counts
my $ge4 = 0; $ge4 += $hist_plain{$_} for grep { $_ >= 4 } keys %hist_plain;
my $ge3 = 0; $ge3 += $hist_plain{$_} for grep { $_ >= 3 } keys %hist_plain;
my $sumst = 0; $sumst += $_ * $hist_plain{$_} for keys %hist_plain;
printf "\nplain: exactly 4 statements %d (1 in %.0f of %d entries; 1 in %.0f of %d statements); 4 or more %d (1 in %.0f entries; 1 in %.0f statements); of the %d entries reaching 3, %.1f%% reach 4\n",
    $hist_plain{4}, $total/$hist_plain{4}, $total, $sumst/$hist_plain{4}, $sumst, $ge4, $total/$ge4, $sumst/$ge4, $ge3, 100*$ge4/$ge3;
my $sa = $file_hist{'short-absorbed'}; my $sa_tot = 0; $sa_tot += $sa->{$_} for keys %$sa;
my $sa_ge4 = 0; $sa_ge4 += $sa->{$_} for grep { $_ >= 4 } keys %$sa;
printf "short-absorbed (file): exactly 4 %d (1 in %.0f of %d); 4 or more %d (1 in %.0f)\n", $sa->{4}, $sa_tot/$sa->{4}, $sa_tot, $sa_ge4, $sa_tot/$sa_ge4;
my $file_plain_tot = 0; $file_plain_tot += $file_hist{plain}{$_} for keys %{$file_hist{plain}};
printf "statement_histogram.csv totals: plain %d, short-absorbed %d; plain rows match my count: %s\n", $file_plain_tot, $sa_tot,
    (join(',', map {"$_=$hist_plain{$_}"} sort {$a<=>$b} keys %hist_plain) eq join(',', map {"$_=$file_hist{plain}{$_}"} sort {$a<=>$b} keys %{$file_hist{plain}})) ? 'YES' : 'no';
