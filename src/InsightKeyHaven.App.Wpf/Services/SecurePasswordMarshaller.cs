using System.Buffers;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;

namespace InsightKeyHaven.App.Wpf.Services;

public static class SecurePasswordMarshaller
{
    public static byte[] ToUtf8Bytes(SecureString secureString)
    {
        ArgumentNullException.ThrowIfNull(secureString);
        if (secureString.Length == 0) return [];

        var buffer = ArrayPool<char>.Shared.Rent(secureString.Length);
        IntPtr pointer = IntPtr.Zero;
        try
        {
            pointer = Marshal.SecureStringToGlobalAllocUnicode(secureString);
            Marshal.Copy(pointer, buffer, 0, secureString.Length);
            var chars = buffer.AsSpan(0, secureString.Length);
            var bytes = new byte[Encoding.UTF8.GetByteCount(chars)];
            Encoding.UTF8.GetBytes(chars, bytes.AsSpan());
            return bytes;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(buffer.AsSpan()));
            ArrayPool<char>.Shared.Return(buffer, clearArray: true);
            if (pointer != IntPtr.Zero) Marshal.ZeroFreeGlobalAllocUnicode(pointer);
        }
    }
}
