namespace Scriptorium_Nova.Web.Common;

public sealed record ServiceResult(bool Succeeded, string? Error = null)
{
	public static ServiceResult Success() => new(true);

	public static ServiceResult Failure(string error) => new(false, error);
}