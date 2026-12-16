using QueryCat.Backend.Core.Functions;

namespace QueryCat.Backend.Formatters;

internal static class Registration
{
    public static void Register(IFunctionsManager functionsManager)
    {
        DsvFormatter.RegisterFunctions(functionsManager);
        LtsvFormatter.RegisterFunctions(functionsManager);
        NullRowsFormatter.RegisterFunctions(functionsManager);
        RawValueFormatter.RegisterFunctions(functionsManager);
        TextLineFormatter.RegisterFunctions(functionsManager);

        // File extensions.
        FormattersInfo.RegisterFormatter(".tsv", (fm, et, args) => fm.CallFunctionAsync("csv", et, args.Add("delimiter", '\t')));
        FormattersInfo.RegisterFormatter(".tab", (fm, et, args) => fm.CallFunctionAsync("csv", et, args.Add("delimiter", '\t')));
        FormattersInfo.RegisterFormatter("text/tab-separated-values",
            (fm, et, args) => fm.CallFunctionAsync("csv", et, args.Add("delimiter", '\t')));
    }
}
