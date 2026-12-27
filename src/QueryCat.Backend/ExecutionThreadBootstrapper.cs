using Microsoft.Extensions.Logging;
using QueryCat.Backend.Ast;
using QueryCat.Backend.Core;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Core.Functions;
using QueryCat.Backend.Core.Plugins;
using QueryCat.Backend.Core.Plugins.Auth;
using QueryCat.Backend.Core.Types;
using QueryCat.Backend.Core.Utils;
using QueryCat.Backend.Execution;
using QueryCat.Backend.Functions;
using QueryCat.Backend.Functions.Aggregate;
using QueryCat.Backend.Functions.UriResolvers;
using QueryCat.Backend.FunctionsManager;
using QueryCat.Backend.Parser;

namespace QueryCat.Backend;

/// <summary>
/// The facade class that contains workflow to run query from string.
/// </summary>
public sealed class ExecutionThreadBootstrapper(ExecutionOptions? options = null)
{
    private readonly ILogger _logger = Application.LoggerFactory.CreateLogger(nameof(ExecutionThreadBootstrapper));

    private readonly ExecutionOptions _executionOptions = options ?? new ExecutionOptions();

    private IConfigStorage _configStorage = NullConfigStorage.Instance;

    private IFunctionsManager? _functionsManager;

    private IObjectSelector? _objectSelector;

    private bool _registerStandardLibrary;

    private int _cacheSize;
    private int _maxQueryLength;

    private readonly List<Action<IFunctionsManager>> _functionsRegistrations = new();
    private readonly List<Action<IAuthProvidersRegistry>> _authProvidersRegistrations = new();

    private Func<IExecutionThread, PluginsLoader> _pluginsLoaderFactory = _ => NullPluginsLoader.Instance;

    private Func<PluginsLoader, IPluginsManager> _pluginsManagerFactory = pluginLoader => new NullPluginsManager(pluginLoader);

    private Func<VariantValue, CancellationToken, ValueTask>? _commandsResultOutput;

    private IAuthTokenManager _authTokenManager = NullAuthTokenManager.Instance;

    private readonly List<IUriResolver> _uriResolvers = new();

    private readonly List<ICompletionSource> _completionSources = new();

    private object? _tag;

    private bool _addStandardCompletions;

    private Func<IExecutionScope?, IExecutionScope>? _executionScopeFactory;

    /// <summary>
    /// Use the custom config storage.
    /// </summary>
    /// <param name="configStorage">Instance of <see cref="IConfigStorage" />.</param>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithConfigStorage(IConfigStorage configStorage)
    {
        _configStorage = configStorage;
        return this;
    }

    /// <summary>
    /// Use the specific functions' manager.
    /// </summary>
    /// <param name="functionsManager">Functions manager.</param>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithFunctionsManager(IFunctionsManager functionsManager)
    {
        _functionsManager = functionsManager;
        return this;
    }

    /// <summary>
    /// Add standard functions.
    /// </summary>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithStandardFunctions()
    {
        _registerStandardLibrary = true;
        return this;
    }

    /// <summary>
    /// Use custom objects selector to resolve object expressions (like "user.property[ind]").
    /// </summary>
    /// <param name="objectSelector">Custom object selector.</param>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithObjectsSelector(IObjectSelector objectSelector)
    {
        _objectSelector = objectSelector;
        return this;
    }

    /// <summary>
    /// Use CURL and directory resolvers for "SELECT FROM" clause.
    /// </summary>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithStandardUriResolvers()
    {
        _uriResolvers.Add(new CurlUriResolver());
        _uriResolvers.Add(new DirectoryUriResolver());
        _uriResolvers.Add(new FileUriResolver());
        return this;
    }

    /// <summary>
    /// Add custom URI resolver.
    /// </summary>
    /// <param name="uriResolver">Instance of <see cref="IUriResolver" />.</param>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithUriResolver(IUriResolver uriResolver)
    {
        _uriResolvers.Add(uriResolver);
        return this;
    }

    /// <summary>
    /// Add functions registrations.
    /// </summary>
    /// <param name="registrations">Registration delegates.</param>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithRegistrations(params IEnumerable<Action<IFunctionsManager>> registrations)
    {
        _functionsRegistrations.AddRange(registrations);
        return this;
    }

    /// <summary>
    /// Add authentication providers registrations. They are applied to the providers registry
    /// of the authentication tokens manager (see <see cref="WithAuthTokenManager" />).
    /// </summary>
    /// <param name="registrations">Registration delegates.</param>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithRegistrations(params IEnumerable<Action<IAuthProvidersRegistry>> registrations)
    {
        _authProvidersRegistrations.AddRange(registrations);
        return this;
    }

    /// <summary>
    /// Add plugin loader.
    /// </summary>
    /// <param name="pluginsLoaderFactory">Plugin loader factory.</param>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithPluginsLoader(Func<IExecutionThread, PluginsLoader> pluginsLoaderFactory)
    {
        _pluginsLoaderFactory = pluginsLoaderFactory;
        return this;
    }

    /// <summary>
    /// Add the specific plugin manager.
    /// </summary>
    /// <param name="pluginsManagerFactory">Plugin manager factory.</param>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithPluginsManager(Func<PluginsLoader, IPluginsManager> pluginsManagerFactory)
    {
        _pluginsManagerFactory = pluginsManagerFactory;
        return this;
    }

    /// <summary>
    /// Use the authentication tokens manager for plugins.
    /// </summary>
    /// <param name="authTokenManager">Instance of <see cref="IAuthTokenManager" />.</param>
    /// <returns>The instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithAuthTokenManager(IAuthTokenManager authTokenManager)
    {
        _authTokenManager = authTokenManager;
        return this;
    }

    /// <summary>
    /// With tag (custom user information).
    /// </summary>
    /// <param name="tag">Custom user information object.</param>
    /// <returns>Instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithTag(object? tag)
    {
        _tag = tag;
        return this;
    }

    /// <summary>
    /// Use AST cache. Can be useful if the same query is executed several times. Experimental feature.
    /// </summary>
    /// <param name="cacheSize">Max cache size.</param>
    /// <param name="maxQueryLength">Max query length.</param>
    /// <returns>Instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithAstCache(int cacheSize = 21, int maxQueryLength = 150)
    {
        _cacheSize = cacheSize;
        _maxQueryLength = maxQueryLength;
        return this;
    }

    /// <summary>
    /// Use standard internal completion sources.
    /// </summary>
    /// <returns>Instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithStandardCompletionSources()
    {
        _addStandardCompletions = true;
        return this;
    }

    /// <summary>
    /// Use completion source.
    /// </summary>
    /// <param name="completionSource">Completion source instance.</param>
    /// <returns>Instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithCompletionSource(ICompletionSource completionSource)
    {
        _completionSources.Add(completionSource);
        return this;
    }

    /// <summary>
    /// Use custom scope factory.
    /// </summary>
    /// <param name="factory">Custom factory delegate.</param>
    /// <returns>Instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithExecutionScopeFactory(Func<IExecutionScope?, IExecutionScope> factory)
    {
        _executionScopeFactory = factory;
        return this;
    }

    /// <summary>
    /// The delegate to be called after every statement execution. It is called with statement result value.
    /// Can be used to render the execution result.
    /// </summary>
    /// <param name="output">Output delegate.</param>
    /// <returns>Instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public ExecutionThreadBootstrapper WithCommandResultOutput(Func<VariantValue, CancellationToken, ValueTask> output)
    {
        _commandsResultOutput = output;
        return this;
    }

    /// <summary>
    /// Create the instance of execution thread.
    /// </summary>
    /// <returns>Instance of <see cref="ExecutionThreadBootstrapper" />.</returns>
    public DefaultExecutionThread Create()
    {
#if DEBUG
        var timer = new System.Diagnostics.Stopwatch();
        timer.Start();
#endif

        // Create functions manager.
        if (_functionsManager == null)
        {
            _functionsManager = new DefaultFunctionsManager(new AstBuilder(), _uriResolvers);
        }

        // Add completions.
        if (_addStandardCompletions)
        {
            _completionSources.Add(new KeywordsCompletionSource());
            _completionSources.Add(new VariablesCompletionSource());
            _completionSources.Add(new ObjectPropertiesCompletionSource());
            _completionSources.Add(new FunctionsCompletionSource(_functionsManager));
        }

        // Create objects selector.
        if (_objectSelector == null)
        {
            _objectSelector = new DefaultObjectSelector();
        }

        // Create thread.
        IAstBuilder astBuilder = new AstBuilder();
        if (_cacheSize > 0)
        {
            astBuilder = new AstBuilderCacheDecorator(
                astBuilder,
                new SimpleLruDictionary<string, IAstNode>(_cacheSize),
                _maxQueryLength > 0 ? _maxQueryLength : AstBuilderCacheDecorator.DefaultMaxQueryLengthForCache
            );
        }
        // Keep only one combined completion source.
        var completionSource = _completionSources.Count == 1 && _completionSources[0] is CombineCompletionSource
            ? _completionSources[0]
            : new CombineCompletionSource(_completionSources, _executionOptions.CompletionsCount);
        var thread = new DefaultExecutionThread(
            options: _executionOptions,
            functionsManager: _functionsManager,
            objectSelector: _objectSelector,
            configStorage: _configStorage,
            astBuilder: astBuilder,
            completionSource: completionSource,
            executionScopeFactory: _executionScopeFactory
        );
        thread.Tag = _tag;
        thread.AuthTokensManager = _authTokenManager;

        if (_commandsResultOutput != null)
        {
            thread.CommandResultOutput = _commandsResultOutput;
        }

        // Register functions.
        if (_registerStandardLibrary)
        {
            StringFunctions.RegisterFunctions(_functionsManager);
            MathFunctions.RegisterFunctions(_functionsManager);
            DateTimeFunctions.RegisterFunctions(_functionsManager);
            IOFunctions.RegisterFunctions(_functionsManager);
            AggregatesRegistration.RegisterFunctions(_functionsManager);
            Formatters.Registration.Register(_functionsManager);
            Inputs.Registration.RegisterFunctions(_functionsManager);
            CryptoFunctions.RegisterFunctions(_functionsManager);
            MiscFunctions.RegisterFunctions(_functionsManager);
            InfoFunctions.RegisterFunctions(_functionsManager);
            ArrayFunctions.RegisterFunctions(_functionsManager);
            BlobFunctions.RegisterFunctions(_functionsManager);
        }
        foreach (var registration in _functionsRegistrations)
        {
            registration.Invoke(_functionsManager);
        }
        foreach (var registration in _authProvidersRegistrations)
        {
            registration.Invoke(_authTokenManager.Providers);
        }

        // Load plugins.
        var pluginLoader = _pluginsLoaderFactory.Invoke(thread);
        thread.PluginsManager = _pluginsManagerFactory.Invoke(pluginLoader);

#if DEBUG
        timer.Stop();
        _logger.LogTrace("Bootstrap time: {Time}.", timer.Elapsed);
#endif

        return thread;
    }
}
