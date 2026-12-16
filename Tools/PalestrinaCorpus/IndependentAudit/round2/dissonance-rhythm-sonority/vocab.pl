#!/usr/bin/perl
# vocab.pl -- distinct values (with counts) of chosen columns in several CSVs.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';

sub csvsplit {
    my ($line) = @_;
    my @f; my $cur = ''; my $q = 0;
    for my $ch (split //, $line) {
        if ($q) {
            if ($ch eq '"') { $q = 0 } else { $cur .= $ch }
        } else {
            if ($ch eq '"') { $q = 1 }
            elsif ($ch eq ',') { push @f, $cur; $cur = '' }
            else { $cur .= $ch }
        }
    }
    push @f, $cur;
    return @f;
}

my %want = (
    'dissonance_events.csv' => [qw(Kind Struck BeatClass Position)],
    'slices.csv'            => [qw(Class Quality Inversion Beat)],
    'diminished_triads.csv' => [qw(Inversion Onset BeatClass NearCadence TritoneVoicing LowerApproach UpperApproach LowerDeparture UpperDeparture Resolution DoubledMember PrecedeClass FollowClass DurQuarters Slices)],
    'cadences.csv'          => [qw(Evaded Susp Beat EvasionKind)],
    'notes.csv'             => [qw(Beat Position Rank)],
    'root_trace_phrases.csv'=> [qw(Mode)],
    'outer_motion_events.csv' => [qw(Mode Mass)],
    'triad_runs.csv'        => [qw(NearCadence IsBlock)],
);

for my $file (sort keys %want) {
    open my $fh, '<', "$R/$file" or die "$file: $!";
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
    my @h = csvsplit($hdr);
    my %ix; $ix{$h[$_]} = $_ for 0..$#h;
    my @cols = @{$want{$file}};
    for (@cols) { die "$file lacks $_ (have @h)" unless defined $ix{$_} }
    my %tab;
    my $n = 0;
    while (my $l = <$fh>) {
        chomp $l; $l =~ s/\r$//; next if $l eq '';
        my @f = csvsplit($l); $n++;
        $tab{$_}{$f[$ix{$_}]}++ for @cols;
    }
    close $fh;
    print "== $file  rows=$n\n";
    for my $c (@cols) {
        my $h = $tab{$c};
        my @k = sort { $h->{$b} <=> $h->{$a} } keys %$h;
        my $nd = scalar @k;
        print "  $c  (distinct $nd): ";
        my @show = @k > 40 ? @k[0..39] : @k;
        print join(' | ', map { "$_=$h->{$_}" } @show), (@k > 40 ? ' ...' : ''), "\n";
    }
}
