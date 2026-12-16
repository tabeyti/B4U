using System;
using System.Collections.Generic;

namespace B4U.Core.Extensions
{
    /// <summary>
    /// Binary-search extensions for <see cref="IReadOnlyList{T}"/> with fast, half-open interval search.
    /// Returns index if found; otherwise bitwise-complement of the insertion point.
    /// </summary>
    public static class BinarySearchExtension
    {
        /// <summary>
        /// Searches the entire list using the specified comparer.
        /// </summary>
        public static int BinarySearch<T>(this IReadOnlyList<T> list, T value, IComparer<T> comparer)
            => BinarySearch(list, 0, list.Count, value, comparer);

        /// <summary>
        /// Searches the entire list using the default comparer.
        /// </summary>
        public static int BinarySearch<T>(this IReadOnlyList<T> list, T value)
            => BinarySearch(list, 0, list.Count, value, comparer: null);

        /// <summary>
        /// Searches the entire list using a comparison delegate.
        /// </summary>
        public static int BinarySearch<T>(this IReadOnlyList<T> list, T value, Comparison<T> comparison)
            => BinarySearch(list, 0, list.Count, value, Comparer<T>.Create(comparison));

        /// <summary>
        /// Searches the given range using the specified comparer (or default if null).
        /// Uses a half-open interval [index, index+length) for clearer bounds.
        /// </summary>
        public static int BinarySearch<T>(this IReadOnlyList<T> list, int index, int length, T value, IComparer<T>? comparer)
        {
            if (list is null) throw new ArgumentNullException(nameof(list));
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            if (list.Count - index < length) throw new ArgumentException("Invalid index/length for list.");

            comparer ??= Comparer<T>.Default;
            return BinarySearchCore(list, index, length, value, comparer);
        }

        // Core half-open interval binary search: [lo, hi)
        private static int BinarySearchCore<T>(IReadOnlyList<T> list, int index, int length, T value, IComparer<T> comparer)
        {
            int lo = index;
            int hi = index + length; // exclusive

            // Find first element not less than value (lower_bound).
            while (lo < hi)
            {
                // Safe mid without overflow using half-open range
                int mid = lo + ((hi - lo) >> 1);
                int cmp = comparer.Compare(list[mid], value);
                if (cmp < 0)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }

            // lo is insertion point; check if value exists at lo
            if (lo < index + length && comparer.Compare(list[lo], value) == 0)
                return lo;

            return ~lo;
        }
    }
}
