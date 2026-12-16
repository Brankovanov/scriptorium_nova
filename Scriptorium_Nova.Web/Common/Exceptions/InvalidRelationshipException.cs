namespace Scriptorium_Nova.Web.Common.Exceptions;

public sealed class InvalidRelationshipException : DomainException
{
    public InvalidRelationshipException(string message) : base(message)
    {
    }
}
