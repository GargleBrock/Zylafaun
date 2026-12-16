use strict; use warnings;
# usage: perl split_diff.pl OLD_DIR NEW_DIR file1.csv file2.csv ...
# For each file: rows split into the MIDI motet's and everyone else's; counts the rows present in
# one version and not the other (multiset difference), so code drift outside the motet shows.
my ($old, $new, @files) = @ARGV;
for my $f (@files) {
    my %c;
    for my $side ([$old, 1], [$new, -1]) {
        open my $h, '<', "$side->[0]/$f" or die "$side->[0]/$f: $!";
        my $hdr = <$h>;
        while (my $l = <$h>) { $l =~ s/\r?\n\z//; $c{$l} += $side->[1]; }
    }
    my %n = (motet_old => 0, motet_new => 0, other_old => 0, other_new => 0);
    my @examples;
    for my $l (keys %c) {
        next unless $c{$l};
        my $k = ($l =~ /Motets|Sicut_cervus/i) ? 'motet' : 'other';
        if ($c{$l} > 0) { $n{"${k}_old"} += $c{$l}; } else { $n{"${k}_new"} += -$c{$l}; }
        push @examples, ($c{$l} > 0 ? "OLD " : "NEW ") . substr($l, 0, 200) if $k eq 'other' && @examples < 6;
    }
    printf "%s: rows only in old / only in new — motet %d / %d, other %d / %d\n",
        $f, @n{qw(motet_old motet_new other_old other_new)};
    print "   $_\n" for sort @examples;
}
