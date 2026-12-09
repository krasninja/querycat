namespace QueryCat.Backend.Commands;

/// <summary>
/// The exception occurs when the object selector cannot find an item
/// by index or key (index is out of range, key is not in dictionary, etc).
/// </summary>
public class CannotFindIndexException : CannotFindIdentifierException
{
    /// <summary>
    /// The indexes that were used to find the item.
    /// </summary>
    public IReadOnlyList<object?> Indexes { get; }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="indexes">The indexes that were used to find the item.</param>
    public CannotFindIndexException(IReadOnlyList<object?> indexes)
        : this(FormatIndexes(indexes), indexes)
    {
    }

    private CannotFindIndexException(string name, IReadOnlyList<object?> indexes)
        : base(name, string.Format(Resources.Errors.CannotFindIndex, name))
    {
        // Copy, the caller may reuse the indexes buffer.
        Indexes = indexes.ToArray();
    }

    internal static string FormatIndexes(IReadOnlyList<object?> indexes) => $"[{string.Join(", ", indexes)}]";
}
