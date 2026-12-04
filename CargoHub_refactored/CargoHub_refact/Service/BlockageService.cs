public class BlockageService : IBlockageService
{
    public async Task CheckBlockagesAsync()
    {
        var shipments = await ShipmentAcces.GetAll();
        foreach (var shipment in shipments)
        {
            var timeSinceUpdate = DateTime.UtcNow - shipment.Updated_At;
            
        }
    }
}