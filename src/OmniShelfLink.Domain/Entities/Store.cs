namespace OmniShelfLink.Domain.Entities;

public class Store
{
    public int          StoreId         { get; set; }
    public string       StoreName       { get; set; } = string.Empty;
    public string       OwnerName       { get; set; } = string.Empty;
    public string       PhoneNumber     { get; set; } = string.Empty;
    public string       Address         { get; set; } = string.Empty;
    public decimal      Latitude        { get; set; }
    public decimal      Longitude       { get; set; }
    public ClusterZone  ClusterZone     { get; set; }
    public bool         IsActive        { get; set; } = true;
    public DateTime     CreatedAt       { get; set; }

    public ICollection<OrderBatch> OrderBatches { get; set; } = new List<OrderBatch>();
}
