using System;
using System.Collections.Generic;
using System.Linq;

namespace RevitFamilyImporter.LinkedViews
{
    internal static class CommonLinkedViewNames
    {
        internal static List<string> Find(IEnumerable<IEnumerable<string>> rows)
        {
            HashSet<string>? common = null;
            foreach (var row in rows)
            {
                var unique = row.GroupBy(name => name, StringComparer.Ordinal).Where(group => group.Count() == 1).Select(group => group.Key);
                if (common == null) common = new HashSet<string>(unique, StringComparer.Ordinal);
                else common.IntersectWith(unique);
            }
            return common?.OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList() ?? new List<string>();
        }
    }
}
