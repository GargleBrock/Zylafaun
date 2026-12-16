namespace Zylafaun.Models
{
    /// <summary>
    /// Factory for creating common sheaf patterns in the deep structure tree.
    /// Provides convenience methods for structural, phrase, and surface sheaves.
    /// </summary>
    public static class SheafFactory
    {
        /// <summary>
        /// Creates a structural-level sheaf (e.g., section, phrase group).
        /// </summary>
        /// <param name="name">Name for the sheaf</param>
        /// <param name="startMeasure">Start measure (1-based)</param>
        /// <param name="endMeasure">End measure (1-based, inclusive)</param>
        /// <param name="composition">Composition for time calculations</param>
        /// <returns>A sheaf spanning the measure range</returns>
        public static Sheaf CreateStructuralSheaf(string name, int startMeasure, int endMeasure, Composition composition)
        {
            var (offset, length) = GetMeasureSpan(startMeasure, endMeasure, composition);
            return new Sheaf
            {
                Name = name,
                Offset = offset,
                Length = length,
                Role = "Structural"
            };
        }

        /// <summary>
        /// Creates a phrase-level sheaf.
        /// </summary>
        public static Sheaf CreatePhraseSheaf(string name, int startMeasure, int endMeasure, Composition composition)
        {
            var (offset, length) = GetMeasureSpan(startMeasure, endMeasure, composition);
            return new Sheaf
            {
                Name = name,
                Offset = offset,
                Length = length,
                Role = "Phrase"
            };
        }

        /// <summary>
        /// Creates a surface-level sheaf (generates audible events).
        /// </summary>
        public static Sheaf CreateSurfaceSheaf(string name, ulong offset, ulong length)
        {
            return new Sheaf
            {
                Name = name,
                Offset = offset,
                Length = length,
                Role = "Surface",
                IsSurface = true
            };
        }

        public static Sheaf CreateFromTicks(string name, ulong absoluteStart, ulong absoluteEnd, string? role = null)
        {
            return new Sheaf
            {
                Name = name,
                Offset = absoluteStart,
                Length = absoluteEnd > absoluteStart ? (absoluteEnd - absoluteStart) : 0,
                Role = role
            };
        }

        public static List<Sheaf> SubdivideEvenly(Sheaf parent, int count, string namePrefix, string? childRole = null)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));

            var children = new List<Sheaf>();
            ulong segmentLength = parent.Length / (ulong)count;
            ulong remainder = parent.Length % (ulong)count;
            ulong currentOffset = 0;

            for (int i = 0; i < count; i++)
            {
                ulong thisLength = segmentLength + ((ulong)i < remainder ? 1UL : 0UL);

                children.Add(new Sheaf
                {
                    Name = $"{namePrefix} {i + 1}",
                    Offset = currentOffset,
                    Length = thisLength,
                    Role = childRole
                });

                currentOffset += thisLength;
            }

            return children;
        }

        public static List<Sheaf> SubdivideByMeasures(
            Sheaf parent,
            IEnumerable<(int start, int end)> measureRanges,
            Composition composition,
            string namePrefix,
            string? childRole = null)
        {
            var children = new List<Sheaf>();
            int index = 1;

            ulong parentAbsoluteStart = GetAbsoluteStartFromMeasure(1, composition);

            foreach (var (start, end) in measureRanges)
            {
                var (absOffset, length) = GetMeasureSpan(start, end, composition);
                ulong relativeOffset = absOffset >= parentAbsoluteStart ? (absOffset - parentAbsoluteStart) : 0;

                children.Add(new Sheaf
                {
                    Name = $"{namePrefix} {index++}",
                    Offset = relativeOffset,
                    Length = length,
                    Role = childRole
                });
            }

            return children;
        }

        private static (ulong offset, ulong length) GetMeasureSpan(int startMeasure, int endMeasure, Composition composition)
        {
            var firstMeasure = composition.GetMeasure(startMeasure);
            var lastMeasure = composition.GetMeasure(endMeasure);

            if (firstMeasure == null || lastMeasure == null)
                throw new ArgumentException($"Invalid measure range [{startMeasure}, {endMeasure}]");

            ulong offset = firstMeasure.StartTime;
            ulong end = lastMeasure.EndTime;
            ulong length = end >= offset ? (end - offset) : 0;

            return (offset, length);
        }

        private static ulong GetAbsoluteStartFromMeasure(int measureNumber, Composition composition)
        {
            var measure = composition.GetMeasure(measureNumber);
            return measure?.StartTime ?? 0;
        }
    }
}
