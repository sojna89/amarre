using System;
using System.Collections.Generic;

namespace Remotely.Server.Tests.Localization;

/// <summary>
/// Lecture minimale d'un message ICU MessageFormat : liste ses paramètres (nom, type, style),
/// sous-messages des pluriels/select compris. Lève <see cref="FormatException"/> si les accolades
/// ne sont pas équilibrées. Apostrophes traitées comme ICU (mode DOUBLE_OPTIONAL) : « l'agent » est
/// littéral, « '{' » échappe une accolade, « '' » donne une apostrophe.
/// </summary>
internal static class IcuArguments
{
    public record Argument(string Name, string? Type, string? Style);

    private static readonly HashSet<string> _blockTypes = ["plural", "select", "selectordinal"];

    public static List<Argument> Parse(string pattern)
    {
        var result = new List<Argument>();
        var i = 0;
        ParseMessage(pattern, ref i, nested: false, inPlural: false, result);
        return result;
    }

    private static void ParseMessage(string s, ref int i, bool nested, bool inPlural, List<Argument> result)
    {
        while (i < s.Length)
        {
            var c = s[i];
            if (c == '\'')
            {
                SkipApostrophe(s, ref i, inPlural);
                continue;
            }
            if (c == '}')
            {
                if (nested)
                {
                    return;
                }
                throw new FormatException($"Accolade fermante en trop (position {i}).");
            }
            if (c == '{')
            {
                i++;
                ParseArgument(s, ref i, result);
                continue;
            }
            i++;
        }

        if (nested)
        {
            throw new FormatException("Sous-message non fermé.");
        }
    }

    private static void SkipApostrophe(string s, ref int i, bool inPlural)
    {
        if (i + 1 < s.Length && s[i + 1] == '\'')
        {
            i += 2;
            return;
        }
        if (i + 1 < s.Length && (s[i + 1] is '{' or '}' || (inPlural && s[i + 1] == '#')))
        {
            i += 2;
            while (i < s.Length)
            {
                if (s[i] == '\'')
                {
                    if (i + 1 < s.Length && s[i + 1] == '\'')
                    {
                        i += 2;
                        continue;
                    }
                    i++;
                    return;
                }
                i++;
            }
            return;
        }
        i++;
    }

    private static void ParseArgument(string s, ref int i, List<Argument> result)
    {
        var name = ReadUntil(s, ref i, ',', '}').Trim();
        if (name.Length == 0)
        {
            throw new FormatException($"Paramètre sans nom (position {i}).");
        }

        if (s[i] == '}')
        {
            i++;
            result.Add(new Argument(name, null, null));
            return;
        }

        i++; // ','
        var type = ReadUntil(s, ref i, ',', '}').Trim();

        if (_blockTypes.Contains(type))
        {
            result.Add(new Argument(name, type, null));
            if (s[i] != ',')
            {
                throw new FormatException($"« {name} » : options attendues après « {type} ».");
            }
            i++;
            ParseOptions(s, ref i, type != "select", result);
            return;
        }

        string? style = null;
        if (s[i] == ',')
        {
            i++;
            style = ReadUntil(s, ref i, '}').Trim();
        }
        i++; // '}'
        result.Add(new Argument(name, type, style));
    }

    private static void ParseOptions(string s, ref int i, bool inPlural, List<Argument> result)
    {
        var selectors = new List<string>();
        while (true)
        {
            SkipWhitespace(s, ref i);
            if (i >= s.Length)
            {
                throw new FormatException("Options non fermées.");
            }
            if (s[i] == '}')
            {
                i++;
                // intl-messageformat (viewer) refuse un pluriel ou un select sans « other ».
                if (!selectors.Contains("other"))
                {
                    throw new FormatException("Option « other » obligatoire.");
                }
                return;
            }

            var start = i;
            while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] is not '{' and not '}')
            {
                i++;
            }
            var selector = s[start..i];
            if (selector.StartsWith("offset:", StringComparison.Ordinal))
            {
                continue;
            }
            if (selector.Length == 0)
            {
                throw new FormatException($"Sélecteur vide (position {i}).");
            }

            SkipWhitespace(s, ref i);
            if (i >= s.Length || s[i] != '{')
            {
                throw new FormatException($"« {{ » attendue après « {selector} ».");
            }
            i++;
            ParseMessage(s, ref i, nested: true, inPlural, result);
            i++; // '}' du sous-message
            selectors.Add(selector);
        }
    }

    private static string ReadUntil(string s, ref int i, params char[] stops)
    {
        var start = i;
        while (i < s.Length && Array.IndexOf(stops, s[i]) < 0)
        {
            if (s[i] == '{')
            {
                throw new FormatException($"« {{ » inattendue (position {i}).");
            }
            i++;
        }
        if (i >= s.Length)
        {
            throw new FormatException("Paramètre non fermé.");
        }
        return s[start..i];
    }

    private static void SkipWhitespace(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i]))
        {
            i++;
        }
    }
}
