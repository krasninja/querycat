using QueryCat.Backend.Ast;
using QueryCat.Backend.Ast.Nodes;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Commands.Declare;

internal sealed class SetIdentifierDelegateVisitor : CreateDelegateVisitor
{
    private readonly IFuncUnit _funcUnit;

    public SetIdentifierDelegateVisitor(
        IExecutionThread<ExecutionOptions> thread,
        ResolveTypesVisitor resolveTypesVisitor,
        IFuncUnit funcUnit)
        : base(thread, resolveTypesVisitor)
    {
        _funcUnit = funcUnit;
    }

    /// <inheritdoc />
    public override ValueTask<IFuncUnit> RunAndReturnAsync(IAstNode node, CancellationToken cancellationToken)
    {
        if (node is not IdentifierExpressionNode)
        {
            throw new InvalidOperationException($"Node's type must be '{nameof(IdentifierExpressionNode)}'.");
        }
        return base.RunAndReturnAsync(node, cancellationToken);
    }

    /// <inheritdoc />
    public override async ValueTask VisitAsync(IdentifierExpressionNode node, CancellationToken cancellationToken)
    {
        await ResolveTypesVisitor.VisitAsync(node, cancellationToken);

        if (ExecutionThread.ContainsVariable(node.Name))
        {
            var strategies = GetObjectSelectStrategies(node, NodeIdFuncMap);
            async ValueTask<VariantValue> Func(IExecutionThread thread, CancellationToken ct)
            {
                var newValue = await SetValueAsync(thread, node, strategies, ct);
                return newValue;
            }
            NodeIdFuncMap[node.Id] = new FuncUnitDelegate(Func, node.Type);
            return;
        }

        throw new CannotFindIdentifierException(node.Name);
    }

    private async ValueTask<VariantValue> SetValueAsync(
        IExecutionThread thread,
        IdentifierExpressionNode node,
        SelectStrategyContainer selectStrategyContainer,
        CancellationToken cancellationToken)
    {
        var startObject = thread.GetVariable(node.Name);
        var newValue = await _funcUnit.InvokeAsync(thread, cancellationToken);
        var context = new ObjectSelectorContext();

        // This is expression object.
        context.ExecutionThread = thread;
        // Fills the context.
        await GetObjectBySelectorAsync(thread, context, startObject, selectStrategyContainer, false, cancellationToken);
        var set = false;
        // The whole path must be resolved (start object + token per selector). Otherwise, (NULL in the middle,
        // item not found) we would set the value of the intermediate object.
        if (node.HasSelectors && context.Length == node.SelectorNodes.Length + 1)
        {
            set = await thread.ObjectSelector.SetValueAsync(context,
                Converter.ConvertValue(newValue, typeof(object)), cancellationToken);
        }
        // Not an expression - variable.
        if (!set && !node.HasSelectors)
        {
            set = thread.TopScope.TrySetVariable(node.Name, newValue);
        }

        if (!set)
        {
            throw new CannotSetValueException(node.FullName);
        }

        return newValue;
    }
}
