use strict; use warnings;
# Runs the ISS-166 auditors' sonority-sequence scripts against a chosen Results folder, with
# their write paths redirected to a scratch folder, so the August files and today's can be
# compared figure by figure.  usage: perl run_audit_scripts.pl SIDE RESULTS_DIR OUT_DIR
my ($side, $results, $out) = @ARGV;
my $audit = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit';
my $resOrig = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
mkdir $out unless -d $out;
for my $round (qw(round1 round2)) {
    my $dir = "$audit/$round/sonority-sequence";
    opendir my $d, $dir or die $!;
    for my $pl (sort grep { /\.pl$/ } readdir $d) {
        open my $h, '<', "$dir/$pl" or die $!; local $/; my $src = <$h>; close $h;
        $src =~ s/\Q$resOrig\E/$results/g;
        $src =~ s/\Q$dir\E/$out/g;
        my $tmp = "$out/$round-$pl";
        open my $o, '>', $tmp or die $!; print $o $src; close $o;
        my $res = `perl "$tmp" 2>&1`;
        open my $r, '>', "$out/$round-$pl.out" or die $!; print $r $res; close $r;
        printf "%s %s %s: %d lines\n", $side, $round, $pl, scalar(() = $res =~ /\n/g);
    }
}
