using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Rhythm;

namespace Zylafaun.Tests
{
    public class GregorianRhythmTemplateTests
    {
        [Fact]
        public void Choose_PrefersTemplatesWithMatchingCadence()
        {
            var t1 = GregorianRhythmLibrary.Choose(8, RhythmCadenceKind.Medial, RhythmDensity.Syllabic);
            Assert.Equal(RhythmCadenceKind.Medial, t1.CadenceKind);
            Assert.True(t1.SupportsSyllableCount(8));
        }

        [Fact]
        public void FitUnits_ExtendsWithOnes()
        {
            var t = GregorianRhythmLibrary.Choose(8, RhythmCadenceKind.Final, RhythmDensity.Syllabic);
            var u = GregorianRhythmFitter.FitUnits(t, 10);
            Assert.Equal(10, u.Length);
            Assert.Equal(1, u[8]);
            Assert.Equal(1, u[9]);
        }

        [Fact]
        public void FitUnits_Trims()
        {
            var t = GregorianRhythmLibrary.Choose(10, RhythmCadenceKind.Final, RhythmDensity.Syllabic);
            var u = GregorianRhythmFitter.FitUnits(t, 8);
            Assert.Equal(8, u.Length);
        }

        [Fact]
        public void AllTemplates_Validate()
        {
            foreach (var t in GregorianRhythmLibrary.Templates)
            {
                t.Validate();
            }
        }
    }
}
