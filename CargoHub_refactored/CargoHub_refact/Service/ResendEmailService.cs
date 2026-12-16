using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using Project.Logic.Configuration;
using Project.Logic.Interfaces;


namespace Project.Logic.Services;

public class ResendEmailService : IEmailService
{
    private readonly HttpClient _httpClient;
    private readonly ResendOptions _resendOptions;

    public ResendEmailService(HttpClient httpClient, IOptions<ResendOptions> resendOptions)
    {
        _httpClient = httpClient;
        _resendOptions = resendOptions.Value;
    }

    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string body)
    {
        var request = new
        {
            from = _resendOptions.FromEmail,
            to = new[] { recipient},
            subject,
            text = body
        };
        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.resend.com/emails");
        
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _resendOptions.ApiKey);

        httpRequest.Content = JsonContent.Create(request);

        using var response = await _httpClient.SendAsync(httpRequest);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();

            throw new HttpRequestException($"Resend mail failed: {response.StatusCode}. {error}");
        }
    }
}