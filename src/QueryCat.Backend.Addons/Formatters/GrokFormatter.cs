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
    [FunctionSignature("grok(pattern: string): object<IRowsFormatter>")]
    public static VariantValue Grok(IExecutionThread thread)
    {
        var pattern = thread.Stack.Pop().AsString;
        return VariantValue.CreateFromObject(new GrokFormatter(pattern));
    }

    private readonly string _pattern;

    public GrokFormatter(string pattern)
    {
        _pattern = pattern;
    }

    /// <inheritdoc />
    public Task<IRowsInput> OpenInputAsync(IBlobData blob, string? key = null, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IRowsInput>(new GrokInput(blob.GetStream(), _pattern, key));
    }

    /// <inheritdoc />
    public Task<IRowsOutput> OpenOutputAsync(IBlobData blob, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public static void RegisterFunctions(IFunctionsManager functionsManager)
    {
        functionsManager.RegisterFunction(Grok);
    }
}
