using System.ComponentModel;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Core.Functions;
using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Addons.Formatters;

internal class XmlFormatter : IRowsFormatter
{
    [SafeFunction]
    [Description("XML formatter.")]
    [FunctionSignature("xml(xpath?: string): object<IRowsFormatter>")]
    [FunctionFormatters(".xml", ".xsd", "application/xml")]
    public static VariantValue Xml(IExecutionThread thread)
    {
        var rowsSource = new XmlFormatter(thread.Stack.GetAtOrDefault(0).AsString);
        return VariantValue.CreateFromObject(rowsSource);
    }

    private readonly string? _xpath;

    public XmlFormatter(string? xpath = null)
    {
        _xpath = xpath;
    }

    /// <inheritdoc />
    public Task<IRowsInput> OpenInputAsync(IBlobData blob, string? key = null, CancellationToken cancellationToken = default)
    {
        var stream = blob.GetStream();
        return Task.FromResult<IRowsInput>(new XmlInput(stream, _xpath, key ?? string.Empty));
    }

    /// <inheritdoc />
    public Task<IRowsOutput> OpenOutputAsync(IBlobData blob, CancellationToken cancellationToken = default)
        => Task.FromResult<IRowsOutput>(new XmlOutput(blob.GetStream()));

    public static void RegisterFunctions(IFunctionsManager functionsManager)
    {
        functionsManager.RegisterFunction(Xml);
    }
}
