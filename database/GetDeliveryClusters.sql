CREATE OR ALTER PROCEDURE [dbo].[GetDeliveryClusters]
    @DepotLatitude  DECIMAL(9,6) = 18.5204,   -- Pune depot default (Shivajinagar)
    @DepotLongitude DECIMAL(9,6) = 73.8567,
    @StatusFilter   NVARCHAR(20) = 'PENDING'
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @DepotPoint GEOGRAPHY =
        GEOGRAPHY::Point(@DepotLatitude, @DepotLongitude, 4326);

    SELECT
        s.StoreId,
        s.StoreName,
        s.OwnerName,
        s.PhoneNumber,
        s.Address,
        s.Latitude,
        s.Longitude,
        s.ClusterZone,
        ob.BatchId,
        ob.TotalWeightKg,
        ob.TotalValueINR,
        ob.Status,
        ob.CreatedAt                                                AS OrderCreatedAt,
        ROUND(
            GEOGRAPHY::Point(s.Latitude, s.Longitude, 4326)
                .STDistance(@DepotPoint) / 1000.0,
            2
        )                                                           AS DistanceFromDepotKm,
        NTILE(4) OVER (
            ORDER BY
                GEOGRAPHY::Point(s.Latitude, s.Longitude, 4326)
                    .STDistance(@DepotPoint)
        )                                                           AS ProximityTier,
        COUNT(oli.LineItemId) OVER (PARTITION BY ob.BatchId)       AS TotalLineItems,
        SUM(ob.TotalWeightKg) OVER (PARTITION BY s.ClusterZone)    AS ClusterTotalWeightKg,
        SUM(ob.TotalValueINR) OVER (PARTITION BY s.ClusterZone)    AS ClusterTotalValueINR,
        COUNT(ob.BatchId) OVER (PARTITION BY s.ClusterZone)        AS ClusterOrderCount
    FROM Stores s
    INNER JOIN OrderBatches ob  ON ob.StoreId   = s.StoreId
    LEFT  JOIN OrderLineItems oli ON oli.BatchId = ob.BatchId
    WHERE
        ob.Status   = @StatusFilter
        AND s.IsActive = 1
    ORDER BY
        s.ClusterZone,
        DistanceFromDepotKm;
END;
GO
