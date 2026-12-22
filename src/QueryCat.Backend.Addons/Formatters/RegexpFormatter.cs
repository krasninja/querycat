using System.ComponentModel;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Core.Functions;
using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Addons.Formatters;

/// <summary>
/// The formatter allows to use regular expression to split string to columns.
/// </summary>
internal sealed class RegexpFormatter : IRowsFormatter
{
    [SafeFunction]
    [Description("Regular expression formatter.")]
    [FunctionSignature("regex(pattern: string, flags?: string, append_unmatched?: boolean := false): object<IRowsFormatter>")]
    public static VariantValue Regex(IExecutionThread thread)
    {
        var pattern = thread.Stack[0].AsString;
        var flags = thread.Stack[1].AsString;
        var appendUnmatchedLines = thread.Stack[2].AsBoolean;
        return VariantValue.CreateFromObject(new RegexpFormatter(pattern, flags, appendUnmatchedLines));
    }

    private readonly string _pattern;
    private readonly string? _flags;
    private readonly bool _appendUnmatchedLines;

    public RegexpFormatter(string pattern, string? flags = null, bool appendUnmatchedLines = false)
    {
        _pattern = pattern;
        _flags = flags;
        _appendUnmatchedLines = appendUnmatchedLines;
    }

    /// <inheritdoc />
    public Task<IRowsInput> OpenInputAsync(IBlobData blob, string? key = null, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IRowsInput>(new RegexpInput(blob.GetStream(), _pattern, _flags, key)
        {
            AppendUnmatchedLines = _appendUnmatchedLines,
        });
    }

    /// <inheritdoc />
    public Task<IRowsOutput> OpenOutputAsync(IBlobData blob, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public static void RegisterFunctions(IFunctionsManager functionsManager)
    {
        functionsManager.RegisterFunction(Regex);
    }
}
