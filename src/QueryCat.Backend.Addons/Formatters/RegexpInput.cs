using System.Text.RegularExpressions;
using QueryCat.Backend.Core;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Types;
using QueryCat.Backend.Core.Utils;
using QueryCat.Backend.Functions;
using QueryCat.Backend.Storage;

namespace QueryCat.Backend.Addons.Formatters;

/// <summary>
/// Regular expressions input parser.
/// </summary>
internal sealed class RegexpInput : StreamRowsInput
{
    public const string DataColumn = "data";

    private readonly Regex _regex;
    private readonly Action<IReadOnlyList<Column>>? _configureColumns;
    private int[] _targetColumnIndexes = [];
    private VariantValue[] _valuesArray = [];
    private VariantValue[]? _pendingValues;
    private int _appendColumnIndex = -1;
    private int _virtualColumnsOffset = 0;

    /// <summary>
    /// Append lines that do not match the pattern to the previous row.
    /// Uses the last column if it is a string; otherwise, adds a "data" column.
    /// </summary>
    internal bool AppendUnmatchedLines { get; set; }

    /// <inheritdoc />
    public RegexpInput(Stream stream, string pattern, string? flags = null, string? key = null,
        Action<IReadOnlyList<Column>>? configureColumns = null)
        : base(stream, new StreamRowsInputOptions
    {
        DelimiterStreamReaderOptions = new DelimiterStreamReader.ReaderOptions
        {
            DetectDelimiter = false,
            CompleteOnEndOfLine = true,
            Culture = Application.Culture,
        },
    }, key ?? string.Empty)
    {
        _regex = new Regex(pattern.Replace("\n", string.Empty), StringFunctions.FlagsToRegexOptions(flags));
        _configureColumns = configureColumns;
    }

    /// <inheritdoc />
    protected override ErrorCode ReadValueInternal(int nonVirtualColumnIndex, DataType type, out VariantValue value)
    {
        value = _valuesArray[nonVirtualColumnIndex];
        return ErrorCode.OK;
    }

    /// <inheritdoc />
    protected override async ValueTask<bool> ReadNextInternalAsync(CancellationToken cancellationToken)
    {
        while (await base.ReadNextInternalAsync(cancellationToken))
        {
            var line = GetInputColumnValue(0).ToString();
            var hasMatch = FillValues(line);
            if (!AppendUnmatchedLines || _appendColumnIndex < 0)
            {
                return true;
            }

            if (!hasMatch)
            {
                if (_pendingValues != null)
                {
                    var value = _pendingValues[_appendColumnIndex];
                    _pendingValues[_appendColumnIndex] = value.IsNull
                        ? new VariantValue(line)
                        : new VariantValue(string.Concat(value.AsString, "\n", line));
                }
                continue;
            }

            if (_pendingValues == null)
            {
                _pendingValues = (VariantValue[])_valuesArray.Clone();
                continue;
            }

            var values = _pendingValues;
            _pendingValues = (VariantValue[])_valuesArray.Clone();
            Array.Copy(values, _valuesArray, values.Length);
            return true;
        }

        if (!AppendUnmatchedLines || _pendingValues == null)
        {
            return false;
        }
        Array.Copy(_pendingValues, _valuesArray, _pendingValues.Length);
        _pendingValues = null;
        return true;
    }

    private bool FillValues(string line)
    {
        Array.Fill(_valuesArray, VariantValue.Null);
        var match = _regex.Match(line);
        var hasMatch = match.Success;
        while (match.Success)
        {
            for (var i = 0; i < match.Groups.Count; i++)
            {
                var colIndex = _targetColumnIndexes[i];
                if (colIndex == -1)
                {
                    continue;
                }

                var columnType = Columns[colIndex + _virtualColumnsOffset].DataType;
                if (match.Groups[i].Success && VariantValue.TryCreateFromString(
                        match.Groups[i].ValueSpan, columnType, out var value))
                {
                    _valuesArray[colIndex] = value;
                }
                else
                {
                    _valuesArray[colIndex] = VariantValue.Null;
                }
            }
            match = match.NextMatch();
        }
        return hasMatch;
    }

    /// <inheritdoc />
    public override Task ResetAsync(CancellationToken cancellationToken = default)
    {
        _pendingValues = null;
        return base.ResetAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected override Task<Column[]> InitializeColumnsAsync(IRowsInput input,
        CancellationToken cancellationToken = default)
    {
        var numbers = _regex.GetGroupNumbers().Select(gn => gn.ToString()).ToArray();
        var names = _regex.GetGroupNames();
        _targetColumnIndexes = new int[names.Length];
        var columns = new List<Column>(names.Length);
        Array.Fill(_targetColumnIndexes, -1);
        for (var i = 0; i < names.Length; i++)
        {
            // Select only named groups.
            if (names[i] == numbers[i])
            {
                continue;
            }

            columns.Add(new Column(names[i], DataType.String));
            _targetColumnIndexes[i] = columns.Count - 1;
        }
        _appendColumnIndex = columns.Count - 1;
        if (AppendUnmatchedLines)
        {
            _configureColumns?.Invoke(columns);
            if (columns.Count > 0 && columns[^1].DataType != DataType.String)
            {
                columns.Add(new Column(DataColumn, DataType.String));
                _appendColumnIndex = columns.Count - 1;
            }
        }
        _valuesArray = new VariantValue[columns.Count];
        Array.Fill(_valuesArray, VariantValue.Null);
        _virtualColumnsOffset = GetVirtualColumns().Count;
        return Task.FromResult(columns.ToArray());
    }
}
