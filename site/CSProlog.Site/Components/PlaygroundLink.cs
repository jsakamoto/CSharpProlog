using System.Buffers.Text;
using System.IO.Compression;
using System.Text;

namespace CSProlog.Site.Components;

/// <summary>
/// Turns the inputs of the playground into the fragment of a URL, and back.
/// The inputs are compressed with Deflate and written in Base64url, so that a long program still fits in a URL.
/// </summary>
internal static class PlaygroundLink
{
    private const string Prefix = "#code=";

    // Stops a crafted link from making a huge string when it is decompressed.
    private const int MaxTextBytes = 1024 * 1024;

    /// <summary>
    /// Returns the fragment for the given inputs and the text in the input box, or an empty string when both are empty.
    /// </summary>
    public static string Encode(IEnumerable<string> inputs, string draft)
    {
        // NUL separates the inputs, because Prolog text never contains it. The text in the input box comes last.
        var text = string.Join('\0', inputs.Append(draft));
        if (text.Length == 0)
        {
            return "";
        }
        using var compressed = new MemoryStream();
        using (var deflate = new DeflateStream(compressed, CompressionLevel.SmallestSize))
        {
            deflate.Write(Encoding.UTF8.GetBytes(text));
        }
        return Prefix + Base64Url.EncodeToString(compressed.ToArray());
    }

    /// <summary>
    /// Reads the inputs and the text in the input box from the fragment of a URL. Returns <see langword="false"/> when the fragment is not one made by <see cref="Encode"/>.
    /// </summary>
    public static bool TryDecode(string fragment, out List<string> inputs, out string draft)
    {
        inputs = [];
        draft = "";
        if (!fragment.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }
        try
        {
            var bytes = Base64Url.DecodeFromChars(fragment.AsSpan(Prefix.Length));
            using var deflate = new DeflateStream(new MemoryStream(bytes), CompressionMode.Decompress);
            using var text = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = deflate.Read(buffer)) > 0)
            {
                if (text.Length + read > MaxTextBytes)
                {
                    return false;
                }
                text.Write(buffer, 0, read);
            }
            var parts = Encoding.UTF8.GetString(text.ToArray()).Split('\0');
            inputs = [.. parts[..^1]];
            draft = parts[^1];
            return true;
        }
        catch (Exception exception) when (exception is FormatException or InvalidDataException)
        {
            return false;
        }
    }
}
