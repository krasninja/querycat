using System.ComponentModel;
using QueryCat.Backend.Core;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Core.Functions;
using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Formatters;

/// <summary>
/// Labeled Tab-separated Values (LTSV) format.
/// </summary>
/// <remarks>
/// For reference: http://ltsv.org.
/// </remarks>
internal class LtsvFormatter : IRowsFormatter
{
    [Description("LTSV formatter.")]
    [FunctionSignature("ltsv(): object<IRowsFormatter>")]
    [FunctionFormatters(".ltsv")]
    public static VariantValue Ltsv(IExecutionThread thread)
    {
        var rowsFormatter = new LtsvFormatter();
        return VariantValue.CreateFromObject(rowsFormatter);
    }

    /// <inheritdoc />
    public Task<IRowsInput> OpenInputAsync(IBlobData blob, string? key = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IRowsInput>(new LtsvInput(blob.GetStream(), key: key));

    /// <inheritdoc />
    public Task<IRowsOutput> OpenOutputAsync(IBlobData blob, CancellationToken cancellationToken = default)
    {
        throw new QueryCatException(string.Format(Resources.Errors.FormatterNoOutput, nameof(LtsvFormatter)));
    }

    public static void RegisterFunctions(IFunctionsManager functionsManager)
    {
        functionsManager.RegisterFunction(Ltsv);
    }
}
