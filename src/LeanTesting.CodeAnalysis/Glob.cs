using System.Text;
using System.Text.RegularExpressions;

namespace LeanTesting.CodeAnalysis;

/// <summary>Minimal glob matching on forward-slash paths: <c>**</c>, <c>*</c> and <c>?</c>.</summary>
public static class Glob
{
    /// <summary>Converts a glob to an anchored regular expression.</summary>
    public static Regex ToRegex(string glob)
    {
        var sb = new StringBuilder("^");
        for (var i = 0; i < glob.Length; i++)
        {
            var c = glob[i];
            if (c == '*' && i + 1 < glob.Length && glob[i + 1] == '*')
            {
                // `**/` matches zero or more directories; a trailing `**` matches anything.
                if (i + 2 < glob.Length && glob[i + 2] == '/')
                {
                    sb.Append("(?:.*/)?");
                    i += 2;
                }
                else
                {
                    sb.Append(".*");
                    i++;
                }
            }
            else if (c == '*')
            {
                sb.Append("[^/]*");
            }
            else if (c == '?')
            {
                sb.Append("[^/]");
            }
            else
            {
                sb.Append(Regex.Escape(c.ToString()));
            }
        }

        return new Regex(sb.Append('$').ToString(), RegexOptions.CultureInvariant);
    }

    /// <summary>Whether <paramref name="path"/> matches <paramref name="glob"/>.</summary>
    public static bool IsMatch(string glob, string path) => ToRegex(glob).IsMatch(path.Replace('\\', '/'));
}
