using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LeanTesting.Analyzers;

/// <summary>
/// A small JSON reader (objects, arrays, strings, numbers, literals) so the analyzer has no
/// dependency that would have to be loaded into the compiler.
/// </summary>
internal static class MiniJson
{
    public static object? Parse(string text)
    {
        var i = 0;
        var value = ReadValue(text, ref i);
        SkipWhitespace(text, ref i);
        if (i != text.Length)
        {
            throw new FormatException($"Unexpected data at offset {i}.");
        }

        return value;
    }

    private static object? ReadValue(string s, ref int i)
    {
        SkipWhitespace(s, ref i);
        if (i >= s.Length)
        {
            throw new FormatException("Unexpected end of JSON.");
        }

        switch (s[i])
        {
            case '{':
                return ReadObject(s, ref i);
            case '[':
                return ReadArray(s, ref i);
            case '"':
                return ReadString(s, ref i);
            case 't':
                Expect(s, ref i, "true");
                return true;
            case 'f':
                Expect(s, ref i, "false");
                return false;
            case 'n':
                Expect(s, ref i, "null");
                return null;
            default:
                return ReadNumber(s, ref i);
        }
    }

    private static Dictionary<string, object?> ReadObject(string s, ref int i)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        i++;
        SkipWhitespace(s, ref i);
        if (i < s.Length && s[i] == '}')
        {
            i++;
            return result;
        }

        while (true)
        {
            SkipWhitespace(s, ref i);
            var key = ReadString(s, ref i);
            SkipWhitespace(s, ref i);
            Expect(s, ref i, ":");
            result[key] = ReadValue(s, ref i);
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == ',')
            {
                i++;
                continue;
            }

            Expect(s, ref i, "}");
            return result;
        }
    }

    private static List<object?> ReadArray(string s, ref int i)
    {
        var result = new List<object?>();
        i++;
        SkipWhitespace(s, ref i);
        if (i < s.Length && s[i] == ']')
        {
            i++;
            return result;
        }

        while (true)
        {
            result.Add(ReadValue(s, ref i));
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == ',')
            {
                i++;
                continue;
            }

            Expect(s, ref i, "]");
            return result;
        }
    }

    private static string ReadString(string s, ref int i)
    {
        Expect(s, ref i, "\"");
        var sb = new StringBuilder();
        while (i < s.Length)
        {
            var c = s[i++];
            if (c == '"')
            {
                return sb.ToString();
            }

            if (c != '\\')
            {
                sb.Append(c);
                continue;
            }

            if (i >= s.Length)
            {
                break;
            }

            var e = s[i++];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case 'b': sb.Append('\b'); break;
                case 'f': sb.Append('\f'); break;
                case 'u':
                    sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                    i += 4;
                    break;
                default: sb.Append(e); break;
            }
        }

        throw new FormatException("Unterminated string.");
    }

    private static double ReadNumber(string s, ref int i)
    {
        var start = i;
        while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0)
        {
            i++;
        }

        if (start == i)
        {
            throw new FormatException($"Unexpected character '{s[i]}' at offset {i}.");
        }

        return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private static void Expect(string s, ref int i, string token)
    {
        if (string.CompareOrdinal(s, i, token, 0, token.Length) != 0)
        {
            throw new FormatException($"Expected '{token}' at offset {i}.");
        }

        i += token.Length;
    }

    private static void SkipWhitespace(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i]))
        {
            i++;
        }
    }
}
