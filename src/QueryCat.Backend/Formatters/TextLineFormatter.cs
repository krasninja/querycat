using System.ComponentModel;
using QueryCat.Backend.Core;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Core.Functions;
using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Formatters;

/// <summary>
/// Formats the data as a single text line.
/// </summary>
public class TextLineFormatter : IRowsFormatter
{
    [SafeFunction]
    [Description("Text line formatter.")]
    [FunctionFormatters(".txt", "text/plain")]
    [FunctionSignature("text_line(): object<IRowsFormatter>")]
    public static VariantValue TextLine(IExecutionThread thread)
    {
        var rowsFormatter = new TextLineFormatter();
        return VariantValue.CreateFromObject(rowsFormatter);
    }

    /// <inheritdoc />
    public Task<IRowsInput> OpenInputAsync(IBlobData blob, string? key = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IRowsInput>(new TextLineInput(blob.GetStream(), key));

    /// <inheritdoc />
    public Task<IRowsOutput> OpenOutputAsync(IBlobData blob, CancellationToken cancellationToken = default)
    {
        throw new QueryCatException(string.Format(Resources.Errors.FormatterNoOutput, nameof(TextLineFormatter)));
    }

    public static void RegisterFunctions(IFunctionsManager functionsManager)
    {
        functionsManager.RegisterFunction(TextLine);
    }
}
