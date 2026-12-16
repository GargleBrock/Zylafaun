#!/usr/bin/perl
# near3.pl -- Finding 19, last probes: "end within" and +/-4-quarter variants for same-chord triad runs, for
# runs of any sonority (contiguous slices with the same pitch-class set) and for slices; and the dim-run
# length-matched baseline with "start within" instead of overlap.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub hdr { my $fh = shift; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ s/\r$//; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h; return \%ix }
my %arr; open my $cf, '<', "$R/cadences.csv" or die $!; my $cix = hdr($cf);
while (my $l = <$cf>) { chomp $l; my @f = split /,/, $l, -1; next if $f[$cix->{Evaded}] eq 'True' || $f[$cix->{Susp}] eq 'None'; push @{$arr{$f[$cix->{File}]}}, $f[$cix->{Tick}] }
close $cf; for (keys %arr) { my %u; $u{$_} = 1 for @{$arr{$_}}; $arr{$_} = [ sort { $a <=> $b } keys %u ] }
sub near { my ($A, $s, $e, $W) = @_; return 0 unless $A; my ($lo, $hi) = (0, scalar(@$A) - 1); my $lim = $s - $W; while ($lo <= $hi) { my $m = int(($lo+$hi)/2); if ($A->[$m] < $lim) { $lo = $m + 1 } else { $hi = $m - 1 } } return ($lo < @$A && $A->[$lo] <= $e + $W) ? 1 : 0 }
my %acc; sub tally { my ($n, $h, $w) = @_; $w //= 1; $acc{$n}[0] += $w if $h; $acc{$n}[1] += $w }
open my $sf, '<', "$R/slices.csv" or die $!; my $six = hdr($sf); my $cur = ''; my @rows;
sub runs { my ($rows, $test) = @_; my @out; my ($cs, $ce, $ck); for my $r (@$rows) { my ($s, $d, $key) = ($r->[0], $r->[1], $test->($r)); my $e = $s + $d;
    if (defined $key && defined $cs && $s == $ce && $key eq $ck) { $ce = $e } else { push @out, [$cs, $ce] if defined $cs; if (defined $key) { ($cs, $ce, $ck) = ($s, $e, $key) } else { undef $cs } } } push @out, [$cs, $ce] if defined $cs; return @out }
sub process { my ($file, $rows) = @_; return unless @$rows; my $A = $arr{$file};
    my @chords = runs($rows, sub { $_[0][2] eq 'T' ? $_[0][4] : undef });
    my @sets = runs($rows, sub { $_[0][5] });
    my @xruns = runs($rows, sub { ($_[0][2] eq 'X' || $_[0][2] eq 'D-dissonant') ? 'X' : undef });
    for my $c (@chords) { my ($s, $e) = @$c; for my $W (384, 768) { tally("same-chord T runs: end within W=$W", near($A, $e, $e, $W)); tally("same-chord T runs: overlap W=$W", near($A, $s, $e, $W)); tally("same-chord T runs: start within W=$W", near($A, $s, $s, $W)) } }
    for my $c (@sets) { my ($s, $e) = @$c; for my $W (192, 384) { tally("same-pc-set runs (any class): overlap W=$W", near($A, $s, $e, $W)); tally("same-pc-set runs (any class): start within W=$W", near($A, $s, $s, $W)) } }
    for my $c (@xruns) { my ($s, $e) = @$c; tally("dissonant runs: overlap W=384", near($A, $s, $e, 384)) }
    for my $r (@$rows) { my ($s, $d) = @$r; tally("slices: end within W=384", near($A, $s+$d, $s+$d, 384)); tally("slices: overlap W=768 (count)", near($A, $s, $s+$d, 768)); tally("slices: overlap W=768 (time)", near($A, $s, $s+$d, 768), $d) } }
while (my $l = <$sf>) { chomp $l; my @f = split /,/, $l, -1; my $file = $f[$six->{File}]; if ($file ne $cur) { process($cur, \@rows); @rows = (); $cur = $file }
    push @rows, [ $f[$six->{StartTick}], $f[$six->{DurTicks}], $f[$six->{Class}], $f[$six->{Attacks}], join('/', $f[$six->{Root}], $f[$six->{Quality}], $f[$six->{Inversion}]), $f[$six->{Pcs}] ] }
process($cur, \@rows); close $sf;
# dim runs: start-within and length-matched start-within
my %ends; open my $sf2, '<', "$R/slices.csv" or die $!; hdr($sf2); while (my $l = <$sf2>) { my @f = split /,/, $l, -1; my $e = $f[$six->{StartTick}] + $f[$six->{DurTicks}]; $ends{$f[$six->{File}]} = $e if !$ends{$f[$six->{File}]} || $e > $ends{$f[$six->{File}]} } close $sf2;
open my $df, '<', "$R/diminished_triads.csv" or die $!; my $dix = hdr($df);
while (my $l = <$df>) { chomp $l; my @f = split /,/, $l, -1; my ($file, $s, $e) = @f[ map { $dix->{$_} } qw(File StartTick EndTick) ]; my $A = $arr{$file}; my $end = $ends{$file};
    tally("dim runs: start within W=384", near($A, $s, $s, 384)); tally("dim runs: end within W=768 (the triad-run flag's rule)", near($A, $e, $e, 768)); tally("dim runs: overlap W=768", near($A, $s, $e, 768));
    my ($hits, $tot) = (0, 0); for (my $t = 0; $t + ($e-$s) <= $end; $t += 192) { $tot++; $hits++ if near($A, $t, $t, 384) } tally("length-matched placement, start within W=384 (mean share)", 1, $tot ? $hits/$tot : 0); $acc{"length-matched placement, start within W=384 (mean share)"}[1] += $tot ? 1 - $hits/$tot : 0 }
close $df;
for my $k (sort keys %acc) { my ($h, $t) = @{$acc{$k}}; printf "%-62s %12.1f / %12.1f = %.2f%%\n", $k, $h // 0, $t, 100*($h // 0)/$t }
