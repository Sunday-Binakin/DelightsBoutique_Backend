using DelightsBoutique.Application.Abstractions;
using Microsoft.Extensions.Configuration;

namespace DelightsBoutique.Infrastructure.Notifications;

public class ConfigSiteUrlProvider(IConfiguration config) : ISiteUrlProvider
{
    public string? BaseUrl
    {
        get
        {
            var url = config["Site:Url"];
            return string.IsNullOrWhiteSpace(url) ? null : url.TrimEnd('/');
        }
    }
}
