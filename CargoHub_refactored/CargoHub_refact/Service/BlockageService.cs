using Project.DataAccess;
using Microsoft.Extensions.Configuration;
using System.Runtime.CompilerServices;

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
        //ophalen van alleen items die blokkades hebben, dezelfde status 15min en active notificaties
        var now = DateTime.UtcNow;
        var blockageCutoff = now.AddMinutes(-MaxBlockageDurationMinutes);

        var orders = await OrderAcces.GetBlockages(_checkFromDate, blockageCutoff);
        var transfers = await TransferAcces.GetBlockages(_checkFromDate, blockageCutoff);
        var shipments = await ShipmentAcces.GetBlockages(_checkFromDate, blockageCutoff);

        //blokkades controleren SHIPMENTS
        await ProcessAllPagesAsync<ShipmentModel>(pagination => ShipmentAcces.GetBlockages(_checkFromDate, blockageCutoff, pagination),
        async shipment =>
        {
            var activeNotification = await NotificationAcces.GetActiveNotification(NotificationItemType.Shipment, shipment.ID);
            bool isTerminal = string.Equals( shipment.Shipment_Status, "delivered", StringComparison.OrdinalIgnoreCase);

            if (activeNotification != null && (activeNotification.Item_Status != shipment.Shipment_Status || isTerminal))
            {
                await NotificationAcces.Resolve(NotificationItemType.Shipment, shipment.ID);
            }

            if (isTerminal || shipment.Status_Updated_At < _checkFromDate)
            {
                return;
            }
            
            var timeSinceLastUpdate = DateTime.UtcNow - shipment.Status_Updated_At;

            if (timeSinceLastUpdate.TotalMinutes >= MaxBlockageDurationMinutes)
            {
                if (!await NotificationAcces.Exists(
                    NotificationItemType.Shipment, shipment.ID, shipment.Shipment_Status))
                {
                    var notification = new NotificationModel
                    {
                        ItemType = NotificationItemType.Shipment,
                        Item_ID = shipment.ID,
                        Detected_At = DateTime.UtcNow,
                        Blockage_Duration = (int)timeSinceLastUpdate.TotalMinutes,
                        Item_Status = shipment.Shipment_Status
                    };
                    await NotificationAcces.Create(notification);
                }
            }
        });

        //blokkades controleren ORDERS
        await ProcessAllPagesAsync<OrderModel>(pagination => OrderAcces.GetBlockages(_checkFromDate, blockageCutoff, pagination),
        async order =>
        {
            var activeNotification = await NotificationAcces.GetActiveNotification(NotificationItemType.Order, order.ID);
            bool isTerminal = string.Equals( order.Order_Status, "shipped", StringComparison.OrdinalIgnoreCase);

            if (activeNotification != null && (activeNotification.Item_Status != order.Order_Status || isTerminal))
            {
                await NotificationAcces.Resolve(NotificationItemType.Order, order.ID);
            }

            if (isTerminal || order.Status_Updated_At < _checkFromDate)
            {
                return;
            }
            
            var timeSinceLastUpdate = DateTime.UtcNow - order.Status_Updated_At;

            if (timeSinceLastUpdate.TotalMinutes >= MaxBlockageDurationMinutes)
            {
                if (!await NotificationAcces.Exists(
                    NotificationItemType.Order, order.ID, order.Order_Status))
                {
                    var notification = new NotificationModel
                    {
                        ItemType = NotificationItemType.Order,
                        Item_ID = order.ID,
                        Detected_At = DateTime.UtcNow,
                        Blockage_Duration = (int)timeSinceLastUpdate.TotalMinutes,
                        Item_Status = order.Order_Status
                    };

                    await NotificationAcces.Create(notification);
                }
            }
        });

        //blokkades controleren TRANSFERS
    await ProcessAllPagesAsync<TransferModel>(pagination => TransferAcces.GetBlockages(_checkFromDate, blockageCutoff, pagination),
        async transfer =>
        {
            var activeNotification = await NotificationAcces.GetActiveNotification(NotificationItemType.Transfer, transfer.ID);
            bool isTerminal = string.Equals( transfer.Transfer_Status, "processed", StringComparison.OrdinalIgnoreCase);

            if (activeNotification != null && (activeNotification.Item_Status != transfer.Transfer_Status || isTerminal))
            {
                await NotificationAcces.Resolve(NotificationItemType.Transfer, transfer.ID);
            }

            if (isTerminal || transfer.Status_Updated_At < _checkFromDate)
            {
                return;
            }
            
            var timeSinceLastUpdate = DateTime.UtcNow - transfer.Status_Updated_At;

            if (timeSinceLastUpdate.TotalMinutes >= MaxBlockageDurationMinutes)
            {
                if (!await NotificationAcces.Exists(
                    NotificationItemType.Transfer, transfer.ID, transfer.Transfer_Status))
                {
                    var notification = new NotificationModel
                    {
                        ItemType = NotificationItemType.Transfer,
                        Item_ID = transfer.ID,
                        Detected_At = DateTime.UtcNow,
                        Blockage_Duration = (int)timeSinceLastUpdate.TotalMinutes,
                        Item_Status = transfer.Transfer_Status
                    };

                    await NotificationAcces.Create(notification);
                }
            }
        });
    }

    private static async Task ProcessAllPagesAsync<T>(Func<PaginationQuery, Task<PaginationResponse<T>>> getPage, Func<T, Task> processItem)
    {
        const int pageSize = 100;
        int page = 1;

        while (true)
        {
            var pagination = new PaginationQuery
            {
                Page = page,
                Size = pageSize
            };

            var response = await getPage(pagination);
            foreach (var item in response.Items)
            {
                await processItem(item);
            }
            if (page >= response.TotalPages)
            {
                break;
            }
            page++;
        }
    }
}