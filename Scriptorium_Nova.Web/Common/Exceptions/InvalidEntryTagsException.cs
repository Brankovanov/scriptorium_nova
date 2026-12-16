namespace Scriptorium_Nova.Web.Common.Exceptions;

public sealed class InvalidEntryTagsException : DomainException
{
    public InvalidEntryTagsException(string message) : base(message)
    {
    }
}
