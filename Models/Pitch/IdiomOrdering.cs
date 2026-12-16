using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models.Resources.Pitch;

namespace Zylafaun.Models.Pitch
{
    /// <summary>
    /// Helper to calculate Idiom order based on Weight and CreationTime.
    /// 
    /// Order rules:
    /// - Order 1 = highest weight (highest precedence)
    /// - Ties broken by CreationTime (earlier = higher precedence = lower order number)
    /// - Maximum 3 Idioms per composition
    /// - Order values: 1, 2, 3
    /// </summary>
    public static class IdiomOrdering
    {
        public const int MaxIdioms = 3;
        public const double MinWeight = 0.0;
        public const double MaxWeight = 1.0;
        public const double DefaultWeight = 1.0;

        /// <summary>
        /// Calculate the order for a collection of Idiom resources.
        /// Returns a dictionary mapping resource IDs to their calculated order (1-3).
        /// </summary>
        public static IReadOnlyDictionary<string, int> CalculateOrders(
            IEnumerable<(string Id, IdiomResource Resource)> idioms)
        {
            if (idioms == null) throw new ArgumentNullException(nameof(idioms));

            var sorted = idioms
                .OrderByDescending(a => a.Resource.Weight)           // Higher weight first
                .ThenBy(a => a.Resource.CreationTime)  // Earlier creation time breaks ties
                .Take(MaxIdioms)
                .ToList();

            var result = new Dictionary<string, int>();
            for (int i = 0; i < sorted.Count; i++)
            {
                result[sorted[i].Id] = i + 1;  // Order 1, 2, 3
            }

            return result;
        }

        /// <summary>
        /// Get the order for a specific Idiom resource ID.
        /// Returns null if the ID is not found or is beyond the top 3.
        /// </summary>
        public static int? GetOrder(
            string resourceId,
            IEnumerable<(string Id, IdiomResource Resource)> idioms)
        {
            var orders = CalculateOrders(idioms);
            return orders.TryGetValue(resourceId, out var order) ? order : null;
        }

        /// <summary>
        /// Get the dominant (Order 1) Idiom resource.
        /// </summary>
        public static (string Id, IdiomResource Resource)? GetDominant(
            IEnumerable<(string Id, IdiomResource Resource)> idioms)
        {
            return idioms
                .OrderByDescending(a => a.Resource.Weight)
                .ThenBy(a => a.Resource.CreationTime)
                .FirstOrDefault();
        }

        /// <summary>
        /// Validate that a new Idiom can be added to the composition.
        /// Returns false if MaxIdioms would be exceeded.
        /// </summary>
        public static bool CanAddIdiom(int currentCount)
        {
            return currentCount < MaxIdioms;
        }

        /// <summary>
        /// Validate weight value.
        /// </summary>
        public static bool IsValidWeight(double weight)
        {
            return weight >= MinWeight && weight <= MaxWeight;
        }
    }
}
