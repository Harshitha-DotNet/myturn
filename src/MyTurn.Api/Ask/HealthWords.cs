using System.Text.RegularExpressions;

namespace MyTurn.Api.Ask;

/// <summary>
/// "I feel dizzy" or "how many tablets should I take?" must reach a person, not a search. This is an ordinary
/// list of words. It will sometimes send an ordinary question to a person, which is the safe mistake to make.
/// </summary>
public static partial class HealthWords
{
    public static bool In(string question) => Words().IsMatch(question);

    [GeneratedRegex(@"\b(pain\w*|hurt\w*|ach(e|es|ing)|\w+ache|dizz\w*|faint\w*|breath\w*|bleed\w*|vomit\w*|nause\w*|fever\w*|unwell|worse|collaps\w*|unconscious|emergency|chest|allerg\w*|symptom\w*|dos(e|es|age)|overdose|side effects?|should i take|can i take|feel(ing)? (sick|bad|ill|weak))\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Words();
}
