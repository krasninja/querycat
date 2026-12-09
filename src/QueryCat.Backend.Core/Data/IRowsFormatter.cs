using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Core.Data;

/// <summary>
/// Provides method to create input and output of specific format (type).
/// </summary>
public interface IRowsFormatter
{
    /// <summary>
    /// Create input from formatter.
    /// </summary>
    /// <param name="blob">Input stream BLOB.</param>
    /// <param name="key">Unique key to identify input.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Instance of <see cref="IRowsInput" />.</returns>
    Task<IRowsInput> OpenInputAsync(IBlobData blob, string? key = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Create output from formatter.
    /// </summary>
    /// <param name="blob">Output stream BLOB.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Instance of <see cref="IRowsOutput" />.</returns>
    Task<IRowsOutput> OpenOutputAsync(IBlobData blob, CancellationToken cancellationToken = default);
}
