using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Relational;
using QueryCat.Backend.Storage;

namespace QueryCat.Backend.Commands.Select;

/// <summary>
/// Common table expression (WITH clause element). The CTE result is materialized into a rows frame,
/// so each reference can get its own independent cursor and columns (see <see cref="CreateRowsInput" />).
/// </summary>
internal sealed class CommonTableExpression
{
    private readonly RowsFrame? _rowsFrame;
    private readonly IRowsInput? _sharedRowsInput;

    public string Name { get; }

    /// <summary>
    /// The iterator used for columns resolution.
    /// </summary>
    public IRowsIterator RowsIterator { get; }

    /// <summary>
    /// Constructor for materialized CTE.
    /// </summary>
    /// <param name="name">CTE name.</param>
    /// <param name="rowsFrame">Materialized CTE result.</param>
    public CommonTableExpression(string name, RowsFrame rowsFrame)
    {
        Name = name;
        _rowsFrame = rowsFrame;
        RowsIterator = rowsFrame.GetIterator();
    }

    /// <summary>
    /// Constructor for CTE with shared input. Used only for recursive CTE self-reference
    /// while the CTE result is being built.
    /// </summary>
    /// <param name="name">CTE name.</param>
    /// <param name="rowsIterator">Shared rows iterator.</param>
    public CommonTableExpression(string name, IRowsIterator rowsIterator)
    {
        Name = name;
        RowsIterator = rowsIterator;
        _sharedRowsInput = new RowsIteratorInput(rowsIterator);
    }

    /// <summary>
    /// Create rows input for a CTE reference. Materialized CTE returns a new input with
    /// an independent cursor and cloned columns on every call, so multiple references
    /// (joins, unions, subqueries) do not interfere with each other.
    /// </summary>
    /// <returns>Instance of <see cref="IRowsInput" />.</returns>
    public IRowsInput CreateRowsInput()
        => _rowsFrame != null
            ? new RowsIteratorInput(new CteRowsIterator(_rowsFrame))
            : _sharedRowsInput!;

    /// <summary>
    /// Iterator over the materialized CTE result with its own cursor and columns copy,
    /// so per-reference aliases do not interfere with each other.
    /// </summary>
    private sealed class CteRowsIterator : IRowsIterator, IRowsIteratorParent
    {
        private readonly RowsFrameIterator _rowsFrameIterator;

        /// <inheritdoc />
        public Column[] Columns { get; }

        /// <inheritdoc />
        public Row Current => _rowsFrameIterator.Current;

        public CteRowsIterator(RowsFrame rowsFrame)
        {
            _rowsFrameIterator = rowsFrame.GetIterator();
            Columns = rowsFrame.Columns.Select(c => (Column)c.Clone()).ToArray();
        }

        /// <inheritdoc />
        public ValueTask<bool> MoveNextAsync(CancellationToken cancellationToken = default)
            => _rowsFrameIterator.MoveNextAsync(cancellationToken);

        /// <inheritdoc />
        public Task ResetAsync(CancellationToken cancellationToken = default)
            => _rowsFrameIterator.ResetAsync(cancellationToken);

        /// <inheritdoc />
        public void Explain(IndentedStringBuilder stringBuilder)
            => _rowsFrameIterator.Explain(stringBuilder);

        /// <inheritdoc />
        public IEnumerable<IRowsSchema> GetChildren()
        {
            yield return _rowsFrameIterator;
        }
    }
}
