public interface IApiKeyManagementService
{
    Task<CreateApiKeyResponseModel> CreateAsync(
        CreateApiKeyRequestModel? request);

    Task<CreateApiKeyPermissionResponseModel> AddPermissionAsync(
        int id,
        AddApiKeyPermissionRequestModel? request);

    Task<bool> DeleteAsync(int id);
}
