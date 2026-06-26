namespace OmniShelfLink.Domain.Entities;

public class TransitManifest
{
    public int      ManifestId      { get; set; }
    public int      BatchId         { get; set; }
    public string?  VehicleNumber   { get; set; }
    public string?  DriverName      { get; set; }
    public ClusterZone ClusterZone  { get; set; }
    public int      TotalStops      { get; set; }
    public string   Status          { get; set; } = "CREATED";
    public DateTime CreatedAt       { get; set; }

    public OrderBatch?              Batch   { get; set; }
    public ICollection<DeliveryRoute> Routes { get; set; } = new List<DeliveryRoute>();
}
