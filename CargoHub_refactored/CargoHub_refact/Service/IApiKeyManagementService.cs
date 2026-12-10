public interface IApiKeyManagementService
{
    Task<CreateApiKeyResponseModel?> CreateAsync(
        CreateApiKeyRequestModel? request,
        CancellationToken cancellationToken);
}
