namespace Scriptorium_Nova.Web.Common.Exceptions;

public sealed class EntryConcurrencyException : DomainException
{
    public EntryConcurrencyException() : base("This entry changed after you opened it. Reload the page and reapply your changes.")
    {
    }
}
