using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Utils;

/// <summary>
/// BLOB data decorator that opens the underlying stream only once.
/// </summary>
internal sealed class CacheBlobData : IBlobData, IDisposable
{
    private readonly IBlobData _blob;
    private Stream? _stream;
    private CacheStream? _cacheStream;

    /// <inheritdoc />
    public string Name => _blob.Name;

    /// <inheritdoc />
    public long Length => _stream is { CanSeek: true } ? _stream.Length : _blob.Length;

    /// <inheritdoc />
    public string ContentType => _blob.ContentType;

    public CacheBlobData(IBlobData blob)
    {
        _blob = blob;
    }

    /// <inheritdoc />
    public Stream GetStream()
    {
        if (_stream == null)
        {
            _stream = _blob.GetStream();
            if (!_stream.CanSeek)
            {
                _cacheStream = new CacheStream(_stream);
            }
            return _cacheStream ?? _stream;
        }

        // Rewind to the beginning for the next consumer. Stop caching so that the actual
        // read streams through without buffering the whole input in memory.
        if (_cacheStream != null)
        {
            _cacheStream.Freeze();
            _cacheStream.Seek(0, SeekOrigin.Begin);
            return _cacheStream;
        }
        _stream.Seek(0, SeekOrigin.Begin);
        return _stream;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_cacheStream != null)
        {
            _cacheStream.Dispose();
            _cacheStream = null;
        }
        if (_stream != null)
        {
            _stream.Dispose();
            _stream = null;
        }
    }
}
