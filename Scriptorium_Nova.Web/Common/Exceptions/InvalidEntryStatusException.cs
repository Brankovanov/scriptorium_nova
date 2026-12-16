namespace Scriptorium_Nova.Web.Common.Exceptions;

public sealed class InvalidEntryStatusException : DomainException
{
    public InvalidEntryStatusException() : base("The selected entry status is not valid.")
    {
    }
}
