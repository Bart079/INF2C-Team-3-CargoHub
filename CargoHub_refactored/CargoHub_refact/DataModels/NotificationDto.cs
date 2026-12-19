public class NotificationDto
{
    public int ID { get; set; }
    public string ItemType {get;set;} = string.Empty;
    public int Item_ID { get; set; }
    public DateTime Detected_At {get;set;}
    public int Blockage_Duration { get; set; }
    public string Item_Status {get;set;} = string.Empty;
    public bool Is_Sent { get; set; } = false;
    public bool Is_Resolved { get; set; } = false;
    public bool Is_Deleted { get; set; } = false;

    public NotificationDto() {}
    public NotificationDto(
        int id,
        string itemType,
        int item_id,
        DateTime detected_at,
        int blockage_duration,
        string item_status
        ) 
    {
        ID = id;
        ItemType = itemType;
        Item_ID = item_id;
        Detected_At = detected_at;
        Blockage_Duration = blockage_duration;
        Item_Status = item_status;
    }
}
