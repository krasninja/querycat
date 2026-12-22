using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using QueryCat.Backend.Core;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Addons.Formatters;

/// <summary>
/// Grok expressions input parser.
/// </summary>
internal sealed partial class GrokInput : IRowsInput, IRowsIteratorParent
{
    // Sources:
    // https://www.elastic.co/guide/en/logstash/current/plugins-filters-grok.html
    // https://www.elastic.co/guide/en/logstash/current/plugins-filters-dissect.html
    // https://github.com/logstash-plugins/logstash-patterns-core/blob/main/patterns/ecs-v1/grok-patterns

    [GeneratedRegex(@"%{(\w+):?(\w+)?:?(\w+)?}", RegexOptions.IgnoreCase)]
    private static partial Regex GrokPatternRegex();

    private readonly IRowsInput _grokImpl;

    private readonly Dictionary<string, string> _localPatterns = new(capacity: 24, StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, DataType> _userTypesMap = new();
    private readonly Dictionary<string, string> _semanticPatternNameMap = new();
    private Func<VariantValue, VariantValue>?[] _converters = [];

    /// <inheritdoc />
    public Column[] Columns => _grokImpl.Columns;

    /// <inheritdoc />
    public string[] UniqueKey => _grokImpl.UniqueKey;

    /// <inheritdoc />
    public QueryContext QueryContext
    {
        get => _grokImpl.QueryContext;
        set
        {
            _grokImpl.QueryContext = value;
        }
    }

    public GrokInput(Stream stream, string pattern, string? key = null, bool appendUnmatchedLines = false)
    {
        var regex = GrokPatternRegex().Replace(pattern, GrokEvaluation);
        _grokImpl = new RegexpInput(stream, regex, key: key, configureColumns: ConfigureColumns)
        {
            AppendUnmatchedLines = appendUnmatchedLines,
        };
    }

    private void ConfigureColumns(IReadOnlyList<Column> columns)
    {
        foreach (var column in columns)
        {
            column.DataType = GetColumnType(column);
        }
    }

    private DataType GetColumnType(Column column)
    {
        if (_userTypesMap.TryGetValue(column.Name, out var type))
        {
            return type;
        }
        if (!_semanticPatternNameMap.TryGetValue(column.Name, out var patternName))
        {
            return column.DataType;
        }
        return patternName switch
        {
            "INT" or "MONTHNUM" or "MONTHNUM2" or "MONTHDAY" or "YEAR" or "HOUR" or "MINUTE" or "SECOND"
                or "BASE16NUM" or "POSINT" or "NONNEGINT" => DataType.Integer,
            "BASE16FLOAT" => DataType.Float,
            "DATE_EU" or "DATE_US" or "TIMESTAMP_ISO8601" or "DATE" or "DATESTAMP_RFC2822" or "HTTPDATE"
                or "DATESTAMP_EVENTLOG" or "DATESTAMP" or "DATESTAMP_RFC822" or "DATESTAMP_OTHER" or "HTTPDERROR_DATE"
                or "SYSLOGTIMESTAMP" => DataType.Timestamp,
            _ => column.DataType,
        };
    }

    private Func<VariantValue, VariantValue>?[] CreateCustomConverters()
    {
        var localConverters = new List<Func<VariantValue, VariantValue>?>();
        foreach (var column in Columns)
        {
            column.DataType = GetColumnType(column);
            Func<VariantValue, VariantValue>? converter = null;

            // Set type based on user input pattern (like %{DATA:port:int}).
            // It is filled during grok pattern parsing.
            if (_userTypesMap.TryGetValue(column.Name, out var type))
            {
                converter = v => v.Cast(type);
            }

            // Determine type and converter for some standard
            // Grok patterns.
            else if (_semanticPatternNameMap.TryGetValue(column.Name, out var patternName))
            {
                switch (patternName)
                {
                    case "INT":
                    case "MONTHNUM":
                    case "MONTHNUM2":
                    case "MONTHDAY":
                    case "YEAR":
                    case "HOUR":
                    case "MINUTE":
                    case "SECOND":
                    case "BASE16NUM":
                    case "POSINT":
                    case "NONNEGINT":
                        converter = v => TryCastVariantValueOrNull(v, DataType.Integer);
                        break;
                    case "BASE16FLOAT":
                        converter = v => TryCastVariantValueOrNull(v, DataType.Float);
                        break;
                    case "DATE_EU":
                        converter = v => TryParseDateTimeOffsetOrNull(v.AsString, "d.M.yyyy", "d/M/yyyy", "d-M-yyyy");
                        break;
                    case "DATE_US":
                        converter = v => TryParseDateTimeOffsetOrNull(v.AsString, "M/d/yyyy", "M-d-yyyy");
                        break;
                    case "TIMESTAMP_ISO8601":
                        // The pattern allows space separator, fraction of a second and no time zone, use the generic parser.
                        converter = v => TryParseDateTimeOffsetOrNull(v.AsString);
                        break;
                    case "DATE":
                        converter = v =>
                        {
                            var result = TryParseDateTimeOffsetOrNull(v.AsString, GrokDateTimeParser.DateFormats);
                            if (result.IsNull)
                            {
                                result = TryParseDateTimeOffsetOrNull(v.AsString);
                            }
                            return result;
                        };
                        break;
                    case "DATESTAMP_RFC2822":
                        converter = v => TryParseDateTimeOffsetOrNull(v.AsString, "ddd, dd MMM yyyy HH:mm:ss zzz");
                        break;
                    case "HTTPDATE":
                        converter = v => TryParseDateTimeOffsetOrNull(v.AsString, "d/MMMM/yyyy':'H':'m':'s zzz");
                        break;
                    case "DATESTAMP_EVENTLOG":
                        converter = v => TryParseDateTimeOffsetOrNull(v.AsString, "yyyyMMddHHmmss");
                        break;
                    case "DATESTAMP":
                        converter = v => GrokDateTimeParser.ParseDateStamp(v.AsString);
                        break;
                    case "DATESTAMP_RFC822":
                        converter = v => GrokDateTimeParser.ParseRfc822(v.AsString);
                        break;
                    case "DATESTAMP_OTHER":
                        converter = v => GrokDateTimeParser.ParseOther(v.AsString);
                        break;
                    case "HTTPDERROR_DATE":
                        converter = v => GrokDateTimeParser.ParseHttpdError(v.AsString);
                        break;
                    case "SYSLOGTIMESTAMP":
                    {
                        // Resolve the year against the same moment for the whole input.
                        var now = DateTimeOffset.UtcNow;
                        converter = v => GrokDateTimeParser.ParseSyslogTimestamp(v.AsString, now);
                        break;
                    }
                }
            }

            localConverters.Add(converter);
        }

        return localConverters.ToArray();
    }

    private static VariantValue TryParseDateTimeOffsetOrNull(ReadOnlySpan<char> input, params string[] formats)
    {
        var styles = DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
        if (formats.Length > 0)
        {
            if (DateTimeOffset.TryParseExact(input, formats, CultureInfo.InvariantCulture, styles, out var dt))
            {
                return new VariantValue(dt);
            }
        }
        else
        {
            if (DateTimeOffset.TryParse(input, CultureInfo.InvariantCulture, styles, out var dt))
            {
                return new VariantValue(dt);
            }
        }

        return VariantValue.Null;
    }

    private static VariantValue TryCastVariantValueOrNull(in VariantValue input, DataType targetType)
    {
        if (input.TryCast(targetType, out var val))
        {
            return val;
        }
        return VariantValue.Null;
    }

    private static string FindGlobalPattern(string name)
    {
        return _globalPatterns.Value.TryGetValue(name, out var pattern) ? pattern : string.Empty;
    }

    private static readonly Lazy<Dictionary<string, string>> _globalPatterns = new(LoadGlobalPatterns);

    private static Dictionary<string, string> LoadGlobalPatterns()
    {
        var patterns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream("QueryCat.Backend.Addons.Formatters.grok-patterns");
        if (stream == null)
        {
            return patterns;
        }

        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length < 2 || line.StartsWith('#'))
            {
                continue;
            }
            var spaceIndex = line.IndexOf(' ');
            if (spaceIndex < 0)
            {
                continue;
            }
            patterns[line.Substring(0, spaceIndex)] = line.Substring(spaceIndex + 1);
        }
        return patterns;
    }

    /// <summary>
    /// Add custom pattern.
    /// </summary>
    /// <param name="semantic">Name.</param>
    /// <param name="pattern">Pattern.</param>
    public void AddPattern(string semantic, string pattern)
    {
        _localPatterns[semantic] = pattern;
    }

    private string FindPattern(string name)
    {
        if (_localPatterns.TryGetValue(name, out var pattern))
        {
            return pattern;
        }
        return FindGlobalPattern(name);
    }

    internal static string EvalPattern(string patternName, Func<string, string>? resolvePattern = null)
    {
        resolvePattern ??= FindGlobalPattern;
        var pattern = resolvePattern(patternName);
        if (pattern == string.Empty)
        {
            throw new QueryCatException($"Cannot find pattern with name '{patternName}'.");
        }

        var previousEvalPattern = string.Empty;
        while (previousEvalPattern != pattern)
        {
            previousEvalPattern = pattern;
            pattern = GrokPatternRegex().Replace(pattern, match =>
            {
                var localPatternName = match.Groups[1].Value;
                // Group the nested pattern, otherwise top-level alternation like in DATE ("%{DATE_US}|%{DATE_EU}")
                // would split the outer pattern.
                return $"(?:{resolvePattern(localPatternName)})";
            });
        }

        return pattern;
    }

    /// <summary>
    /// Evaluate Grok expression (for example, "%{POSINT:pid:int}") into a regular expression.
    /// Unlike the constructor it does not register semantic types, so it can be used to
    /// test patterns against sample data.
    /// </summary>
    /// <param name="expression">Grok expression.</param>
    /// <returns>Regular expression.</returns>
    internal static string EvalExpression(string expression)
    {
        return GrokPatternRegex().Replace(expression, static match =>
        {
            var patternName = match.Groups[1].Value;
            var semantic = match.Groups[2].Value;
            if (string.IsNullOrEmpty(semantic))
            {
                semantic = patternName;
                patternName = "DATA";
            }
            return $"(?<{semantic}>{EvalPattern(patternName)})";
        });
    }

    private string GrokEvaluation(Match match)
    {
        var patternName = match.Groups[1].Value;
        var semantic = match.Groups[2].Value;
        if (string.IsNullOrEmpty(semantic))
        {
            semantic = patternName;
            patternName = "DATA";
        }
        var type = match.Groups[3].ValueSpan;
        if (type.Length > 0)
        {
            AddColumnUserType(semantic, type.ToString());
        }
        var pattern = EvalPattern(patternName, FindPattern);
        _semanticPatternNameMap[semantic] = patternName;
        return semantic.Length > 0 ? $"(?<{semantic}>{pattern})" : $"(?<{patternName}>{pattern})";
    }

    private void AddColumnUserType(ReadOnlySpan<char> name, string type)
    {
        var dataType = type.ToLowerInvariant() switch
        {
            "int" => DataType.Integer,
            "float" => DataType.Float,
            "datetime" => DataType.Timestamp,
            "str" => DataType.String,
            "string" => DataType.String,
            _ => throw new QueryCatException($"Invalid type '{type}'.")
        };
        _userTypesMap[name.ToString()] = dataType;
    }

    /// <inheritdoc />
    public async Task OpenAsync(CancellationToken cancellationToken = default)
    {
        await _grokImpl.OpenAsync(cancellationToken);

        _converters = CreateCustomConverters();

        // Here is the hack. After original rows input open it tries to determine column types.
        // However, we do not want to do that for columns with converters. So we force them
        // to parse as strings.
        for (var i = 0; i < _converters.Length; i++)
        {
            if (_converters[i] != null)
            {
                _grokImpl.Columns[i].DataType = DataType.String;
            }
        }
        foreach (var column in _grokImpl.Columns)
        {
            if (_userTypesMap.TryGetValue(column.Name, out var type))
            {
                column.DataType = type;
            }
        }
    }

    /// <inheritdoc />
    public Task CloseAsync(CancellationToken cancellationToken = default) => _grokImpl.CloseAsync(cancellationToken);

    /// <inheritdoc />
    public Task ResetAsync(CancellationToken cancellationToken = default) => _grokImpl.ResetAsync(cancellationToken);

    /// <inheritdoc />
    public ErrorCode ReadValue(int columnIndex, out VariantValue value)
    {
        var error = _grokImpl.ReadValue(columnIndex, out value);
        if (error != ErrorCode.OK)
        {
            return error;
        }

        var converter = _converters[columnIndex];
        if (converter != null)
        {
            value = converter.Invoke(value);
        }
        return ErrorCode.OK;
    }

    /// <inheritdoc />
    public ValueTask<bool> ReadNextAsync(CancellationToken cancellationToken = default)
        => _grokImpl.ReadNextAsync(cancellationToken);

    /// <inheritdoc />
    public void Explain(IndentedStringBuilder stringBuilder)
    {
        stringBuilder.AppendLine("Grok");
    }

    /// <inheritdoc />
    public IReadOnlyList<KeyColumn> GetKeyColumns() => _grokImpl.GetKeyColumns();

    /// <inheritdoc />
    public void SetKeyColumnValue(int columnIndex, VariantValue value, VariantValue.Operation operation)
    {
        _grokImpl.SetKeyColumnValue(columnIndex, value, operation);
    }

    /// <inheritdoc />
    public void UnsetKeyColumnValue(int columnIndex, VariantValue.Operation operation)
    {
        _grokImpl.UnsetKeyColumnValue(columnIndex, operation);
    }

    /// <inheritdoc />
    public IEnumerable<IRowsSchema> GetChildren()
    {
        yield return _grokImpl;
    }
}
