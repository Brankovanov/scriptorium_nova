namespace Scriptorium_Nova.Web.Common.Exceptions;

public sealed class InvalidEntryEditException : DomainException
{
    public InvalidEntryEditException(string message) : base(message)
    {
    }
}
