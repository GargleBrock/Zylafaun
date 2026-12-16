using System.Collections;
using System.Collections.Immutable;

namespace Zylafaun.Models.Pitch
{
    public static class PitchContextKeys
    {
        public const string PitchSystemKind = "PitchSystemKind";
        public const string OriginPc = "OriginPc";
        public const string ToneRow = "ToneRow";

        public static bool TryGetPitchSystemKind(ImmutableDictionary<string, object?> localParams, out string? kind)
        {
            kind = null;
            if (localParams == null) return false;
            if (!localParams.TryGetValue(PitchSystemKind, out var v) || v is null) return false;
            kind = v as string;
            return !string.IsNullOrWhiteSpace(kind);
        }

        public static bool TryGetOriginPc(ImmutableDictionary<string, object?> localParams, out int originPc)
        {
            originPc = 0;
            if (localParams == null) return false;
            if (!localParams.TryGetValue(OriginPc, out var v) || v is null) return false;

            return TryCoerceInt(v, out originPc) && originPc is >= 0 and <= 11;
        }

        public static bool TryGetToneRow(ImmutableDictionary<string, object?> localParams, out ImmutableArray<int> row)
        {
            row = ImmutableArray<int>.Empty;
            if (localParams == null) return false;
            if (!localParams.TryGetValue(ToneRow, out var v) || v is null) return false;

            if (v is ImmutableArray<int> ia)
            {
                row = ia;
                return ValidateToneRow(row);
            }

            if (v is int[] arr)
            {
                row = arr.ToImmutableArray();
                return ValidateToneRow(row);
            }

            if (v is IEnumerable enumerable)
            {
                var list = new List<int>();
                foreach (var item in enumerable)
                {
                    if (item is null) return false;
                    if (!TryCoerceInt(item, out var i)) return false;
                    list.Add(i);
                }
                row = list.ToImmutableArray();
                return ValidateToneRow(row);
            }

            return false;
        }

        public static bool ValidateToneRow(ImmutableArray<int> row)
        {
            if (row.IsDefaultOrEmpty) return false;
            if (row.Length != 12) return false;

            var seen = new bool[12];
            foreach (var pc in row)
            {
                if (pc is < 0 or > 11) return false;
                if (seen[pc]) return false;
                seen[pc] = true;
            }

            return true;
        }

        private static bool TryCoerceInt(object v, out int i)
        {
            i = 0;
            if (v is int iv) { i = iv; return true; }
            if (v is long lv) { i = unchecked((int)lv); return true; }
            if (v is double dv) { i = (int)dv; return true; }
            if (v is string s && int.TryParse(s.Trim(), out var parsed)) { i = parsed; return true; }
            return false;
        }
    }
}
