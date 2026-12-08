#if NET10_0
using System.Runtime.InteropServices;

namespace QueryCat.Backend.Core.Utils;

/// <summary>
/// Polyfill for <see cref="ReadOnlyMemoryStream" /> for .NET 10 and lower. It is needed only
/// for compatibility. Mirrors the .NET 11 API: the only constructor accepts <see cref="ReadOnlyMemory{T}" />.
/// </summary>
internal sealed class ReadOnlyMemoryStream : MemoryStream
{
    public ReadOnlyMemoryStream(ReadOnlyMemory<byte> source) : this(GetSegment(source))
    {
    }

    private ReadOnlyMemoryStream(ArraySegment<byte> segment)
        : base(segment.Array!, segment.Offset, segment.Count, writable: false)
    {
    }

    private static ArraySegment<byte> GetSegment(ReadOnlyMemory<byte> source)
        => MemoryMarshal.TryGetArray(source, out var segment) ? segment : new ArraySegment<byte>(source.ToArray());
}
#endif
