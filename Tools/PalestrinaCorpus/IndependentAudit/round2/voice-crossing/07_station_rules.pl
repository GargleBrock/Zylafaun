#!/usr/bin/perl
# Round 2 `voice-crossing`, Finding 5: which arrival set and which rule reproduce the per-episode
# Station label of crossing_episodes.csv?  Needs only the episodes file, positional_spans.csv and cadences.csv.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub read_csv { my $p = shift; open my $fh, '<', $p or die "$p: $!"; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//;
    my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; my @r; while (<$fh>) { s/\r?\n$//; push @r, [split /,/, $_, -1]; } close $fh; (\%ix, \@r) }
my ($ex, $er) = read_csv("$R/crossing_episodes.csv");
my ($sx, $sr) = read_csv("$R/positional_spans.csv");
my ($kx, $kr) = read_csv("$R/cadences.csv");
my %cen; for my $c (qw(Evaded Susp)) { my %h; $h{$_->[$kx->{$c}]}++ for @$kr; print "cadences $c: ", join(', ', map {"$_=$h{$_}"} sort keys %h), "\n"; }
# arrival sets: file -> sorted unique arrival ticks; plus first-onset per file from the spans (start of the opening span)
my (%firstOn, %arr);
for (@$sr) { my $f = $_->[$sx->{File}]; push @{$arr{spans}{$f}}, $_->[$sx->{EndTick}]+0; $firstOn{$f} = $_->[$sx->{StartTick}]+0 if $_->[$sx->{Opening}] eq 'True'; }
for (@$kr) { my $f = $_->[$kx->{File}]; my $t = $_->[$kx->{Tick}]+0; my $ev = $_->[$kx->{Evaded}] eq 'True'; my $su = $_->[$kx->{Susp}] ne 'None';
    push @{$arr{'susp&!evaded'}{$f}}, $t if $su && !$ev; push @{$arr{'susp'}{$f}}, $t if $su; push @{$arr{'all'}{$f}}, $t; push @{$arr{'!evaded'}{$f}}, $t unless $ev; }
for my $set (keys %arr) { for my $f (keys %{$arr{$set}}) { my %u; $u{$_} = 1 for @{$arr{$set}{$f}}; $arr{$set}{$f} = [sort { $a <=> $b } keys %u]; } }
# spans check: are the span arrivals the susp&!evaded cadences?
my ($same, $diff) = (0, 0); for my $f (keys %{$arr{spans}}) { my $a = join ',', @{$arr{spans}{$f}}; my $b = join ',', @{$arr{'susp&!evaded'}{$f} || []}; $a eq $b ? $same++ : $diff++; }
print "span arrivals == susp&!evaded cadence ticks: $same movements same, $diff differ\n";
# label of instant t given arrivals: distance d = next arrival - t (inclusive: d<=384 arrival ...; strict: d<384 ...)
sub label {
    my ($arrs, $t, $strict, $openWins, $firstOn) = @_;
    return 'none' unless $arrs && @$arrs;
    my $i = 0; $i++ while $i < @$arrs && ($strict ? $arrs->[$i] <= $t : $arrs->[$i] <= $t);   # next arrival strictly after t
    # inclusive [s,e): t belongs to the span ending at the first arrival > t.  strict (s,e]: t==E belongs to the span ending at E
    if ($strict) { $i = 0; $i++ while $i < @$arrs && $arrs->[$i] < $t; }
    return 'after-last-arrival' if $i >= @$arrs;
    my $d = $arrs->[$i] - $t; my $isOpening = ($i == 0);
    return 'opening' if $isOpening && $openWins;
    my $lab = $strict ? ($d < 384 ? 'arrival' : $d < 768 ? 'suspension' : $d < 1536 ? 'approach' : 'body')
                      : ($d <= 384 ? 'arrival' : $d <= 768 ? 'suspension' : $d <= 1536 ? 'approach' : 'body');
    $lab = 'opening' if $isOpening && $lab eq 'body';
    return $lab;
}
sub majority {
    my ($arrs, $s, $e, $openWins, $tie) = @_;   # $tie: 'alpha' or 'first' (the regime met first in the episode wins a tie)
    return 'none' unless $arrs && @$arrs;
    my %acc; my %ord; my $t = $s;
    while ($t < $e) { my $lab = label($arrs, $t, 0, $openWins); my $i = 0; $i++ while $i < @$arrs && $arrs->[$i] <= $t;
        my $next; if ($i >= @$arrs) { $next = $e } else { my $d = $arrs->[$i] - $t; my $cut = $d > 1536 ? $arrs->[$i]-1536 : $d > 768 ? $arrs->[$i]-768 : $d > 384 ? $arrs->[$i]-384 : $arrs->[$i]; $next = $cut < $e ? $cut : $e; }
        $next = $t + 1 if $next <= $t; $acc{$lab} += $next - $t; $ord{$lab} //= $t; $t = $next; }
    return (sort { $acc{$b} <=> $acc{$a} || ($tie eq 'first' ? $ord{$a} <=> $ord{$b} : $a cmp $b) } keys %acc)[0];
}
my %score; my %conf;
my $n = @$er;
for my $e (@$er) {
    my ($f, $s, $d, $st) = @$e[ @$ex{qw(File StartTick DurTicks Station)} ]; my $mid = $s + int($d/2); my $last = $s + $d - 1;
    for my $set (sort keys %arr) { my $A = $arr{$set}{$f};
        for my $ow (1, 0) { for my $strict (0, 1) {
            for my $rule (['start', $s], ['mid', $mid], ['end', $last], ['endtick', $s+$d]) { my ($rn, $t) = @$rule;
                my $lab = label($A, $t, $strict, $ow); $lab = 'after-last-arrival' if $lab eq 'none';
                my $key = "$set|open=$ow|strict=$strict|$rn"; $score{$key}++ if $lab eq $st; $conf{$key}{"$lab -> $st"}++ if $lab ne $st; }
            if (!$strict) { for my $tie ('alpha', 'first') { my $lab = majority($A, $s, $s+$d, $ow, $tie); $lab = 'after-last-arrival' if $lab eq 'none'; my $key = "$set|open=$ow|majority-tie-$tie"; $score{$key}++ if $lab eq $st; $conf{$key}{"$lab -> $st"}++ if $lab ne $st; } }
        }}
    }
}
print "\nagreement with the Station column, best first (n=$n):\n";
my @keys = sort { $score{$b} <=> $score{$a} } keys %score;
printf "  %-45s %6d  %.2f%%\n", $_, $score{$_}, 100*$score{$_}/$n for @keys[0..24];
print "\nconfusion for the best rule ($keys[0]):\n"; my $h = $conf{$keys[0]}; printf "  %-40s %d\n", $_, $h->{$_} for sort { $h->{$b} <=> $h->{$a} } keys %$h;
