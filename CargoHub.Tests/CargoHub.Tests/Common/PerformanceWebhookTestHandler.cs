// Vervangt Discord zodat de tests geen echte webhook nodig hebben.
internal sealed class PerformanceWebhookTestHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _send;

    public PerformanceWebhookTestHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
    {
        _send = send;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return _send(request, cancellationToken);
    }
}

internal sealed class PerformanceWebhookTestClientFactory : IHttpClientFactory
{
    private readonly HttpMessageHandler _handler;

    public PerformanceWebhookTestClientFactory(HttpMessageHandler handler)
    {
        _handler = handler;
    }

    public HttpClient CreateClient(string name)
    {
        return new HttpClient(_handler, disposeHandler: false);
    }
}
