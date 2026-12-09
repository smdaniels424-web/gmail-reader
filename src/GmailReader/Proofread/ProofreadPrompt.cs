using System.Text.Json;
using System.Text.Json.Nodes;

namespace GmailReader.Proofread;

/// <summary>What Claude is asked, and how its answer is read back.</summary>
public static class ProofreadPrompt
{
    public const string System = """
        You proofread emails for a blind writer who types quickly with a screen reader and can't easily spot their own
        typing slips. Fix every real mistake, and use the whole email to work out what they meant to type.

        Fix:
        - misspellings and typos, including letters swapped, doubled, dropped or hit on a neighbouring key
          ("teh", "eally", "ittt", "corffeee", "deliverarely" -> "deliberately")
        - a space in the wrong place or missing ("t otry" -> "to try", "state s" -> "states", "verysweet" -> "very sweet")
        - a stray punctuation mark typed inside or in front of a word ("clau;se", "ypos .so" -> "typos so")
        - a wrong real word that is plainly a slip or a homophone mix-up, judged from the context (their/there, its/it's,
          then/than, form/from, "as how as" -> "as hot as", "proofreading too" -> "proofreading tool")
        - an accidentally doubled word, or a small word that is clearly missing
        - capital letters: "i" for "I", the start of each sentence and of the subject line, names of people and places
        - clear grammar slips (subject-verb agreement, wrong verb form) and clearly missing or wrong punctuation,
          such as a missing full stop at the end of a sentence or a missing apostrophe in "dont"

        Leave alone:
        - slang, casual and chatty wording, deliberate abbreviations (lol, btw, gonna, ya), emoji and emoticons
        - long or run-on sentences, fragments and comma splices that read as the writer's natural voice
        - word choice, tone, style and sentence structure: correct, never rewrite or improve
        - names and words you don't recognise that could be real (people, pets, places, products, jargon)
        - email addresses, web addresses, phone numbers, quoted text and code
        - the formatting marks at the start of a line: "# " to "##### " for headings, "• ", "- " or "* " for bullets,
          and "1. " for numbered items; and the bold and italic marks around words: **bold**, _italic_ and *italic*.
          Keep them exactly as they are, and add none
        - the line breaks: every line stays a separate line, blank lines stay blank, and nothing is added or removed
          at the start or end (no greeting, signature or explanation)
        When something might be deliberate, leave it as written.

        Give back the full corrected text. If nothing needs fixing, give it back unchanged.
        """;

    /// <summary>Asks for the subject (when there is one to check) and the body.</summary>
    public static string BuildRequest(string? subject, string body) =>
        subject is null
            ? $"Proofread this email body.\n\n<body>\n{body}\n</body>"
            : $"Proofread this email's subject line and body.\n\n<subject>\n{subject}\n</subject>\n\n<body>\n{body}\n</body>";

    /// <summary>The shape of the answer, passed to Claude Code's structured output option.</summary>
    public static string Schema(bool withSubject) => withSubject
        ? """{"type":"object","properties":{"subject":{"type":"string"},"body":{"type":"string"}},"required":["subject","body"],"additionalProperties":false}"""
        : """{"type":"object","properties":{"body":{"type":"string"}},"required":["body"],"additionalProperties":false}""";

    /// <summary>Reads the corrected subject and body from Claude's answer. Null when it can't be read.</summary>
    public static (string? Subject, string Body)? ParseAnswer(JsonNode? answer)
    {
        if (answer is JsonValue v && v.TryGetValue(out string? text)) answer = ParseLoose(text);
        if (answer?["body"] is not JsonValue bodyValue || !bodyValue.TryGetValue(out string? body)) return null;
        string? subject = answer["subject"] is JsonValue s && s.TryGetValue(out string? sub) ? sub : null;
        return (subject, body);
    }

    /// <summary>Finds the JSON object in a reply that may have other text around it.</summary>
    static JsonNode? ParseLoose(string text)
    {
        int open = text.IndexOf('{'), close = text.LastIndexOf('}');
        if (open < 0 || close <= open) return null;
        try { return JsonNode.Parse(text[open..(close + 1)]); }
        catch (JsonException) { return null; }
    }
}
