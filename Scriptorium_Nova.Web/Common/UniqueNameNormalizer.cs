using System.Text;

namespace Scriptorium_Nova.Web.Common;

public static class UniqueNameNormalizer
{
    public static string Normalize(string value)
    {
        return value.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }
}
