using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Zylafaun.Services.Styles
{
    /// <summary>What kind of thing one value of a style is, so that a window knows
    /// how to show it and what may be typed into it.</summary>
    public enum StyleValueKind
    {
        /// <summary>A number that may have a fraction.</summary>
        Number,
        /// <summary>A whole number.</summary>
        WholeNumber,
        /// <summary>Yes or no.</summary>
        YesNo,
        /// <summary>One of a fixed list of names (<see cref="StyleValue.Choices"/>).</summary>
        Choice,
        /// <summary>Text. A set of names is text too: the names, separated by commas.</summary>
        Text,
    }

    /// <summary>
    /// One value of a style: where it stands in the style's data
    /// (<paramref name="Path"/>: the names of the code, joined by "/", a list's
    /// members numbered from 1), its kind, and the value.
    /// </summary>
    public sealed record StyleValue(string Path, StyleValueKind Kind, object Value, IReadOnlyList<string>? Choices = null);

    /// <summary>
    /// Reads every single value out of a style's data and puts one back (ruling
    /// C155, 2026-11-24: the style library). A style's data is held in records
    /// whose values cannot be changed in place (the settings presets, the profile
    /// blocks, a writing technique's settings); <see cref="Flatten"/> lists their
    /// values one by one with the path each stands at, and <see cref="With"/>
    /// returns a copy of the data in which the value at one path is another. The
    /// data given is never changed: every record, list, table and tuple on the way
    /// to the value is copied, and everything else is shared with the original.
    /// </summary>
    public static class StyleValueTree
    {
        /// <summary>Stands between the names of a path.</summary>
        public const char Separator = '/';

        /// <summary>Stands between the names of a set written as text.</summary>
        private const string SetSeparator = ", ";

        /// <summary>
        /// Every value of <paramref name="root"/>, in the order the code declares
        /// them. A member that holds nothing (null) gives no value.
        /// <paramref name="skip"/> names members that are not a style's values
        /// (the style's own name; fields a composer sets while it writes).
        /// </summary>
        public static IReadOnlyList<StyleValue> Flatten(object root, string prefix = "", Func<PropertyInfo, bool>? skip = null)
        {
            var values = new List<StyleValue>();
            Walk(root, prefix, null, skip, values);
            return values;
        }

        private static void Walk(object? node, string path, IList<string?>? tupleNames, Func<PropertyInfo, bool>? skip,
            List<StyleValue> into, bool namedByItsMode = false)
        {
            switch (node)
            {
                case null:
                    return;
                case double:
                    // D391: double is the program's one number type with a fraction.
                    into.Add(new StyleValue(path, StyleValueKind.Number, node));
                    return;
                case int or long or short or byte:
                    into.Add(new StyleValue(path, StyleValueKind.WholeNumber, Convert.ToInt64(node, CultureInfo.InvariantCulture)));
                    return;
                case bool:
                    into.Add(new StyleValue(path, StyleValueKind.YesNo, node));
                    return;
                case string:
                    into.Add(new StyleValue(path, StyleValueKind.Text, node));
                    return;
                case Enum:
                    into.Add(new StyleValue(path, StyleValueKind.Choice, node.ToString()!, Enum.GetNames(node.GetType())));
                    return;
                case ITuple tuple:
                    for (int i = 0; i < tuple.Length; i++)
                        Walk(tuple[i], Join(path, TupleName(tupleNames, i)), null, skip, into);
                    return;
                case IDictionary table:
                    foreach (DictionaryEntry entry in table)
                        Walk(entry.Value, Join(path, Convert.ToString(entry.Key, CultureInfo.InvariantCulture)!), tupleNames, skip, into);
                    return;
            }

            if (IsSetOfNames(node.GetType()))
            {
                into.Add(new StyleValue(path, StyleValueKind.Text, SetAsText((IEnumerable<string>)node)));
                return;
            }
            if (node is IEnumerable list)
            {
                // A list's members are numbered from 1; a line that names its mode
                // (a table with one line a mode) stands under the mode's name.
                int number = 1;
                foreach (object? item in list)
                {
                    string? mode = ModeNamed(item);
                    Walk(item, Join(path, mode ?? number.ToString(CultureInfo.InvariantCulture)), tupleNames, skip, into,
                        namedByItsMode: mode is not null);
                    number++;
                }
                return;
            }

            foreach (var property in ValueProperties(node.GetType()))
            {
                if (skip?.Invoke(property) == true) continue;
                if (namedByItsMode && property.Name == ModeProperty) continue;
                Walk(property.GetValue(node), Join(path, property.Name), TupleNames(property), skip, into);
            }
        }

        private const string ModeProperty = "Mode";

        /// <summary>The mode a line of a table names, where the line is a record with
        /// a text value called Mode; null for any other member of a list.</summary>
        private static string? ModeNamed(object? item)
        {
            if (item is null or string or ITuple || item.GetType().IsPrimitive) return null;
            var property = item.GetType().GetProperty(ModeProperty, BindingFlags.Public | BindingFlags.Instance);
            return property?.PropertyType == typeof(string) && property.GetValue(item) is string { Length: > 0 } mode ? mode : null;
        }

        /// <summary>
        /// A copy of <paramref name="root"/> in which the value at
        /// <paramref name="path"/> is <paramref name="value"/>. The value may be
        /// given as a number, a yes or no, or text; it is read as the kind the
        /// value at that path is. Throws <see cref="ArgumentException"/> when the
        /// path names nothing in the data or the value cannot be read as that kind.
        /// </summary>
        public static object With(object root, string path, object value)
        {
            if (root is null) throw new ArgumentNullException(nameof(root));
            return SetAt(root, path.Split(Separator), 0, value, null, path);
        }

        private static object SetAt(object node, string[] names, int at, object value, IList<string?>? tupleNames, string path)
        {
            string name = names[at];
            bool last = at == names.Length - 1;

            if (node is ITuple tuple)
            {
                int index = TupleIndex(tupleNames, name, tuple.Length, path);
                var field = node.GetType().GetField("Item" + (index + 1).ToString(CultureInfo.InvariantCulture))
                    ?? throw new ArgumentException($"\"{path}\": the tuple holds no member {index + 1}.");
                object copy = RuntimeHelpers.GetObjectValue(node)!;
                object? member = field.GetValue(node);
                field.SetValue(copy, last
                    ? ReadAs(value, field.FieldType, path)
                    : SetAt(member ?? throw Nothing(path), names, at + 1, value, null, path));
                return copy;
            }

            if (node is IDictionary table)
            {
                Type valueType = TableValueType(node.GetType());
                var copy = (IDictionary)Activator.CreateInstance(
                    typeof(Dictionary<,>).MakeGenericType(typeof(string), valueType), StringComparer.Ordinal)!;
                bool found = false;
                foreach (DictionaryEntry entry in table)
                {
                    string key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture)!;
                    if (key != name) { copy[key] = entry.Value; continue; }
                    found = true;
                    copy[key] = last
                        ? ReadAs(value, valueType, path)
                        : SetAt(entry.Value ?? throw Nothing(path), names, at + 1, value, tupleNames, path);
                }
                if (!found) throw new ArgumentException($"\"{path}\": the table holds no \"{name}\".");
                return copy;
            }

            if (node is IEnumerable list && node is not string && !IsSetOfNames(node.GetType()))
            {
                Type memberType = ListMemberType(node.GetType());
                var members = list.Cast<object?>().ToList();
                int number = members.FindIndex(m => ModeNamed(m) == name) + 1;
                if (number == 0
                    && (!int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out number)
                        || number < 1 || number > members.Count || ModeNamed(members[number - 1]) is not null))
                    throw new ArgumentException($"\"{path}\": the list holds no member \"{name}\" (it holds {members.Count}).");
                members[number - 1] = last
                    ? ReadAs(value, memberType, path)
                    : SetAt(members[number - 1] ?? throw Nothing(path), names, at + 1, value, tupleNames, path);
                var copy = Array.CreateInstance(memberType, members.Count);
                for (int i = 0; i < members.Count; i++) copy.SetValue(members[i], i);
                return copy;
            }

            var property = ValueProperties(node.GetType()).FirstOrDefault(p => p.Name == name)
                ?? throw new ArgumentException($"\"{path}\": {node.GetType().Name} holds no value named \"{name}\".");
            object? held = property.GetValue(node);
            object changed = last
                ? ReadAs(value, property.PropertyType, path)
                : SetAt(held ?? throw Nothing(path), names, at + 1, value, TupleNames(property), path);
            object clone = MemberwiseCloneOf(node);
            property.SetValue(clone, FitTo(changed, property.PropertyType, path));
            return clone;
        }

        private static ArgumentException Nothing(string path) =>
            new($"\"{path}\": the data holds nothing on the way to that value.");

        // ── Reading a given value as the kind the data holds ─────────────────────

        /// <summary>
        /// <paramref name="value"/> read as <paramref name="type"/>: a number that
        /// may have a fraction, a whole number, a yes or no, the name of a choice, a
        /// set of names, or text. Throws <see cref="ArgumentException"/> when it
        /// cannot be read so.
        /// </summary>
        public static object ReadAs(object value, Type type, string path)
        {
            Type target = Nullable.GetUnderlyingType(type) ?? type;
            try
            {
                if (target == typeof(double))
                {
                    double number = value is string text
                        ? double.Parse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture)
                        : Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    if (double.IsNaN(number) || double.IsInfinity(number))
                        throw new ArgumentException($"\"{path}\": the value is not a number.");
                    return number;
                }
                if (target == typeof(int) || target == typeof(long) || target == typeof(short) || target == typeof(byte))
                {
                    double number = value is string text
                        ? double.Parse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture)
                        : Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    if (number != Math.Floor(number))
                        throw new ArgumentException($"\"{path}\": the value must be a whole number.");
                    return Convert.ChangeType(number, target, CultureInfo.InvariantCulture);
                }
                if (target == typeof(bool))
                {
                    return value switch
                    {
                        bool b => b,
                        string s when s.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase) => true,
                        string s when s.Trim().Equals("no", StringComparison.OrdinalIgnoreCase) => false,
                        string s => bool.Parse(s.Trim()),
                        _ => throw new FormatException(),
                    };
                }
                if (target == typeof(string))
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
                if (target.IsEnum)
                {
                    string name = Convert.ToString(value, CultureInfo.InvariantCulture)!.Trim();
                    if (!Enum.GetNames(target).Contains(name, StringComparer.Ordinal))
                        throw new ArgumentException($"\"{path}\": \"{name}\" is not one of {string.Join(", ", Enum.GetNames(target))}.");
                    return Enum.Parse(target, name);
                }
                if (IsSetOfNames(target))
                    return TextAsSet(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
            }
            catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
            {
                throw new ArgumentException($"\"{path}\": \"{Convert.ToString(value, CultureInfo.InvariantCulture)}\" cannot be read as {KindWords(target)}.");
            }
            throw new ArgumentException($"\"{path}\": a value of the kind {target.Name} cannot be changed here.");
        }

        private static string KindWords(Type type) =>
            type == typeof(double) ? "a number"
            : type == typeof(bool) ? "yes or no"
            : type == typeof(string) ? "text"
            : "a whole number";

        /// <summary>The changed member made to fit the property that holds it: a
        /// list copied as an array fits a property declared as a list of the same
        /// members, or is copied once more into the list the property asks for.</summary>
        private static object FitTo(object changed, Type propertyType, string path)
        {
            if (propertyType.IsInstanceOfType(changed)) return changed;
            Type target = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
            if (target.IsInstanceOfType(changed)) return changed;
            if (changed is Array array && propertyType.IsGenericType
                && propertyType.GetGenericTypeDefinition() == typeof(List<>))
            {
                var list = (IList)Activator.CreateInstance(propertyType)!;
                foreach (object? member in array) list.Add(member);
                return list;
            }
            throw new ArgumentException($"\"{path}\": the changed value does not fit {propertyType.Name}.");
        }

        // ── The shapes of the data ───────────────────────────────────────────────

        /// <summary>A record's values: its public properties that can be read and
        /// set (a record's own properties are set once, when it is made), in the
        /// order the code declares them.</summary>
        private static IEnumerable<PropertyInfo> ValueProperties(Type type) =>
            type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.SetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0)
                .OrderBy(p => p.MetadataToken);

        private static readonly MethodInfo MemberwiseCloneMethod =
            typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance)!;

        private static object MemberwiseCloneOf(object node) => MemberwiseCloneMethod.Invoke(node, null)!;

        private static bool IsSetOfNames(Type type) =>
            type.GetInterfaces().Append(type).Any(i => i.IsGenericType
                && (i.GetGenericTypeDefinition() == typeof(ISet<>) || i.GetGenericTypeDefinition() == typeof(IReadOnlySet<>))
                && i.GetGenericArguments()[0] == typeof(string));

        private static string SetAsText(IEnumerable<string> names) =>
            string.Join(SetSeparator, names.OrderBy(n => n, StringComparer.Ordinal));

        private static HashSet<string> TextAsSet(string text) =>
            new(text.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0), StringComparer.Ordinal);

        private static Type TableValueType(Type type)
        {
            foreach (var i in type.GetInterfaces().Append(type))
                if (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDictionary<,>))
                    return i.GetGenericArguments()[1];
            return typeof(object);
        }

        private static Type ListMemberType(Type type)
        {
            if (type.IsArray) return type.GetElementType()!;
            foreach (var i in type.GetInterfaces().Append(type))
                if (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                    return i.GetGenericArguments()[0];
            return typeof(object);
        }

        /// <summary>The names the code gives a tuple's members, where the property
        /// that holds the tuple (itself, or in a list or a table) names them.</summary>
        private static IList<string?>? TupleNames(PropertyInfo property) =>
            property.GetCustomAttribute<TupleElementNamesAttribute>()?.TransformNames;

        private static string TupleName(IList<string?>? names, int index) =>
            names is not null && index < names.Count && !string.IsNullOrEmpty(names[index])
                ? names[index]!
                : (index + 1).ToString(CultureInfo.InvariantCulture);

        private static int TupleIndex(IList<string?>? names, string name, int length, string path)
        {
            for (int i = 0; i < length; i++)
                if (TupleName(names, i) == name) return i;
            throw new ArgumentException($"\"{path}\": the tuple holds no member named \"{name}\".");
        }

        private static string Join(string path, string name) =>
            path.Length == 0 ? name : path + Separator + name;
    }
}
