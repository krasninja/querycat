using System.ComponentModel;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using QueryCat.Backend.Core;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Core.Functions;
using QueryCat.Backend.Core.Types;
using QueryCat.Backend.Formatters;
using QueryCat.Backend.Utils;

namespace QueryCat.Backend.Addons.Formatters;

/// <summary>
/// Tries to detect formatter by testing well-known patterns.
/// </summary>
internal sealed class AutoRowsFormatter : IRowsFormatter
{
    private const int SampleLinesCount = 10;

    private static readonly TimeSpan _patternMatchTimeout = TimeSpan.FromSeconds(2);

    private readonly ILogger _logger = Application.LoggerFactory.CreateLogger(nameof(AutoRowsFormatter));

    public sealed record FormatPattern
    (
        string Name,
        string[] GrokPatterns // GROK pattern that matches the formatter.
    )
    {
        /// <summary>
        /// Regex that marks a new record (for multiline entries). Optional.
        /// </summary>
        public string RecordStart { get; init; } = string.Empty;

        /// <summary>
        /// Append lines that do not match the pattern to the previous row.
        /// </summary>
        public bool AppendUnmatchedLines { get; init; }
    }

    [SafeFunction]
    [Description("Auto rows formatter.")]
    [FunctionSignature("auto(): object<IRowsFormatter>")]
    [FunctionFormatters(".log")]
    public static VariantValue Auto(IExecutionThread thread)
    {
        var rowsFormatter = new AutoRowsFormatter();
        return VariantValue.CreateFromObject(rowsFormatter);
    }

    /// <inheritdoc />
    public async Task<IRowsInput> OpenInputAsync(IBlobData blob, string? key = null, CancellationToken cancellationToken = default)
    {
        var cacheBlob = new CacheBlobData(blob);
        try
        {
            var rowsFormatter = await GetFormatterAsync(cacheBlob, cancellationToken);
            if (rowsFormatter == null)
            {
                rowsFormatter = new DsvFormatter(
                    delimiter: ' ',
                    delimiterCanRepeat: true);
            }
            return await rowsFormatter.OpenInputAsync(cacheBlob, key, cancellationToken);
        }
        catch
        {
            // The input was not created, so no one else will release the stream.
            cacheBlob.Dispose();
            throw;
        }
    }

    private async Task<IRowsFormatter?> GetFormatterAsync(IBlobData blobData, CancellationToken cancellationToken = default)
    {
        var sampleLines = await ReadSampleLinesAsync(blobData, cancellationToken);
        foreach (var formatPattern in Patterns)
        {
            foreach (var pattern in formatPattern.GrokPatterns)
            {
                if (TestPattern(formatPattern, pattern, sampleLines))
                {
                    _logger.LogTrace("Use pattern '{Pattern}'.", formatPattern.Name);
                    var formatter = new GrokFormatter(pattern, formatPattern.AppendUnmatchedLines);
                    return formatter;
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Read a few non-empty lines from the BLOB to test format patterns against.
    /// The stream is left open, it will be rewound and reused for the actual read.
    /// </summary>
    private static async Task<string[]> ReadSampleLinesAsync(IBlobData blob, CancellationToken cancellationToken)
    {
        var lines = new List<string>(SampleLinesCount);
        var stream = blob.GetStream();
        using var streamReader = new StreamReader(stream, leaveOpen: true);
        while (lines.Count < SampleLinesCount &&
               await streamReader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                lines.Add(line);
            }
        }
        return lines.ToArray();
    }

    /// <summary>
    /// Test the format pattern against sample lines. All lines that start a record must match.
    /// </summary>
    private static bool TestPattern(FormatPattern formatPattern, string pattern, string[] sampleLines)
    {
        if (sampleLines.Length == 0)
        {
            return false;
        }

        var regex = new Regex(GrokInput.EvalExpression(pattern), RegexOptions.None, _patternMatchTimeout);
        var recordStartRegex = !string.IsNullOrEmpty(formatPattern.RecordStart)
            ? new Regex(formatPattern.RecordStart, RegexOptions.None, _patternMatchTimeout)
            : null;
        var hasMatches = false;
        try
        {
            foreach (var line in sampleLines)
            {
                // For multiline records test only lines that start a new record.
                if (recordStartRegex != null && !recordStartRegex.IsMatch(line))
                {
                    continue;
                }
                if (!regex.IsMatch(line))
                {
                    return false;
                }
                hasMatches = true;
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
        return hasMatches;
    }

    /// <inheritdoc />
    public async Task<IRowsOutput> OpenOutputAsync(IBlobData blob, CancellationToken cancellationToken = default)
    {
        var rowsFormatter = new DsvFormatter(
            delimiter: ' ',
            delimiterCanRepeat: true);
        return await rowsFormatter.OpenOutputAsync(blob, cancellationToken);
    }

    public static readonly FormatPattern[] Patterns =
    [
        // syslog
        new(
            Name: "syslog",
            GrokPatterns:
            [
                "%{SYSLOGTIMESTAMP:timestamp} %{SYSLOGHOST:hostname} %{PROG:program}(?:\\[%{POSINT:pid:int}\\])?: %{GREEDYDATA:message}",
                "<%{POSINT:priority:int}>%{NONNEGINT:version:int} %{TIMESTAMP_ISO8601:timestamp} %{NOTSPACE:hostname} %{NOTSPACE:program} %{NOTSPACE:pid} %{NOTSPACE:message_id} %{GREEDYDATA:message}",
            ]),

        // apache_access
        new(
            Name: "apache_access",
            GrokPatterns:
            [
                "%{IPORHOST:clientip} %{NOTSPACE:ident} %{NOTSPACE:auth} \\[%{HTTPDATE:timestamp}\\] \"(?:%{WORD:verb} %{NOTSPACE:request}(?: HTTP/%{NUMBER:httpversion})?|%{DATA:rawrequest})\" %{INT:response:int} (?:%{INT:bytes:int}|-) %{QS:referrer} %{QS:agent}",
                "%{IPORHOST:clientip} %{NOTSPACE:ident} %{NOTSPACE:auth} \\[%{HTTPDATE:timestamp}\\] \"(?:%{WORD:verb} %{NOTSPACE:request}(?: HTTP/%{NUMBER:httpversion})?|%{DATA:rawrequest})\" %{INT:response:int} (?:%{INT:bytes:int}|-)",
            ]),

        // apache_error
        new(
            Name: "apache_error",
            GrokPatterns:
            [
                "\\[%{HTTPDERROR_DATE:timestamp}\\] \\[%{DATA:loglevel}\\](?: \\[pid %{POSINT:pid:int}(?::tid %{POSINT:tid:int})?\\])?(?: \\[client %{IPORHOST:clientip}(?::%{POSINT:port:int})?\\])? %{GREEDYDATA:message}",
            ])
        {
            RecordStart = @"^\[(?:Mon(?:day)?|Tue(?:sday)?|Wed(?:nesday)?|Thu(?:rsday)?|Fri(?:day)?|Sat(?:urday)?|Sun(?:day)?) ",
            AppendUnmatchedLines = true,
        },

        // nginx_access
        new(
            Name: "nginx_access",
            GrokPatterns:
            [
                "%{IPORHOST:remote_addr} - %{NOTSPACE:remote_user} \\[%{HTTPDATE:time_local}\\] \"%{DATA:request}\" %{INT:status:int} %{INT:body_bytes_sent:int} %{QS:http_referer} %{QS:http_user_agent} %{QS:http_x_forwarded_for}",
                "%{IPORHOST:remote_addr} - %{NOTSPACE:remote_user} \\[%{HTTPDATE:time_local}\\] \"%{DATA:request}\" %{INT:status:int} %{INT:body_bytes_sent:int} %{QS:http_referer} %{QS:http_user_agent}",
            ]),

        // nginx_error
        new(
            Name: "nginx_error",
            GrokPatterns:
            [
                "%{DATA:timestamp:datetime} \\[%{LOGLEVEL:loglevel}\\] %{POSINT:pid:int}#%{POSINT:tid:int}: (?:\\*%{NONNEGINT:connection:int} )?%{GREEDYDATA:message}",
            ])
        {
            RecordStart = @"^\d{4}/\d{2}/\d{2} ",
            AppendUnmatchedLines = true,
        },

        // log4j
        new(
            Name: "log4j",
            GrokPatterns:
            [
                "%{TIMESTAMP_ISO8601:timestamp} %{LOGLEVEL:loglevel} \\[%{DATA:thread}\\] %{DATA:logger} - %{GREEDYDATA:message}",
                "%{TIMESTAMP_ISO8601:timestamp} %{LOGLEVEL:loglevel} %{DATA:logger} - %{GREEDYDATA:message}",
            ])
        {
            RecordStart = @"^\d{4}-\d{2}-\d{2}",
            AppendUnmatchedLines = true,
        },

        // logback
        new(
            Name: "logback",
            GrokPatterns:
            [
                "%{TIMESTAMP_ISO8601:timestamp} \\[%{DATA:thread}\\] %{LOGLEVEL:loglevel} %{DATA:logger} - %{GREEDYDATA:message}",
            ])
        {
            RecordStart = @"^\d{4}-\d{2}-\d{2}",
            AppendUnmatchedLines = true,
        },

        // nlog
        new(
            Name: "nlog",
            GrokPatterns:
            [
                "%{TIMESTAMP_ISO8601:timestamp}\\|%{LOGLEVEL:loglevel}\\|%{DATA:logger}\\|%{GREEDYDATA:message}",
                "%{TIMESTAMP_ISO8601:timestamp} \\[%{LOGLEVEL:loglevel}\\] %{DATA:logger} - %{GREEDYDATA:message}",
            ])
        {
            RecordStart = @"^\d{4}-\d{2}-\d{2}",
            AppendUnmatchedLines = true,
        },

        // serilog
        new(
            Name: "serilog",
            GrokPatterns:
            [
                "%{TIMESTAMP_ISO8601:timestamp} \\[%{WORD:loglevel}\\] %{GREEDYDATA:message}",
                "\\[%{TIME:time} %{WORD:loglevel}\\] %{GREEDYDATA:message}",
            ])
        {
            RecordStart = @"^\d{4}-\d{2}-\d{2}",
            AppendUnmatchedLines = true,
        },

        // python
        new(
            Name: "python",
            GrokPatterns:
            [
                "%{TIMESTAMP_ISO8601:timestamp} %{LOGLEVEL:loglevel} %{DATA:logger} %{GREEDYDATA:message}",
                "%{LOGLEVEL:loglevel}:%{DATA:logger}:%{GREEDYDATA:message}",
            ])
        {
            RecordStart = @"^\d{4}-\d{2}-\d{2}",
            AppendUnmatchedLines = true,
        },
    ];

    public static void RegisterFunctions(IFunctionsManager functionsManager)
    {
        functionsManager.RegisterFunction(Auto);
    }
}
