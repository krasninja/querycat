using System.ComponentModel;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Core.Functions;
using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Formatters;

/// <summary>
/// The formatter for raw input and output.
/// </summary>
internal sealed class RawValueFormatter : IRowsFormatter
{
    [SafeFunction]
    [Description("Raw formatter.")]
    [FunctionFormatters(".bin", ".raw", System.Net.Mime.MediaTypeNames.Application.Octet)]
    [FunctionSignature("raw_fmt(): object<IRowsFormatter>")]
    public static VariantValue Raw(IExecutionThread thread)
    {
        var rowsFormatter = new RawValueFormatter();
        return VariantValue.CreateFromObject(rowsFormatter);
    }

    /// <inheritdoc />
    public Task<IRowsInput> OpenInputAsync(IBlobData blob, string? key = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IRowsInput>(new RawValueInput(blob, key));

    /// <inheritdoc />
    public Task<IRowsOutput> OpenOutputAsync(IBlobData blob, CancellationToken cancellationToken = default)
        => Task.FromResult<IRowsOutput>(new RawValueOutput(blob));

    public static void RegisterFunctions(IFunctionsManager functionsManager)
    {
        functionsManager.RegisterFunction(Raw);
    }
}
