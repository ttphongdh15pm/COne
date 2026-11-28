using System.Net;

namespace COne.Web.Api;

/// <summary>Outcome of an Api call that can fail for business reasons (403, 404, 409...).</summary>
public sealed record ApiResult<T>(HttpStatusCode Status, T? Value)
    where T : class
{
    public bool IsSuccess => Value is not null && (int)Status is >= 200 and < 300;
}
