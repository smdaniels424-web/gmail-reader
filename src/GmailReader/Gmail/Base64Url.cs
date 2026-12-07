namespace GmailReader.Gmail;

/// <summary>The URL-safe base64 Gmail uses for message bodies and attachments.</summary>
public static class Base64Url
{
    public static byte[] Decode(string data)
    {
        var base64 = data.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
        return Convert.FromBase64String(base64);
    }

    public static string Encode(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
}
