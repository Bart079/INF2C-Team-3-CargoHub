public class NotificationModel
{
    public int ID { get; set; }
    public NotificationItemType ItemType {get;set;}
    public int Item_ID { get; set; }
    public DateTime Detected_At {get;set;}
    public int Blockage_Duration { get; set; }
    public string Item_Status {get;set;} = string.Empty;
    public bool Is_Sent { get; set; } = false;
    public bool Is_Resolved { get; set; } = false;
    public bool Is_Deleted { get; set; } = false;

    public NotificationModel() {}
    public NotificationModel(
        int id,
        NotificationItemType itemType,
        int itemid,
        DateTime detectedAt,
        int blockageDuration,
        string itemstatus
        ) 
    {
        ID = id;
        ItemType = itemType;
        Item_ID = itemid;
        Detected_At = detectedAt;
        Blockage_Duration = blockageDuration;
        Item_Status = itemstatus;
    }
}
