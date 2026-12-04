public class BlockageService : IBlockageService
{
    public async Task CheckBlockagesAsync()
    {
        var shipments = await ShipmentAcces.GetAll();
    }
}