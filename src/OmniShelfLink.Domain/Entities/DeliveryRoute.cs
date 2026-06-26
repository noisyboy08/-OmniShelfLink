namespace OmniShelfLink.Domain.Entities;

public class DeliveryRoute
{
    public int      RouteId         { get; set; }
    public int      ManifestId      { get; set; }
    public int      StoreId         { get; set; }
    public int      StopSequence    { get; set; }
    public DateTime? EstimatedETA   { get; set; }
    public DateTime? ActualDelivery { get; set; }
    public string   Status          { get; set; } = "PENDING";

    public TransitManifest? Manifest { get; set; }
    public Store?           Store    { get; set; }
}
