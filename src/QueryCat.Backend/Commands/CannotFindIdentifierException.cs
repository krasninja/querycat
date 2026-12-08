using QueryCat.Backend.Core;

namespace QueryCat.Backend.Commands;

/// <summary>
/// The exception occurs when application cannot find
/// identifier within current scope.
/// </summary>
public class CannotFindIdentifierException : SemanticException
{
    /// <summary>
    /// Indetifier name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="name">The name of the identifier.</param>
    public CannotFindIdentifierException(string name)
        : base($"Column or variable '{name}' does not exist.")
    {
        Name = name;
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="name">The name of the identifier.</param>
    /// <param name="message">The error message.</param>
    protected CannotFindIdentifierException(string name, string message)
        : base(message)
    {
        Name = name;
    }
}
