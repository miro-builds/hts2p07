using System.Text;

namespace Hts2p07.Tests;

internal static class Helpers
{
    /// <summary>Hex digits to bytes, written apart from the converter's own helper.</summary>
    public static byte[] Hex(string hex) =>
        [.. Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(2 * i, 2), 16))];

    public static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    public static byte[] Slice(byte[] source, int start, int length) => [.. source.Skip(start).Take(length)];

    public static DirectoryInfo TempFolder(string prefix) =>
        Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N")));
}
