using System.Collections.ObjectModel;

namespace B4U.Core.Extensions
{
    public static class ObservableCollectionExtensions
    {
        /// <summary>
        /// Locates and returns the first item in the collection based on provided check
        /// function.
        /// </summary>
        /// <typeparam name="T">Collection of type T</typeparam>
        /// <param name="collection">This collection</param>
        /// <param name="check">Function to evaluate for find</param>
        /// <returns>An item of type T found in the collection, otherwise default.</returns>
        public static T? Find<T>(this ObservableCollection<T> collection, Func<T, bool> check)
        {
            foreach (var t in collection)
            {
                if (check(t))
                {
                    return t;
                }
            }
            return default;
        }

        /// <summary>
        /// Removes the first item in the collection based on provided check function.
        /// </summary>
        /// <typeparam name="T">Collection of type T</typeparam>
        /// <param name="collection">This collection</param>
        /// <param name="check">Function to evaluate for find</param>
        public static void Remove<T>(this ObservableCollection<T> collection, Func<T, bool> check)
        {
            foreach (var t in collection)
            {
                if (check(t))
                {
                    collection.Remove(t);
                    return;
                }
            }
        }
    }
}