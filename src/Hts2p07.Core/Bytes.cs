namespace Hts2p07
{
    /// <summary>The few byte helpers .NET Framework does not have.</summary>
    internal static class Bytes
    {
        public static byte[] FromHex(string hex)
        {
            var bytes = new byte[hex.Length / 2];
            for (var i = 0; i < bytes.Length; i++)
                bytes[i] = System.Convert.ToByte(hex.Substring(2 * i, 2), 16);
            return bytes;
        }

        public static string ToHex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "");

        public static byte[] Slice(byte[] source, int start, int length)
        {
            var slice = new byte[length];
            Array.Copy(source, start, slice, 0, length);
            return slice;
        }
    }
}

namespace System.Runtime.CompilerServices
{
    /// <summary>The compiler needs this type for records and init-only properties; .NET Framework does not have it.</summary>
    internal static class IsExternalInit;
}
