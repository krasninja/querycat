using System.ComponentModel;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Core.Functions;
using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Addons.Formatters;

internal sealed class GrokFormatter : IRowsFormatter
{
    [SafeFunction]
    [Description("Grok expression formatter.")]
    [FunctionSignature("grok(pattern: string, append_unmatched?: boolean := false): object<IRowsFormatter>")]
    public static VariantValue Grok(IExecutionThread thread)
    {
        var pattern = thread.Stack[0].AsString;
        var appendUnmatchedLines = thread.Stack[1].AsBoolean;
        return VariantValue.CreateFromObject(new GrokFormatter(pattern, appendUnmatchedLines));
    }

    private readonly string _pattern;
    private readonly bool _appendUnmatchedLines;

    public Action<GrokInput>? ConfigureInput { get; set; }

    public GrokFormatter(string pattern, bool appendUnmatchedLines = false)
    {
        _pattern = pattern;
        _appendUnmatchedLines = appendUnmatchedLines;
    }

    /// <inheritdoc />
    public Task<IRowsInput> OpenInputAsync(IBlobData blob, string? key = null, CancellationToken cancellationToken = default)
    {
        var input = new GrokInput(blob.GetStream(), _pattern, key, appendUnmatchedLines: _appendUnmatchedLines);
        ConfigureInput?.Invoke(input);
        return Task.FromResult<IRowsInput>(input);
    }

    /// <inheritdoc />
    public Task<IRowsOutput> OpenOutputAsync(IBlobData blob, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public static void RegisterFunctions(IFunctionsManager functionsManager)
    {
        functionsManager.RegisterFunction(Grok);
    }
}
