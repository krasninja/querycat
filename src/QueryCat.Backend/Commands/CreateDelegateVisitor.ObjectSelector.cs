using System.Collections;
using Microsoft.Extensions.Logging;
using QueryCat.Backend.Ast;
using QueryCat.Backend.Ast.Nodes;
using QueryCat.Backend.Core;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Commands;

internal partial class CreateDelegateVisitor
{
    #region Object select strategies

    internal sealed class SelectStrategyContainer(SelectStrategy[] strategies)
    {
        public bool IsEmpty => strategies.Length == 0;

        /// <summary>
        /// Push the tokens of all strategies into the context.
        /// </summary>
        /// <param name="context">Object selector context.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns><c>True</c> if the whole path has been resolved, <c>false</c> otherwise.</returns>
        public async ValueTask<bool> PushToContextAsync(ObjectSelectorContext context,
            CancellationToken cancellationToken)
        {
            // NULL in the middle of the path (like "user.Address.City" where Address is NULL) is handled
            // by the object selector: it returns null token (the result is NULL) or throws an exception.
            foreach (var strategy in strategies)
            {
                var info = await strategy.GetTokenAsync(context, cancellationToken);
                if (!info.HasValue)
                {
                    return false;
                }
                context.Push(info.Value);
            }
            return true;
        }
    }

    internal abstract class SelectStrategy
    {
        public abstract ValueTask<ObjectSelectorContext.Token?> GetTokenAsync(ObjectSelectorContext context,
            CancellationToken cancellationToken = default);
    }

    internal sealed class IdentifierPropertySelectStrategy(string propertyName) : SelectStrategy
    {
        /// <inheritdoc />
        public override ValueTask<ObjectSelectorContext.Token?> GetTokenAsync(ObjectSelectorContext context,
            CancellationToken cancellationToken = default)
        {
            return context.ExecutionThread.ObjectSelector.SelectByPropertyAsync(context, propertyName, cancellationToken);
        }
    }

    internal sealed class IdentifierIndexSelectStrategy : SelectStrategy
    {
        private readonly object?[] _objectIndexesCache;
        private readonly IFuncUnit[] _actions;

        public IdentifierIndexSelectStrategy(
            IdentifierIndexSelectorNode indexSelectorNode,
            IReadOnlyDictionary<int, IFuncUnit> nodeIdFuncMap)
        {
            _actions = indexSelectorNode.IndexExpressions.Select(n => nodeIdFuncMap[n.Id]).ToArray();
            _objectIndexesCache = new object?[_actions.Length];
        }

        /// <inheritdoc />
        public override async ValueTask<ObjectSelectorContext.Token?> GetTokenAsync(ObjectSelectorContext context,
            CancellationToken cancellationToken = default)
        {
            var thread = context.ExecutionThread;
            for (var i = 0; i < _actions.Length; i++)
            {
                var value = await _actions[i].InvokeAsync(thread, cancellationToken);
                _objectIndexesCache[i] = Converter.ConvertValue(value, typeof(object));
            }
            var info = await thread.ObjectSelector.SelectByIndexAsync(context, _objectIndexesCache, cancellationToken);
            // Indexes must be initialized, fix it.
            if (info is { Indexes: null })
            {
                info = info.Value with { Indexes = _objectIndexesCache.ToArray() };
            }
            return info;
        }
    }

    private sealed class IdentifierFilterSelectStrategy : SelectStrategy
    {
        private readonly VariantValueContainer _container;
        private readonly ObjectSelectorContext _idNodeContext;
        private readonly IFuncUnit _action;

        public IdentifierFilterSelectStrategy(
            VariantValueContainer container,
            ObjectSelectorContext idNodeContext,
            IdentifierFilterSelectorNode filterSelectorNode,
            IReadOnlyDictionary<int, IFuncUnit> nodeIdFuncMap)
        {
            _container = container;
            _idNodeContext = idNodeContext;
            _action = nodeIdFuncMap[filterSelectorNode.FilterExpressionNode.Id];
        }

        /// <inheritdoc />
        public override async ValueTask<ObjectSelectorContext.Token?> GetTokenAsync(ObjectSelectorContext context,
            CancellationToken cancellationToken = default)
        {
            // Filter on NULL object gives NULL.
            if (_idNodeContext.LastValue == null)
            {
                return null;
            }

            var listResult = await GetObjectBySelector_GetFilteredAsync(
                context.ExecutionThread,
                nodeAction: _action,
                container: _container,
                enumerable: _idNodeContext.LastValue as IEnumerable,
                cancellationToken: cancellationToken);

            return new ObjectSelectorContext.Token(listResult);
        }

        private static async ValueTask<IList<object>> GetObjectBySelector_GetFilteredAsync(
            IExecutionThread thread,
            IFuncUnit nodeAction,
            VariantValueContainer container,
            IEnumerable? enumerable,
            CancellationToken cancellationToken = default)
        {
            if (enumerable == null)
            {
                return [];
            }

            var enumerator = enumerable.GetEnumerator();
            var list = new List<object>();
            try
            {
                while (enumerator.MoveNext())
                {
                    if (enumerator.Current == null)
                    {
                        continue;
                    }

                    container.Value = VariantValue.CreateFromObject(enumerator.Current);
                    if ((await nodeAction.InvokeAsync(thread, cancellationToken)).AsBoolean)
                    {
                        list.Add(enumerator.Current);
                    }
                }
            }
            finally
            {
                (enumerator as IDisposable)?.Dispose();
            }

            return list;
        }
    }

    protected static SelectStrategyContainer GetObjectSelectStrategies(IdentifierExpressionNode idNode, IReadOnlyDictionary<int, IFuncUnit> nodeIdFuncMap)
    {
        var strategies = new SelectStrategy[idNode.SelectorNodes.Length];
        for (var i = 0; i < idNode.SelectorNodes.Length; i++)
        {
            var selector = idNode.SelectorNodes[i];
            if (selector is IdentifierPropertySelectorNode propertySelectorNode)
            {
                strategies[i] = new IdentifierPropertySelectStrategy(propertySelectorNode.PropertyName);
            }
            else if (selector is IdentifierIndexSelectorNode indexSelectorNode)
            {
                strategies[i] = new IdentifierIndexSelectStrategy(indexSelectorNode, nodeIdFuncMap);
            }
            else if (selector is IdentifierFilterSelectorNode filterSelectorNode)
            {
                if (!idNode.HasAttribute(ObjectSelectorContainerKey))
                {
                    throw new SemanticException(
                        string.Format(Resources.Errors.InvalidFilterExpression, idNode.FullName));
                }
                var container = idNode.GetRequiredAttribute<VariantValueContainer>(ObjectSelectorContainerKey);
                var idNodeContext = idNode.GetRequiredAttribute<ObjectSelectorContext>(ObjectSelectorKey);
                strategies[i] = new IdentifierFilterSelectStrategy(container, idNodeContext, filterSelectorNode, nodeIdFuncMap);
            }
            else
            {
                throw new InvalidOperationException($"Selector '{selector.GetType().Name}' is not supported.");
            }
        }
        return new SelectStrategyContainer(strategies);
    }

    #endregion

    #region FuncUnits

    private sealed class ObjectSelectFuncUnit : IFuncUnit
    {
        private readonly SelectStrategyContainer _strategies;
        private readonly ObjectSelectorContext _context;
        private readonly string _variableName;
        private readonly IExecutionScope _capturedScope;

        /// <inheritdoc />
        public DataType OutputType { get; }

        public ObjectSelectFuncUnit(
            string variableName,
            DataType outputType,
            SelectStrategyContainer strategies,
            IExecutionScope capturedScope,
            ObjectSelectorContext context)
        {
            _strategies = strategies;
            OutputType = outputType;
            _context = context;
            _variableName = variableName;
            _capturedScope = capturedScope;
        }

        /// <inheritdoc />
        public async ValueTask<VariantValue> InvokeAsync(IExecutionThread thread, CancellationToken cancellationToken = default)
        {
            if (!thread.TopScope.TryGetVariable(_variableName, out var startObject))
            {
                _capturedScope.TryGetVariable(_variableName, out startObject);
            }
            var result = await GetObjectBySelectorAsync(thread, _context, startObject, _strategies, true, cancellationToken);
            return result;
        }

        /// <inheritdoc />
        public override string ToString() => $"{nameof(ObjectSelectFuncUnit)}: {_variableName}";
    }

    private sealed class ObjectSelectSpecialFuncUnit : IFuncUnit
    {
        private readonly VariantValueContainer _container;
        private readonly SelectStrategyContainer _strategies;
        private readonly ObjectSelectorContext _context;

        /// <inheritdoc />
        public DataType OutputType => DataType.Dynamic;

        public ObjectSelectSpecialFuncUnit(
            VariantValueContainer container,
            SelectStrategyContainer strategies,
            ObjectSelectorContext context)
        {
            _container = container;
            _strategies = strategies;
            _context = context;
        }

        /// <inheritdoc />
        public ValueTask<VariantValue> InvokeAsync(IExecutionThread thread, CancellationToken cancellationToken = default)
        {
            return GetObjectBySelectorAsync(
                thread,
                _context,
                _container.Value,
                _strategies,
                true,
                cancellationToken);
        }
    }

    #endregion

    private sealed class VariantValueContainer(VariantValue value = default)
    {
        public VariantValue Value { get; set; } = value;
    }

    protected static async ValueTask<VariantValue> GetObjectBySelectorAsync(
        IExecutionThread thread,
        ObjectSelectorContext context,
        VariantValue value,
        SelectStrategyContainer selectStrategyContainer,
        bool restoreStack = false,
        CancellationToken cancellationToken = default)
    {
        var result = await TryGetObjectBySelectorAsync(thread, context, value, selectStrategyContainer,
            restoreStack, cancellationToken);
        return result.Value;
    }

    /// <summary>
    /// Select the object by path.
    /// </summary>
    /// <returns>The flag whether the whole path has been resolved and the selected value
    /// (NULL if the path is not resolved).</returns>
    protected static async ValueTask<(bool Completed, VariantValue Value)> TryGetObjectBySelectorAsync(
        IExecutionThread thread,
        ObjectSelectorContext context,
        VariantValue value,
        SelectStrategyContainer selectStrategyContainer,
        bool restoreStack = false,
        CancellationToken cancellationToken = default)
    {
        var existingThread = context.ExecutionThread;
        var startLength = context.Length;
        try
        {
            context.ExecutionThread = thread;
            return await GetObjectBySelectorInternalAsync(context, value, selectStrategyContainer,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (QueryCatException)
        {
            throw;
        }
        catch (Exception e)
        {
            var logger = Application.LoggerFactory.CreateLogger(nameof(GetObjectBySelectorAsync));
            logger.LogDebug(e, Resources.Errors.CannotSelectObject);
        }
        finally
        {
            if (restoreStack)
            {
                context.Trim(startLength);
            }
            context.ExecutionThread = existingThread;
        }

        return (false, VariantValue.Null);
    }

    private static async ValueTask<(bool Completed, VariantValue Value)> GetObjectBySelectorInternalAsync(
        ObjectSelectorContext context,
        VariantValue value,
        SelectStrategyContainer selectStrategyContainer,
        CancellationToken cancellationToken = default)
    {
        if (selectStrategyContainer.IsEmpty)
        {
            return (true, value);
        }

        // NULL start object is pushed too, so the object selector decides
        // whether to return NULL or throw an exception (like for NULL in the middle of the path).
        context.Push(new ObjectSelectorContext.Token(value.AsObjectUnsafe));
        var hasCompleted = await selectStrategyContainer.PushToContextAsync(context, cancellationToken);
        if (!hasCompleted)
        {
            return (false, VariantValue.Null);
        }

        return (true, VariantValue.CreateFromObject(context.LastValue));
    }
}
