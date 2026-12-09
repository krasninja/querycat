namespace QueryCat.Backend.Commands;

/// <summary>
/// The exception occurs when the object selector cannot resolve the property or index
/// because the object in the middle of the path is NULL.
/// </summary>
public class CannotResolveNullObjectException : CannotFindIdentifierException
{
    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="name">The property name or indexes (in format "[index1, index2]") that cannot be resolved.</param>
    public CannotResolveNullObjectException(string name)
        : base(name, string.Format(Resources.Errors.CannotResolveNullObject, name))
    {
    }
}
