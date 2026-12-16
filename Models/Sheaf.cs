using System.Collections;

namespace Zylafaun.Models
{
 /// <summary>
 /// Sheaf: a named set of abstractions (knowledge sources) that also represents
 /// a temporal node in the deep structure hierarchy.
 /// 
 /// A Sheaf IS a temporal span (DeepStructureNode) AND a collection of Abstractions.
 /// When a Sheaf expresses itself, it segments into multiple child Sheaf, with each
 /// child containing its own set of Abstractions.
 /// 
 /// Expression is coordinated by the Sheaf: abstractions within a Sheaf must coordinate
 /// with their siblings before expressing, and this process is managed by the parent Sheaf.
 /// 
 /// The deep structure is a DAG - different paths to surface may have different depths.
 /// </summary>
 public sealed class Sheaf : DeepStructureNode, IEnumerable<Abstraction>
 {
 private readonly Dictionary<string, Abstraction> _byId;

 private readonly Dictionary<int, Dictionary<string, Curves.IPiecewiseMeteredCurve>> _channelCurves = new();

 public Sheaf()
 {
 _byId = new Dictionary<string, Abstraction>(StringComparer.Ordinal);
 }

 public Sheaf(IEnumerable<Abstraction> abstractions)
 {
 if (abstractions == null) throw new ArgumentNullException(nameof(abstractions));
 _byId = new Dictionary<string, Abstraction>(StringComparer.Ordinal);
 foreach (var a in abstractions)
 {
 Add(a);
 }
 }

 /// <summary>
 /// Number of abstractions in this Sheaf
 /// </summary>
 public int Count => _byId.Count;

 /// <summary>
 /// Typed access to child Sheaf (expression results)
 /// </summary>
 public IEnumerable<Sheaf> ChildSheaves => Children.OfType<Sheaf>();

 /// <summary>
 /// Adds an abstraction to this Sheaf. Throws if an abstraction with the same Id already exists.
 /// </summary>
 public void Add(Abstraction abstraction)
 {
 if (abstraction == null) throw new ArgumentNullException(nameof(abstraction));
 if (_byId.ContainsKey(abstraction.Id))
 throw new InvalidOperationException($"Sheaf already contains an abstraction with Id '{abstraction.Id}'.");
 _byId[abstraction.Id] = abstraction;
 }

 /// <summary>
 /// Removes an abstraction by Id.
 /// </summary>
 public bool Remove(string id) => _byId.Remove(id);

 /// <summary>
 /// Try get an abstraction by Id.
 /// </summary>
 public bool TryGet(string id, out Abstraction abstraction) => _byId.TryGetValue(id, out abstraction!);

 /// <summary>
 /// Get an abstraction by Id or throw if not found.
 /// </summary>
 public Abstraction GetRequired(string id)
 {
 if (!_byId.TryGetValue(id, out var a))
 throw new KeyNotFoundException($"Sheaf does not contain abstraction Id '{id}'.");
 return a;
 }

 /// <summary>
 /// Returns all abstractions with the given dimension (e.g., "rhythm", "harmony").
 /// </summary>
 public IEnumerable<Abstraction> ByDimension(string dimension)
 {
 if (dimension == null) throw new ArgumentNullException(nameof(dimension));
 return _byId.Values.Where(a => string.Equals(a.Dimension, dimension, StringComparison.Ordinal));
 }

 /// <summary>
 /// Returns all abstractions for a specific tree id.
 /// </summary>
 public IEnumerable<Abstraction> ByTree(string treeId)
 {
 if (treeId == null) throw new ArgumentNullException(nameof(treeId));
 return _byId.Values.Where(a => string.Equals(a.TreeId, treeId, StringComparison.Ordinal));
 }

 /// <summary>
 /// Enumerates all abstractions in insertion order (dictionary value order is unspecified; use ToList() to materialize).
 /// </summary>
 public IEnumerator<Abstraction> GetEnumerator() => _byId.Values.GetEnumerator();
 IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

 /// <summary>
 /// Creates a new Sheaf from the provided abstractions.
 /// </summary>
 public static Sheaf Of(params Abstraction[] abstractions) => new(abstractions);

 /// <summary>
 /// Returns a read-only snapshot list of all abstractions.
 /// </summary>
 public IReadOnlyList<Abstraction> ToList() => _byId.Values.ToList();

 /// <summary>
 /// Expresses this Sheaf into child Sheaf.
 /// The abstractions within this Sheaf collectively determine the segmentation,
 /// coordinated by this Sheaf.
 /// </summary>
 /// <param name="children">Child Sheaf to add</param>
 /// <param name="validateContiguity">Whether to validate children are contiguous and sum to parent length</param>
 public void Express(IEnumerable<Sheaf> children, bool validateContiguity = true)
 {
 if (children == null) throw new ArgumentNullException(nameof(children));
 
 Children.Clear();
 foreach (var child in children)
 {
 AddChild(child);
 }

 if (validateContiguity && !ValidateChildren())
 {
 throw new InvalidOperationException(
 $"Children of Sheaf '{Name}' are not contiguous or do not sum to parent length {Length}");
 }
 }

 /// <summary>
 /// Transforms this Sheaf into another Sheaf by projecting each source abstraction into
 /// at most one target abstraction (no subdivision). Use this to promote to a higher-level
 /// representation without splitting items. Return null from <paramref name="projector"/>
 /// to drop an item.
 /// </summary>
 public Sheaf TransformNoSubdivision(Func<Abstraction, Abstraction?> projector)
 {
 if (projector == null) throw new ArgumentNullException(nameof(projector));
 var result = new Sheaf();
 foreach (var src in _byId.Values)
 {
 var dst = projector(src);
 if (dst == null) continue;
 if (result._byId.TryGetValue(dst.Id, out var existing))
 {
 if (!string.Equals(existing.Dimension, dst.Dimension, StringComparison.Ordinal) ||
 !string.Equals(existing.TreeId, dst.TreeId, StringComparison.Ordinal))
 {
 throw new InvalidOperationException($"Projection conflict for Id '{dst.Id}'.");
 }
 continue;
 }
 result._byId[dst.Id] = dst;
 }
 return result;
 }

 /// <summary>
 /// Aggregates this Sheaf into a higher-level Sheaf by grouping source abstractions.
 /// </summary>
 public Sheaf AggregateNoSubdivision<TKey>(Func<Abstraction, TKey> keySelector, Func<TKey, IReadOnlyList<Abstraction>, Abstraction?> aggregator)
 {
 if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
 if (aggregator == null) throw new ArgumentNullException(nameof(aggregator));
 var result = new Sheaf();
 var groups = _byId.Values.GroupBy(keySelector);
 foreach (var g in groups)
 {
 var dst = aggregator(g.Key, g.ToList());
 if (dst == null) continue;
 if (result._byId.TryGetValue(dst.Id, out var existing))
 {
 if (!string.Equals(existing.Dimension, dst.Dimension, StringComparison.Ordinal) ||
 !string.Equals(existing.TreeId, dst.TreeId, StringComparison.Ordinal))
 {
 throw new InvalidOperationException($"Aggregation conflict for Id '{dst.Id}'.");
 }
 continue;
 }
 result._byId[dst.Id] = dst;
 }
 return result;
 }

 public bool TryGetFunctionCurve(int channelId, string curveName, out Curves.IPiecewiseMeteredCurve curve)
 {
 if (curveName == null) throw new ArgumentNullException(nameof(curveName));
 curve = null!;
 return _channelCurves.TryGetValue(channelId, out var byName) && byName.TryGetValue(curveName, out curve!);
 }

 public void SetFunctionCurve(int channelId, string curveName, Curves.IPiecewiseMeteredCurve curve)
 {
 if (curveName == null) throw new ArgumentNullException(nameof(curveName));
 if (curve == null) throw new ArgumentNullException(nameof(curve));

 if (!_channelCurves.TryGetValue(channelId, out var byName))
 {
 byName = new Dictionary<string, Curves.IPiecewiseMeteredCurve>(StringComparer.Ordinal);
 _channelCurves[channelId] = byName;
 }

 byName[curveName] = curve;
 }

 public bool RemoveFunctionCurve(int channelId, string curveName)
 {
 if (curveName == null) throw new ArgumentNullException(nameof(curveName));
 return _channelCurves.TryGetValue(channelId, out var byName) && byName.Remove(curveName);
 }

 public IReadOnlyDictionary<string, Curves.IPiecewiseMeteredCurve> GetFunctionCurves(int channelId)
 {
 if (_channelCurves.TryGetValue(channelId, out var byName)) return byName;
 return new Dictionary<string, Curves.IPiecewiseMeteredCurve>(StringComparer.Ordinal);
 }

 public override string ToString()
 {
 return $"Sheaf '{Name}' [{Offset}, {Offset + Length}) Depth={DepthFromRoot} Dist={DistanceToSurface} Branch={BranchIndex} Abstractions={Count}";
 }
 }
}
