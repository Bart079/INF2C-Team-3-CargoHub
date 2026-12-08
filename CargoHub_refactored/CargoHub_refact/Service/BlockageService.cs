using Project.DataAccess;
using Microsoft.Extensions.Configuration;

public class BlockageService : IBlockageService
{
    private const int MaxBlockageDurationMinutes = 15;
    private readonly DateTime _checkFromDate;

    public BlockageService(IConfiguration configuration)
    {
        _checkFromDate = DateTime.Parse(
            configuration["Blockage:CheckFromDate"]!
        );
    }
    public async Task CheckBlockagesAsync()
    {
        //ophalen
        var orders = await OrderAcces.GetAllWithoutPaginationQuery();
        var transfers = await TransferAcces.GetAllWithoutPaginationQuery();
        var shipments = await ShipmentAcces.GetAllWithoutPaginationQuery();

        //blokkades controleren SHIPMENTS
        foreach (var shipment in shipments)
        {
            if (shipment.Status_Updated_At < _checkFromDate)
            {
                continue;
            }
            var activeNotification = await NotificationAcces.GetActiveNotification(NotificationItemType.Shipment, shipment.ID);
            if (activeNotification != null &&
                activeNotification.Item_Status != shipment.Shipment_Status)
            {
                await NotificationAcces.Resolve(
                    NotificationItemType.Shipment, shipment.ID);
            }
            var TimeSinceLastUpdate = DateTime.UtcNow - shipment.Status_Updated_At;
            if (TimeSinceLastUpdate.TotalMinutes >= MaxBlockageDurationMinutes)
            {
                //check of er al een notificatie is gemaakt
                if (!await NotificationAcces.Exists(NotificationItemType.Shipment, shipment.ID, shipment.Shipment_Status))
                {
                    var notification = new NotificationModel
                    {
                        ItemType = NotificationItemType.Shipment,
                        Item_ID = shipment.ID,
                        Detected_At = DateTime.UtcNow,
                        Blockage_Duration = (int)TimeSinceLastUpdate.TotalMinutes,
                        Item_Status = shipment.Shipment_Status
                    };  //notifications maken
                    await NotificationAcces.Create(notification);
                }
            }
        }
        //blokkades controleren ORDERS
        foreach (var order in orders)
        {
            if (order.Status_Updated_At < _checkFromDate)
            {
                continue;
            }
            var activeNotification = await NotificationAcces.GetActiveNotification(NotificationItemType.Order, order.ID);
            if (activeNotification != null &&
                activeNotification.Item_Status != order.Order_Status)
            {
                await NotificationAcces.Resolve(
                    NotificationItemType.Order, order.ID);
            }
            var TimeSinceLastUpdate = DateTime.UtcNow - order.Status_Updated_At;
            if (TimeSinceLastUpdate.TotalMinutes >= MaxBlockageDurationMinutes)
            {
                //check of er al een notificatie is gemaakt
                if (!await NotificationAcces.Exists(NotificationItemType.Order, order.ID, order.Order_Status))
                {
                    var notification = new NotificationModel
                    {
                        ItemType = NotificationItemType.Order,
                        Item_ID = order.ID,
                        Detected_At = DateTime.UtcNow,
                        Blockage_Duration = (int)TimeSinceLastUpdate.TotalMinutes,
                        Item_Status = order.Order_Status
                    };  //notifications maken
                    await NotificationAcces.Create(notification);
                }
            }
        }

        //blokkades controleren TRANSFERS
        foreach (var transfer in transfers)
        {
            if (transfer.Status_Updated_At < _checkFromDate)
            {
                continue;
            }

            var activeNotification = await NotificationAcces.GetActiveNotification(NotificationItemType.Transfer, transfer.ID);
            if (activeNotification != null && activeNotification.Item_Status != transfer.Transfer_Status)
            {
                await NotificationAcces.Resolve(
                    NotificationItemType.Transfer, transfer.ID);
            }

            var TimeSinceLastUpdate = DateTime.UtcNow - transfer.Status_Updated_At;
            if (TimeSinceLastUpdate.TotalMinutes >= MaxBlockageDurationMinutes)
            {
                //check of er al een notificatie is gemaakt
                if (!await NotificationAcces.Exists(NotificationItemType.Transfer, transfer.ID, transfer.Transfer_Status))
                {
                    var notification = new NotificationModel
                    {
                        ItemType = NotificationItemType.Transfer,
                        Item_ID = transfer.ID,
                        Detected_At = DateTime.UtcNow,
                        Blockage_Duration = (int)TimeSinceLastUpdate.TotalMinutes,
                        Item_Status = transfer.Transfer_Status
                    };  //notifications maken
                    await NotificationAcces.Create(notification);
                }
            }
        }
    }
}