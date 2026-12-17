using System;
using System.Collections.Generic;
using System.Linq;
using StdOttStandard.Linq.Sort;

namespace StdOttStandard.TextSearch
{
    public class TextSearcher<T>
    {
        public string[] Separators { get; set; }

        public Func<T, IEnumerable<string>> Stringifier { get; set; }

        public double MinPriority { get; set; } = 0;

        public double MinPriorityOfBestResult { get; set; } = 0.1;

        public TextSearcher(string[] separators, Func<T, string[]> stringifier)
        {
            Separators = separators;
            Stringifier = stringifier;
        }

        private string[] SplitText(string text)
        {
            return text.Split(Separators).Where(p => p.Length > 0).ToArray();
        }

        private static IEnumerable<(int index, double overlap, bool caseMatch)> GetContainingIndexes(string[] parts,
            string searchTerm)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Contains(searchTerm))
                {
                    yield return (i, searchTerm.Length / (double)parts[i].Length, true);
                }
                else if (parts[i].ToUpper().Contains(searchTerm.ToUpper()))
                {
                    yield return (i, searchTerm.Length / (double)parts[i].Length, false);
                }
            }
        }

        private static double GetSearchPriority(string[] searchTermParts, int searchTermPartIndex, string[] textParts,
            int lastTextPartIndex)
        {
            double highestPriority = 0;

            if (searchTermParts.Length > searchTermPartIndex + 1)
            {
                // priority if current search term part would be skipped
                highestPriority =
                    GetSearchPriority(searchTermParts, searchTermPartIndex + 1, textParts, lastTextPartIndex);
            }

            // Value between 0 and 1. Lower values means priority of parts that don't chain fall faster
            const double fallFactor = 0.2;
            // Higher value means chaining matches have higher priority
            const double chainingFactor = 20;
            // Effect of position of search part in text parts. Higher value means that earlier is better.
            const double positionFactor = 0.4;
            // Value which is multiplied to priority if case does not match
            const double ignoreCaseFactor = 0.9;

            string searchTermPart = searchTermParts[searchTermPartIndex];
            foreach ((int index, double overlapFactor, bool caseMatch) in GetContainingIndexes(textParts,
                         searchTermPart))
            {
                double multiplier = searchTermPart.Length * overlapFactor;
                if (index > lastTextPartIndex)
                {
                    multiplier += Math.Pow(fallFactor, index - lastTextPartIndex) * chainingFactor;
                }
                else
                {
                    multiplier += multiplier / (index + 1) * positionFactor;
                }

                double priority = (caseMatch ? 1 : ignoreCaseFactor) * multiplier;
                if (searchTermParts.Length > searchTermPartIndex + 1)
                {
                    double followingPriority =
                        GetSearchPriority(searchTermParts, searchTermPartIndex + 1, textParts, index);
                    priority += followingPriority * multiplier;
                }

                if (highestPriority < priority) highestPriority = priority;
            }

            return highestPriority;
        }

        public IEnumerable<T> Search(IEnumerable<T> src, string searchTerm, Func<bool> isCanceled = null)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string[] searchTermParts = SplitText(searchTerm);

            double bestPriority = 0;
            List<TextSearchResult<T>> results = new List<TextSearchResult<T>>();
            foreach (T item in src)
            {
                if (isCanceled?.Invoke() == true) yield break;

                IEnumerable<string> itemLines = Stringifier(item);
                double priority = itemLines.Select(line =>
                {
                    if (line == null) return 0;

                    string[] textParts = SplitText(line);
                    return GetSearchPriority(searchTermParts, 0, textParts, int.MaxValue);
                }).Sum();

                if (priority > MinPriority && priority > bestPriority * MinPriorityOfBestResult)
                {
                    results.Add(new TextSearchResult<T>(priority, item));

                    if (priority > bestPriority) bestPriority = priority;
                }
            }

            foreach (TextSearchResult<T> result in results.HeapSortDesc(r => r.Priority))
            {
                if (isCanceled?.Invoke() == true) yield break;
                if (bestPriority * MinPriorityOfBestResult > result.Priority) yield break;

                yield return result.Data;
            }
        }
    }
}