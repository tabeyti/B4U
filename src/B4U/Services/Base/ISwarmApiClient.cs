using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace B4U.Services.Base;

public interface ISwarmApiClient
{
    Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string requestPath,
        string serverUrl,
        string swarmApiVersion,
        string apiBaseUrl,
        AuthenticationHeaderValue? authorizationHeader,
        HttpContent? content = null);
}
