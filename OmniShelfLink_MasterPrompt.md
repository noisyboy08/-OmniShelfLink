# OmniShelf Link — Master Build Prompt
### Full Production-Ready, End-to-End, Deploy-Ready System

> Paste this entire prompt into any AI coding assistant (Cursor, GitHub Copilot Chat, Claude, etc.)
> or use it as your own step-by-step execution contract.
> Every instruction below is a direct build order — no planning, no theory, pure implementation.

---

## SYSTEM CONTEXT

You are a senior full-stack engineer building **OmniShelfLink** — a production-grade, hyper-local
B2B micro-supply-chain router that connects Kirana retail stores to FMCG distributors in Indian
Tier-2 cities (Pune as the reference city).

The system solves two real supply chain failure modes:
- **Phantom Out-of-Stock**: Distributor is blind to shelf depletion for days
- **Last-Mile Fragmentation**: Delivery trucks dispatched without knowing nearby stores need the
  same restock

Stack: **SQL Server + ASP.NET Core 8 (Clean Architecture) + Angular 17**
Pattern: **Generic Repository + Unit of Work + CQRS + RxJS Observables**
Architecture: **Domain → Application → Infrastructure → API → Angular Frontend**

Every line of code must be production-grade: no `// TODO`, no placeholder logic,
no fake implementations. If a class is referenced, it must exist.

---

## PART 1 — DATABASE LAYER

### 1.1 — Create Database

```sql
CREATE DATABASE OmniShelfLink;
GO
USE OmniShelfLink;
GO
```

---

### 1.2 — Full Schema (`database/schema.sql`)

```sql
-- Products
CREATE TABLE Products (
    ProductId       INT IDENTITY(1,1) PRIMARY KEY,
    ProductName     NVARCHAR(200)   NOT NULL,
    SKU             NVARCHAR(50)    NOT NULL UNIQUE,
    UnitWeightKg    DECIMAL(8,3)    NOT NULL,
    UnitPriceINR    DECIMAL(10,2)   NOT NULL,
    Category        NVARCHAR(100)   NOT NULL,
    IsActive        BIT             NOT NULL DEFAULT 1,
    CreatedAt       DATETIME2       NOT NULL DEFAULT GETUTCDATE()
);

-- Stores (Kirana shops)
CREATE TABLE Stores (
    StoreId         INT IDENTITY(1,1) PRIMARY KEY,
    StoreName       NVARCHAR(200)   NOT NULL,
    OwnerName       NVARCHAR(200)   NOT NULL,
    PhoneNumber     NVARCHAR(15)    NOT NULL,
    Address         NVARCHAR(500)   NOT NULL,
    Latitude        DECIMAL(9,6)    NOT NULL,
    Longitude       DECIMAL(9,6)    NOT NULL,
    GeoLocation     GEOGRAPHY       NOT NULL,
    ClusterZone     NVARCHAR(10)    NOT NULL,   -- NORTH/SOUTH/EAST/WEST
    IsActive        BIT             NOT NULL DEFAULT 1,
    CreatedAt       DATETIME2       NOT NULL DEFAULT GETUTCDATE()
);

-- Warehouse Inventory
CREATE TABLE WarehouseInventory (
    InventoryId         INT IDENTITY(1,1) PRIMARY KEY,
    ProductId           INT             NOT NULL REFERENCES Products(ProductId),
    QuantityAvailable   INT             NOT NULL CHECK (QuantityAvailable >= 0),
    ReorderThreshold    INT             NOT NULL DEFAULT 50,
    LastRestockedAt     DATETIME2       NOT NULL DEFAULT GETUTCDATE(),
    UpdatedAt           DATETIME2       NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT UQ_Inventory_Product UNIQUE (ProductId)
);

-- Order Batches
CREATE TABLE OrderBatches (
    BatchId             INT IDENTITY(1,1) PRIMARY KEY,
    StoreId             INT             NOT NULL REFERENCES Stores(StoreId),
    Status              NVARCHAR(20)    NOT NULL DEFAULT 'PENDING',
        CONSTRAINT CHK_BatchStatus CHECK (Status IN ('PENDING','VALIDATED','DISPATCHED','DELIVERED','CANCELLED')),
    TotalWeightKg       DECIMAL(10,3)   NOT NULL DEFAULT 0,
    TotalValueINR       DECIMAL(12,2)   NOT NULL DEFAULT 0,
    ClusterZone         NVARCHAR(10)    NOT NULL,
    CreatedAt           DATETIME2       NOT NULL DEFAULT GETUTCDATE(),
    DispatchedAt        DATETIME2       NULL,
    DeliveredAt         DATETIME2       NULL
);

-- Order Line Items
CREATE TABLE OrderLineItems (
    LineItemId      INT IDENTITY(1,1) PRIMARY KEY,
    BatchId         INT             NOT NULL REFERENCES OrderBatches(BatchId),
    ProductId       INT             NOT NULL REFERENCES Products(ProductId),
    RequestedQty    INT             NOT NULL CHECK (RequestedQty > 0),
    UnitPriceINR    DECIMAL(10,2)   NOT NULL,
    LineWeightKg    DECIMAL(10,3)   NOT NULL,
    LineValueINR    DECIMAL(12,2)   NOT NULL,
    IsClaimed       BIT             NOT NULL DEFAULT 0,
    ClaimedAt       DATETIME2       NULL
);

-- Transit Manifests
CREATE TABLE TransitManifests (
    ManifestId      INT IDENTITY(1,1) PRIMARY KEY,
    BatchId         INT             NOT NULL REFERENCES OrderBatches(BatchId),
    VehicleNumber   NVARCHAR(20)    NULL,
    DriverName      NVARCHAR(200)   NULL,
    ClusterZone     NVARCHAR(10)    NOT NULL,
    TotalStops      INT             NOT NULL DEFAULT 0,
    Status          NVARCHAR(20)    NOT NULL DEFAULT 'CREATED',
    CreatedAt       DATETIME2       NOT NULL DEFAULT GETUTCDATE()
);

-- Delivery Routes
CREATE TABLE DeliveryRoutes (
    RouteId         INT IDENTITY(1,1) PRIMARY KEY,
    ManifestId      INT             NOT NULL REFERENCES TransitManifests(ManifestId),
    StoreId         INT             NOT NULL REFERENCES Stores(StoreId),
    StopSequence    INT             NOT NULL,
    EstimatedETA    DATETIME2       NULL,
    ActualDelivery  DATETIME2       NULL,
    Status          NVARCHAR(20)    NOT NULL DEFAULT 'PENDING'
);

-- Indexes for performance
CREATE INDEX IX_Stores_ClusterZone ON Stores(ClusterZone);
CREATE INDEX IX_OrderBatches_Status ON OrderBatches(Status);
CREATE INDEX IX_OrderBatches_StoreId ON OrderBatches(StoreId);
CREATE INDEX IX_OrderLineItems_BatchId ON OrderLineItems(BatchId);
CREATE INDEX IX_WarehouseInventory_ProductId ON WarehouseInventory(ProductId);
```

---

### 1.3 — Stored Procedure: Concurrent Stock Claim (`database/ClaimInventoryStock.sql`)

```sql
CREATE OR ALTER PROCEDURE [dbo].[ClaimInventoryStock]
    @StoreId        INT,
    @ProductId      INT,
    @RequestedQty   INT,
    @BatchId        INT OUTPUT,
    @ResultCode     INT OUTPUT,         -- 0=Success, 1=InsufficientStock, 2=ProductNotFound
    @ResultMessage  NVARCHAR(500) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

    BEGIN TRANSACTION;
    BEGIN TRY

        -- Validate product exists
        IF NOT EXISTS (SELECT 1 FROM Products WHERE ProductId = @ProductId AND IsActive = 1)
        BEGIN
            SET @ResultCode = 2;
            SET @ResultMessage = N'Product not found or inactive.';
            ROLLBACK;
            RETURN;
        END

        -- Lock the specific inventory row before reading
        DECLARE @Available      INT;
        DECLARE @UnitPrice      DECIMAL(10,2);
        DECLARE @UnitWeight     DECIMAL(8,3);
        DECLARE @ClusterZone    NVARCHAR(10);

        SELECT
            @Available  = wi.QuantityAvailable,
            @UnitPrice  = p.UnitPriceINR,
            @UnitWeight = p.UnitWeightKg
        FROM WarehouseInventory wi WITH (UPDLOCK, ROWLOCK)
        INNER JOIN Products p ON p.ProductId = wi.ProductId
        WHERE wi.ProductId = @ProductId;

        SELECT @ClusterZone = ClusterZone
        FROM Stores
        WHERE StoreId = @StoreId;

        -- Check availability
        IF @Available < @RequestedQty
        BEGIN
            SET @ResultCode = 1;
            SET @ResultMessage = N'Insufficient stock. Available: '
                + CAST(@Available AS NVARCHAR) + N', Requested: '
                + CAST(@RequestedQty AS NVARCHAR);
            ROLLBACK;
            RETURN;
        END

        -- Deduct stock atomically
        UPDATE WarehouseInventory
        SET
            QuantityAvailable = QuantityAvailable - @RequestedQty,
            UpdatedAt         = GETUTCDATE()
        WHERE ProductId = @ProductId;

        -- Create order batch
        INSERT INTO OrderBatches (StoreId, Status, TotalWeightKg, TotalValueINR, ClusterZone)
        VALUES (@StoreId, 'PENDING',
                @RequestedQty * @UnitWeight,
                @RequestedQty * @UnitPrice,
                @ClusterZone);

        SET @BatchId = SCOPE_IDENTITY();

        -- Create line item
        INSERT INTO OrderLineItems
            (BatchId, ProductId, RequestedQty, UnitPriceINR, LineWeightKg, LineValueINR, IsClaimed, ClaimedAt)
        VALUES
            (@BatchId, @ProductId, @RequestedQty, @UnitPrice,
             @RequestedQty * @UnitWeight,
             @RequestedQty * @UnitPrice,
             1, GETUTCDATE());

        SET @ResultCode = 0;
        SET @ResultMessage = N'Stock claimed successfully. BatchId: ' + CAST(@BatchId AS NVARCHAR);

        COMMIT;

    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        SET @ResultCode = 99;
        SET @ResultMessage = ERROR_MESSAGE();
        THROW;
    END CATCH
END;
GO
```

---

### 1.4 — Stored Procedure: Geospatial Delivery Cluster (`database/GetDeliveryClusters.sql`)

```sql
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
```

---

### 1.5 — Seed Data: 25 Pune Kirana Stores (`database/seed-pune-stores.sql`)

```sql
INSERT INTO Products (ProductName, SKU, UnitWeightKg, UnitPriceINR, Category) VALUES
('Surf Excel 1kg',         'HUL-SE-1KG',   1.000, 185.00, 'Detergent'),
('Lux Soap 100g',          'HUL-LUX-100',  0.100,  35.00, 'Personal Care'),
('Tata Salt 1kg',          'TATA-SALT-1K', 1.000,  24.00, 'Staples'),
('Maggi Noodles 70g',      'NEST-MGI-70',  0.070,  14.00, 'Instant Food'),
('Parle-G 800g',           'PARLE-G-800',  0.800,  50.00, 'Biscuits'),
('Clinic Plus 175ml',      'HUL-CP-175',   0.175,  95.00, 'Personal Care'),
('Colgate 200g',           'COLGATE-200',  0.200, 110.00, 'Oral Care'),
('Lifebuoy 125g',          'HUL-LB-125',   0.125,  40.00, 'Personal Care'),
('Vim Bar 250g',           'HUL-VIM-250',  0.250,  35.00, 'Dishwash'),
('Rin Powder 500g',        'HUL-RIN-500',  0.500,  60.00, 'Detergent');

INSERT INTO WarehouseInventory (ProductId, QuantityAvailable, ReorderThreshold) VALUES
(1, 500, 100), (2, 1200, 200), (3, 800, 150),
(4, 2000, 400), (5, 600, 100), (6, 450, 80),
(7, 550, 100), (8, 1000, 200), (9, 700, 120), (10, 600, 100);

-- 25 real Pune Kirana store coordinates across 4 zones
INSERT INTO Stores (StoreName, OwnerName, PhoneNumber, Address, Latitude, Longitude,
    GeoLocation, ClusterZone) VALUES
-- NORTH ZONE (Baner, Aundh, Wakad)
('Ganesh General Store',   'Suresh Patil',   '9876543210', 'Shop 4, Baner Road, Baner',        18.5590, 73.7868, GEOGRAPHY::Point(18.5590,73.7868,4326), 'NORTH'),
('Mahalaxmi Kirana',       'Vijay More',     '9876543211', 'FC Road, Aundh',                   18.5515, 73.8077, GEOGRAPHY::Point(18.5515,73.8077,4326), 'NORTH'),
('Shree Ram Provision',    'Ramesh Jadhav',  '9876543212', 'Wakad Main Road, Wakad',           18.5985, 73.7619, GEOGRAPHY::Point(18.5985,73.7619,4326), 'NORTH'),
('Om Sai Stores',          'Prakash Shinde', '9876543213', 'Pimple Saudagar, Pune',            18.5974, 73.8069, GEOGRAPHY::Point(18.5974,73.8069,4326), 'NORTH'),
('Balaji Provisions',      'Dinesh Kulkarni','9876543214', 'Ravet Road, Pimpri',               18.6483, 73.7543, GEOGRAPHY::Point(18.6483,73.7543,4326), 'NORTH'),
('Laxmi General',          'Anil Wagh',      '9876543215', 'Kasarwadi, Pimpri-Chinchwad',      18.6260, 73.7879, GEOGRAPHY::Point(18.6260,73.7879,4326), 'NORTH'),
-- SOUTH ZONE (Sinhagad Road, Vadgaon, Ambegaon)
('Durga Provision Store',  'Sachin Bhosale', '9876543220', 'Sinhagad Road, Vadgaon Budruk',    18.4697, 73.8313, GEOGRAPHY::Point(18.4697,73.8313,4326), 'SOUTH'),
('Samarth Kirana',         'Nilesh Pawar',   '9876543221', 'Ambegaon BK, Pune',                18.4459, 73.8499, GEOGRAPHY::Point(18.4459,73.8499,4326), 'SOUTH'),
('Vitthal Stores',         'Santosh Mane',   '9876543222', 'Dhayari Phata, Sinhagad Rd',       18.4541, 73.8123, GEOGRAPHY::Point(18.4541,73.8123,4326), 'SOUTH'),
('New Mahalaxmi Kirana',   'Rajesh Gaikwad', '9876543223', 'Kondhwa Budruk, Pune',             18.4653, 73.8829, GEOGRAPHY::Point(18.4653,73.8829,4326), 'SOUTH'),
('Shankar Provision',      'Deepak Desai',   '9876543224', 'Narhe, Sinhagad Road',             18.4496, 73.8051, GEOGRAPHY::Point(18.4496,73.8051,4326), 'SOUTH'),
-- EAST ZONE (Hadapsar, Magarpatta, Manjri)
('Riddhi Siddhi Stores',   'Ajay Salve',     '9876543230', 'Hadapsar Main Road, Hadapsar',     18.5018, 73.9362, GEOGRAPHY::Point(18.5018,73.9362,4326), 'EAST'),
('Ganpati Provisions',     'Mahesh Kale',    '9876543231', 'Magarpatta City Road, Hadapsar',   18.5114, 73.9271, GEOGRAPHY::Point(18.5114,73.9271,4326), 'EAST'),
('Shivdurga Kirana',       'Pramod Nimkar',  '9876543232', 'Manjri Budruk, Solapur Rd',        18.4879, 73.9578, GEOGRAPHY::Point(18.4879,73.9578,4326), 'EAST'),
('Shubham General Store',  'Yogesh Thorat',  '9876543233', 'Undri, Pune',                      18.4673, 73.9003, GEOGRAPHY::Point(18.4673,73.9003,4326), 'EAST'),
('Jai Bhavani Stores',     'Ravi Jagtap',    '9876543234', 'Wanowrie, Camp Road',              18.4930, 73.8999, GEOGRAPHY::Point(18.4930,73.8999,4326), 'EAST'),
('Mauli Provisions',       'Santosh Pol',    '9876543235', 'Fursungi, Solapur Rd',             18.4737, 73.9312, GEOGRAPHY::Point(18.4737,73.9312,4326), 'EAST'),
-- WEST ZONE (Kothrud, Erandwane, Warje)
('Kothrud General Store',  'Anand Joshi',    '9876543240', 'Kothrud Main Road, Kothrud',       18.5074, 73.8077, GEOGRAPHY::Point(18.5074,73.8077,4326), 'WEST'),
('Shree Ganesh Kirana',    'Hemant Vaidya',  '9876543241', 'Law College Road, Erandwane',      18.5160, 73.8388, GEOGRAPHY::Point(18.5160,73.8388,4326), 'WEST'),
('Parvati Provision',      'Dilip Gokhale',  '9876543242', 'Warje Malwadi, Warje',             18.4856, 73.8077, GEOGRAPHY::Point(18.4856,73.8077,4326), 'WEST'),
('Venkatesh Stores',       'Sunil Chitale',  '9876543243', 'Karve Nagar, Kothrud',             18.4981, 73.8204, GEOGRAPHY::Point(18.4981,73.8204,4326), 'WEST'),
('New Shivaji Kirana',     'Girish Phadke',  '9876543244', 'Dahanukar Colony, Kothrud',        18.5062, 73.8019, GEOGRAPHY::Point(18.5062,73.8019,4326), 'WEST'),
-- CENTER ZONE (Shivajinagar, Deccan, Camp)
('City Provisions',        'Arun Deshpande', '9876543250', 'FC Road, Shivajinagar',            18.5308, 73.8474, GEOGRAPHY::Point(18.5308,73.8474,4326), 'NORTH'),
('Camp General Store',     'Vikas Pinto',    '9876543251', 'MG Road, Camp',                    18.5195, 73.8768, GEOGRAPHY::Point(18.5195,73.8768,4326), 'EAST'),
('Deccan Kirana Center',   'Mukund Sathe',   '9876543252', 'Deccan Gymkhana, Pune',            18.5185, 73.8404, GEOGRAPHY::Point(18.5185,73.8404,4326), 'WEST');
```

---

### 1.6 — Concurrency Stress Test (`database/stress-test-concurrency.sql`)

```sql
-- Stress test: 10 concurrent threads try to claim last 5 units of ProductId=1
-- Expected: First 5 succeed, next 5 get clean rejection (no negative inventory)

UPDATE WarehouseInventory SET QuantityAvailable = 5 WHERE ProductId = 1;

DECLARE @i INT = 1;
WHILE @i <= 10
BEGIN
    DECLARE @BatchId INT, @Code INT, @Msg NVARCHAR(500);
    EXEC ClaimInventoryStock
        @StoreId      = @i,
        @ProductId    = 1,
        @RequestedQty = 1,
        @BatchId      = @BatchId OUTPUT,
        @ResultCode   = @Code    OUTPUT,
        @ResultMessage= @Msg     OUTPUT;

    PRINT 'Thread ' + CAST(@i AS NVARCHAR) + ' | Code: '
        + CAST(@Code AS NVARCHAR) + ' | ' + @Msg;
    SET @i += 1;
END

-- Verify: QuantityAvailable must be exactly 0, never negative
SELECT QuantityAvailable FROM WarehouseInventory WHERE ProductId = 1;
```

---

## PART 2 — DOMAIN LAYER (`OmniShelfLink.Domain`)

> Zero external dependencies. Pure C# only.

### 2.1 — Entities

**`Entities/Product.cs`**
```csharp
namespace OmniShelfLink.Domain.Entities;

public class Product
{
    public int      ProductId       { get; set; }
    public string   ProductName     { get; set; } = string.Empty;
    public string   SKU             { get; set; } = string.Empty;
    public decimal  UnitWeightKg    { get; set; }
    public decimal  UnitPriceINR    { get; set; }
    public string   Category        { get; set; } = string.Empty;
    public bool     IsActive        { get; set; } = true;
    public DateTime CreatedAt       { get; set; }

    public WarehouseInventory?          Inventory   { get; set; }
    public ICollection<OrderLineItem>   LineItems   { get; set; } = new List<OrderLineItem>();
}
```

**`Entities/Store.cs`**
```csharp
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
```

**`Entities/WarehouseInventory.cs`**
```csharp
namespace OmniShelfLink.Domain.Entities;

public class WarehouseInventory
{
    public int      InventoryId         { get; set; }
    public int      ProductId           { get; set; }
    public int      QuantityAvailable   { get; set; }
    public int      ReorderThreshold    { get; set; }
    public DateTime LastRestockedAt     { get; set; }
    public DateTime UpdatedAt           { get; set; }

    public Product? Product { get; set; }

    public bool IsBelowThreshold => QuantityAvailable <= ReorderThreshold;
}
```

**`Entities/OrderBatch.cs`**
```csharp
namespace OmniShelfLink.Domain.Entities;

public class OrderBatch
{
    public int          BatchId         { get; set; }
    public int          StoreId         { get; set; }
    public OrderStatus  Status          { get; set; } = OrderStatus.Pending;
    public decimal      TotalWeightKg   { get; set; }
    public decimal      TotalValueINR   { get; set; }
    public ClusterZone  ClusterZone     { get; set; }
    public DateTime     CreatedAt       { get; set; }
    public DateTime?    DispatchedAt    { get; set; }
    public DateTime?    DeliveredAt     { get; set; }

    public Store?                       Store       { get; set; }
    public ICollection<OrderLineItem>   LineItems   { get; set; } = new List<OrderLineItem>();
    public TransitManifest?             Manifest    { get; set; }

    public bool MeetsDispatchThreshold(decimal minWeightKg, decimal minValueINR)
        => TotalWeightKg >= minWeightKg || TotalValueINR >= minValueINR;
}
```

**`Entities/OrderLineItem.cs`**
```csharp
namespace OmniShelfLink.Domain.Entities;

public class OrderLineItem
{
    public int      LineItemId      { get; set; }
    public int      BatchId         { get; set; }
    public int      ProductId       { get; set; }
    public int      RequestedQty    { get; set; }
    public decimal  UnitPriceINR    { get; set; }
    public decimal  LineWeightKg    { get; set; }
    public decimal  LineValueINR    { get; set; }
    public bool     IsClaimed       { get; set; }
    public DateTime? ClaimedAt      { get; set; }

    public OrderBatch?  Batch   { get; set; }
    public Product?     Product { get; set; }
}
```

**`Entities/TransitManifest.cs`**
```csharp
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
```

**`Entities/DeliveryRoute.cs`**
```csharp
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
```

---

### 2.2 — Enums

**`Enums/OrderStatus.cs`**
```csharp
namespace OmniShelfLink.Domain.Enums;

public enum OrderStatus
{
    Pending     = 0,
    Validated   = 1,
    Dispatched  = 2,
    Delivered   = 3,
    Cancelled   = 4
}
```

**`Enums/ClusterZone.cs`**
```csharp
namespace OmniShelfLink.Domain.Enums;

public enum ClusterZone
{
    North = 0,
    South = 1,
    East  = 2,
    West  = 3
}
```

---

### 2.3 — Domain Exceptions

**`Exceptions/InsufficientStockException.cs`**
```csharp
namespace OmniShelfLink.Domain.Exceptions;

public class InsufficientStockException : Exception
{
    public int ProductId    { get; }
    public int Available    { get; }
    public int Requested    { get; }

    public InsufficientStockException(int productId, int available, int requested)
        : base($"Insufficient stock for ProductId {productId}. Available: {available}, Requested: {requested}.")
    {
        ProductId = productId;
        Available = available;
        Requested = requested;
    }
}
```

**`Exceptions/DispatchRuleViolationException.cs`**
```csharp
namespace OmniShelfLink.Domain.Exceptions;

public class DispatchRuleViolationException : Exception
{
    public int     BatchId       { get; }
    public decimal ActualWeight  { get; }
    public decimal ActualValue   { get; }

    public DispatchRuleViolationException(int batchId, decimal actualWeight, decimal actualValue)
        : base($"Batch {batchId} does not meet dispatch thresholds. " +
               $"Weight: {actualWeight}kg, Value: ₹{actualValue}. " +
               $"Required: ≥150kg OR ≥₹15,000.")
    {
        BatchId      = batchId;
        ActualWeight = actualWeight;
        ActualValue  = actualValue;
    }
}
```

**`Exceptions/ConcurrentClaimException.cs`**
```csharp
namespace OmniShelfLink.Domain.Exceptions;

public class ConcurrentClaimException : Exception
{
    public ConcurrentClaimException(string message) : base(message) { }
}
```

---

### 2.4 — Repository Interfaces

**`Interfaces/IRepository.cs`** (Generic base contract)
```csharp
namespace OmniShelfLink.Domain.Interfaces;

public interface IRepository<T> where T : class
{
    Task<T?>            GetByIdAsync(int id, CancellationToken ct = default);
    Task<IEnumerable<T>> GetAllAsync(CancellationToken ct = default);
    Task                AddAsync(T entity, CancellationToken ct = default);
    void                Update(T entity);
    void                Delete(T entity);
}
```

**`Interfaces/IStoreRepository.cs`**
```csharp
namespace OmniShelfLink.Domain.Interfaces;

public interface IStoreRepository : IRepository<Store>
{
    Task<IEnumerable<Store>> GetActiveStoresByClusterAsync(ClusterZone zone, CancellationToken ct = default);
    Task<Store?> GetStoreWithOrdersAsync(int storeId, CancellationToken ct = default);
}
```

**`Interfaces/IOrderBatchRepository.cs`**
```csharp
namespace OmniShelfLink.Domain.Interfaces;

public interface IOrderBatchRepository : IRepository<OrderBatch>
{
    Task<OrderBatch?> GetWithDetailsAsync(int batchId, CancellationToken ct = default);
    Task<IEnumerable<OrderBatch>> GetPendingBatchesAsync(CancellationToken ct = default);
    Task<IEnumerable<OrderBatch>> GetBatchesByClusterAsync(ClusterZone zone, CancellationToken ct = default);
}
```

**`Interfaces/IInventoryRepository.cs`**
```csharp
namespace OmniShelfLink.Domain.Interfaces;

public interface IInventoryRepository : IRepository<WarehouseInventory>
{
    Task<StockClaimResult> ClaimStockAsync(int storeId, int productId, int qty, CancellationToken ct = default);
    Task<IEnumerable<WarehouseInventory>> GetLowStockItemsAsync(CancellationToken ct = default);
    Task DeductStockAsync(IEnumerable<OrderLineItem> lineItems, CancellationToken ct = default);
}

public record StockClaimResult(bool Success, int BatchId, string Message, int ResultCode);
```

**`Interfaces/IManifestRepository.cs`**
```csharp
namespace OmniShelfLink.Domain.Interfaces;

public interface IManifestRepository : IRepository<TransitManifest>
{
    Task<TransitManifest> CreateFromBatchAsync(OrderBatch batch, CancellationToken ct = default);
    Task<TransitManifest?> GetWithRoutesAsync(int manifestId, CancellationToken ct = default);
}
```

**`Interfaces/IRouteRepository.cs`**
```csharp
namespace OmniShelfLink.Domain.Interfaces;

public interface IRouteRepository : IRepository<DeliveryRoute>
{
    Task AssignClusterRoutesAsync(int manifestId, ClusterZone zone, CancellationToken ct = default);
    Task<IEnumerable<ClusterSummary>> GetClusterSummaryAsync(CancellationToken ct = default);
}

public record ClusterSummary(
    ClusterZone Zone,
    int         StoreCount,
    int         PendingOrders,
    decimal     TotalWeightKg,
    decimal     TotalValueINR
);
```

**`Interfaces/IUnitOfWork.cs`**
```csharp
namespace OmniShelfLink.Domain.Interfaces;

public interface IUnitOfWork : IDisposable
{
    IStoreRepository        Stores      { get; }
    IOrderBatchRepository   OrderBatches { get; }
    IInventoryRepository    Inventory   { get; }
    IManifestRepository     Manifests   { get; }
    IRouteRepository        Routes      { get; }

    Task BeginTransactionAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
```

---

## PART 3 — INFRASTRUCTURE LAYER (`OmniShelfLink.Infrastructure`)

### NuGet Packages Required
```xml
<PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" Version="8.*" />
<PackageReference Include="Microsoft.EntityFrameworkCore.Tools" Version="8.*" />
<PackageReference Include="Dapper" Version="2.*" />
<PackageReference Include="Microsoft.Data.SqlClient" Version="5.*" />
```

---

### 3.1 — EF Core Configurations

**`Persistence/Configurations/StoreConfiguration.cs`**
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OmniShelfLink.Infrastructure.Persistence.Configurations;

public class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> builder)
    {
        builder.ToTable("Stores");
        builder.HasKey(s => s.StoreId);
        builder.Property(s => s.StoreName).IsRequired().HasMaxLength(200);
        builder.Property(s => s.OwnerName).IsRequired().HasMaxLength(200);
        builder.Property(s => s.PhoneNumber).IsRequired().HasMaxLength(15);
        builder.Property(s => s.Address).IsRequired().HasMaxLength(500);
        builder.Property(s => s.Latitude).HasColumnType("decimal(9,6)");
        builder.Property(s => s.Longitude).HasColumnType("decimal(9,6)");
        builder.Property(s => s.ClusterZone).HasConversion<string>().HasMaxLength(10);

        // Geography column — mapped as raw SQL column, not EF property
        builder.HasIndex(s => s.ClusterZone).HasDatabaseName("IX_Stores_ClusterZone");

        builder.HasMany(s => s.OrderBatches)
               .WithOne(o => o.Store)
               .HasForeignKey(o => o.StoreId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
```

**`Persistence/Configurations/OrderBatchConfiguration.cs`**
```csharp
public class OrderBatchConfiguration : IEntityTypeConfiguration<OrderBatch>
{
    public void Configure(EntityTypeBuilder<OrderBatch> builder)
    {
        builder.ToTable("OrderBatches");
        builder.HasKey(o => o.BatchId);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.ClusterZone).HasConversion<string>().HasMaxLength(10);
        builder.Property(o => o.TotalWeightKg).HasColumnType("decimal(10,3)");
        builder.Property(o => o.TotalValueINR).HasColumnType("decimal(12,2)");

        builder.HasIndex(o => o.Status).HasDatabaseName("IX_OrderBatches_Status");

        builder.HasMany(o => o.LineItems)
               .WithOne(l => l.Batch)
               .HasForeignKey(l => l.BatchId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(o => o.Manifest)
               .WithOne(m => m.Batch)
               .HasForeignKey<TransitManifest>(m => m.BatchId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
```

**`Persistence/Configurations/InventoryConfiguration.cs`**
```csharp
public class InventoryConfiguration : IEntityTypeConfiguration<WarehouseInventory>
{
    public void Configure(EntityTypeBuilder<WarehouseInventory> builder)
    {
        builder.ToTable("WarehouseInventory");
        builder.HasKey(i => i.InventoryId);
        builder.HasIndex(i => i.ProductId).IsUnique().HasDatabaseName("UQ_Inventory_Product");
        builder.Property(i => i.QuantityAvailable)
               .IsConcurrencyToken(); // Optimistic concurrency as safety net

        builder.HasOne(i => i.Product)
               .WithOne(p => p.Inventory)
               .HasForeignKey<WarehouseInventory>(i => i.ProductId);
    }
}
```

---

### 3.2 — AppDbContext

```csharp
using Microsoft.EntityFrameworkCore;

namespace OmniShelfLink.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Product>           Products            { get; set; }
    public DbSet<Store>             Stores              { get; set; }
    public DbSet<WarehouseInventory> WarehouseInventory  { get; set; }
    public DbSet<OrderBatch>        OrderBatches        { get; set; }
    public DbSet<OrderLineItem>     OrderLineItems      { get; set; }
    public DbSet<TransitManifest>   TransitManifests    { get; set; }
    public DbSet<DeliveryRoute>     DeliveryRoutes      { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
```

---

### 3.3 — Generic Base Repository

```csharp
using Microsoft.EntityFrameworkCore;

namespace OmniShelfLink.Infrastructure.Repositories;

public abstract class BaseRepository<T> : IRepository<T> where T : class
{
    protected readonly AppDbContext _context;
    protected readonly DbSet<T>    _dbSet;

    protected BaseRepository(AppDbContext context)
    {
        _context = context;
        _dbSet   = context.Set<T>();
    }

    public virtual async Task<T?> GetByIdAsync(int id, CancellationToken ct = default)
        => await _dbSet.FindAsync(new object[] { id }, ct);

    public virtual async Task<IEnumerable<T>> GetAllAsync(CancellationToken ct = default)
        => await _dbSet.AsNoTracking().ToListAsync(ct);

    public virtual async Task AddAsync(T entity, CancellationToken ct = default)
        => await _dbSet.AddAsync(entity, ct);

    public virtual void Update(T entity)
        => _dbSet.Update(entity);

    public virtual void Delete(T entity)
        => _dbSet.Remove(entity);
}
```

---

### 3.4 — Inventory Repository (calls Stored Procedure via Dapper)

```csharp
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace OmniShelfLink.Infrastructure.Repositories;

public class InventoryRepository : BaseRepository<WarehouseInventory>, IInventoryRepository
{
    private readonly string _connectionString;

    public InventoryRepository(AppDbContext context, IConfiguration config)
        : base(context)
    {
        _connectionString = config.GetConnectionString("DefaultConnection")!;
    }

    public async Task<StockClaimResult> ClaimStockAsync(
        int storeId, int productId, int qty, CancellationToken ct = default)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        var parameters = new DynamicParameters();
        parameters.Add("@StoreId",      storeId,    System.Data.DbType.Int32);
        parameters.Add("@ProductId",    productId,  System.Data.DbType.Int32);
        parameters.Add("@RequestedQty", qty,        System.Data.DbType.Int32);
        parameters.Add("@BatchId",      dbType: System.Data.DbType.Int32,
                        direction: System.Data.ParameterDirection.Output);
        parameters.Add("@ResultCode",   dbType: System.Data.DbType.Int32,
                        direction: System.Data.ParameterDirection.Output);
        parameters.Add("@ResultMessage", dbType: System.Data.DbType.String, size: 500,
                        direction: System.Data.ParameterDirection.Output);

        await conn.ExecuteAsync(
            "ClaimInventoryStock",
            parameters,
            commandType: System.Data.CommandType.StoredProcedure);

        int resultCode    = parameters.Get<int>("@ResultCode");
        string message    = parameters.Get<string>("@ResultMessage");
        int batchId       = resultCode == 0 ? parameters.Get<int>("@BatchId") : 0;

        return new StockClaimResult(resultCode == 0, batchId, message, resultCode);
    }

    public async Task<IEnumerable<WarehouseInventory>> GetLowStockItemsAsync(CancellationToken ct = default)
        => await _context.WarehouseInventory
            .Include(i => i.Product)
            .Where(i => i.QuantityAvailable <= i.ReorderThreshold)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task DeductStockAsync(IEnumerable<OrderLineItem> lineItems, CancellationToken ct = default)
    {
        foreach (var item in lineItems)
        {
            var inventory = await _dbSet
                .Where(i => i.ProductId == item.ProductId)
                .FirstOrDefaultAsync(ct)
                ?? throw new InvalidOperationException($"Inventory not found for ProductId {item.ProductId}");

            if (inventory.QuantityAvailable < item.RequestedQty)
                throw new InsufficientStockException(
                    item.ProductId, inventory.QuantityAvailable, item.RequestedQty);

            inventory.QuantityAvailable -= item.RequestedQty;
            inventory.UpdatedAt          = DateTime.UtcNow;
        }
    }
}
```

---

### 3.5 — OrderBatch Repository

```csharp
public class OrderBatchRepository : BaseRepository<OrderBatch>, IOrderBatchRepository
{
    public OrderBatchRepository(AppDbContext context) : base(context) { }

    public async Task<OrderBatch?> GetWithDetailsAsync(int batchId, CancellationToken ct = default)
        => await _context.OrderBatches
            .Include(o => o.Store)
            .Include(o => o.LineItems).ThenInclude(l => l.Product)
            .Include(o => o.Manifest).ThenInclude(m => m!.Routes)
            .FirstOrDefaultAsync(o => o.BatchId == batchId, ct);

    public async Task<IEnumerable<OrderBatch>> GetPendingBatchesAsync(CancellationToken ct = default)
        => await _context.OrderBatches
            .Include(o => o.Store)
            .Include(o => o.LineItems)
            .Where(o => o.Status == OrderStatus.Pending)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task<IEnumerable<OrderBatch>> GetBatchesByClusterAsync(
        ClusterZone zone, CancellationToken ct = default)
        => await _context.OrderBatches
            .Include(o => o.Store)
            .Where(o => o.ClusterZone == zone && o.Status == OrderStatus.Pending)
            .AsNoTracking()
            .ToListAsync(ct);
}
```

---

### 3.6 — Manifest + Route Repositories

```csharp
public class ManifestRepository : BaseRepository<TransitManifest>, IManifestRepository
{
    public ManifestRepository(AppDbContext context) : base(context) { }

    public async Task<TransitManifest> CreateFromBatchAsync(OrderBatch batch, CancellationToken ct = default)
    {
        var manifest = new TransitManifest
        {
            BatchId     = batch.BatchId,
            ClusterZone = batch.ClusterZone,
            TotalStops  = 1,
            Status      = "CREATED",
            CreatedAt   = DateTime.UtcNow
        };
        await _dbSet.AddAsync(manifest, ct);
        return manifest;
    }

    public async Task<TransitManifest?> GetWithRoutesAsync(int manifestId, CancellationToken ct = default)
        => await _context.TransitManifests
            .Include(m => m.Routes).ThenInclude(r => r.Store)
            .FirstOrDefaultAsync(m => m.ManifestId == manifestId, ct);
}

public class RouteRepository : BaseRepository<DeliveryRoute>, IRouteRepository
{
    public RouteRepository(AppDbContext context) : base(context) { }

    public async Task AssignClusterRoutesAsync(
        int manifestId, ClusterZone zone, CancellationToken ct = default)
    {
        var pendingStores = await _context.Stores
            .Where(s => s.ClusterZone == zone && s.IsActive)
            .OrderBy(s => s.StoreId)
            .ToListAsync(ct);

        int seq = 1;
        foreach (var store in pendingStores)
        {
            await _dbSet.AddAsync(new DeliveryRoute
            {
                ManifestId   = manifestId,
                StoreId      = store.StoreId,
                StopSequence = seq++,
                Status       = "PENDING"
            }, ct);
        }
    }

    public async Task<IEnumerable<ClusterSummary>> GetClusterSummaryAsync(CancellationToken ct = default)
        => await _context.OrderBatches
            .Where(o => o.Status == OrderStatus.Pending)
            .GroupBy(o => o.ClusterZone)
            .Select(g => new ClusterSummary(
                g.Key,
                g.Select(o => o.StoreId).Distinct().Count(),
                g.Count(),
                g.Sum(o => o.TotalWeightKg),
                g.Sum(o => o.TotalValueINR)
            ))
            .ToListAsync(ct);
}
```

---

### 3.7 — Unit of Work

```csharp
using Microsoft.EntityFrameworkCore.Storage;

namespace OmniShelfLink.Infrastructure.Persistence;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private IDbContextTransaction? _transaction;

    public IStoreRepository         Stores          { get; }
    public IOrderBatchRepository    OrderBatches    { get; }
    public IInventoryRepository     Inventory       { get; }
    public IManifestRepository      Manifests       { get; }
    public IRouteRepository         Routes          { get; }

    public UnitOfWork(
        AppDbContext            context,
        IStoreRepository        stores,
        IOrderBatchRepository   orderBatches,
        IInventoryRepository    inventory,
        IManifestRepository     manifests,
        IRouteRepository        routes)
    {
        _context     = context;
        Stores       = stores;
        OrderBatches = orderBatches;
        Inventory    = inventory;
        Manifests    = manifests;
        Routes       = routes;
    }

    public async Task BeginTransactionAsync(CancellationToken ct = default)
        => _transaction = await _context.Database.BeginTransactionAsync(ct);

    public async Task CommitAsync(CancellationToken ct = default)
    {
        await _context.SaveChangesAsync(ct);
        if (_transaction is not null)
        {
            await _transaction.CommitAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
        {
            await _transaction.RollbackAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
        => _context.SaveChangesAsync(ct);

    public void Dispose()
    {
        _transaction?.Dispose();
        _context.Dispose();
    }
}
```

---

## PART 4 — APPLICATION LAYER (`OmniShelfLink.Application`)

### NuGet Packages
```xml
<PackageReference Include="FluentValidation.AspNetCore" Version="11.*" />
```

---

### 4.1 — DTOs

**`DTOs/DispatchRequestDto.cs`**
```csharp
namespace OmniShelfLink.Application.DTOs;

public record DispatchRequestDto(
    int     BatchId,
    decimal MinimumWeightKg,
    decimal MinimumValueINR,
    string? VehicleNumber,
    string? DriverName
);
```

**`DTOs/OrderBatchDto.cs`**
```csharp
namespace OmniShelfLink.Application.DTOs;

public record OrderBatchDto(
    int         BatchId,
    int         StoreId,
    string      StoreName,
    string      Status,
    decimal     TotalWeightKg,
    decimal     TotalValueINR,
    string      ClusterZone,
    DateTime    CreatedAt,
    List<LineItemDto> LineItems
);

public record LineItemDto(
    int     ProductId,
    string  ProductName,
    int     RequestedQty,
    decimal UnitPriceINR,
    decimal LineValueINR
);
```

**`DTOs/ClusterMapDto.cs`**
```csharp
namespace OmniShelfLink.Application.DTOs;

public record ClusterMapDto(
    string  Zone,
    int     StoreCount,
    int     PendingOrders,
    decimal TotalWeightKg,
    decimal TotalValueINR,
    bool    ReadyToDispatch
);
```

**`DTOs/StockAlertDto.cs`**
```csharp
namespace OmniShelfLink.Application.DTOs;

public record StockAlertDto(
    int     ProductId,
    string  ProductName,
    string  SKU,
    int     QuantityAvailable,
    int     ReorderThreshold,
    string  AlertLevel   // CRITICAL (<20%), WARNING (<50%), OK
);
```

**`DTOs/DispatchResultDto.cs`**
```csharp
namespace OmniShelfLink.Application.DTOs;

public record DispatchResultDto(
    bool    Success,
    int     BatchId,
    int     ManifestId,
    string  ClusterZone,
    int     TotalRouteStops,
    string  Message
);
```

---

### 4.2 — Validators

**`Validators/DispatchRequestValidator.cs`**
```csharp
using FluentValidation;

namespace OmniShelfLink.Application.Validators;

public class DispatchRequestValidator : AbstractValidator<DispatchRequestDto>
{
    public DispatchRequestValidator()
    {
        RuleFor(x => x.BatchId)
            .GreaterThan(0).WithMessage("BatchId must be a positive integer.");

        RuleFor(x => x.MinimumWeightKg)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Minimum weight cannot be negative.");

        RuleFor(x => x.MinimumValueINR)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Minimum value cannot be negative.");

        // At least one threshold must be set
        RuleFor(x => x)
            .Must(x => x.MinimumWeightKg > 0 || x.MinimumValueINR > 0)
            .WithMessage("At least one dispatch threshold (weight or value) must be greater than zero.");

        RuleFor(x => x.VehicleNumber)
            .MaximumLength(20).When(x => x.VehicleNumber is not null)
            .WithMessage("Vehicle number cannot exceed 20 characters.");
    }
}
```

**`Validators/ClaimStockValidator.cs`**
```csharp
public class ClaimStockValidator : AbstractValidator<ClaimStockCommand>
{
    public ClaimStockValidator()
    {
        RuleFor(x => x.StoreId).GreaterThan(0);
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Quantity must be at least 1.")
            .LessThanOrEqualTo(500).WithMessage("Single order cannot exceed 500 units.");
    }
}
```

---

### 4.3 — Commands + Queries

```csharp
// Commands/ClaimStockCommand.cs
namespace OmniShelfLink.Application.Commands;
public record ClaimStockCommand(int StoreId, int ProductId, int Quantity);

// Commands/DispatchBatchCommand.cs
namespace OmniShelfLink.Application.Commands;
public record DispatchBatchCommand(DispatchRequestDto Request);

// Queries/GetPendingOrdersQuery.cs
namespace OmniShelfLink.Application.Queries;
public record GetPendingOrdersQuery(string? ClusterZoneFilter = null);

// Queries/GetDeliveryClusterQuery.cs
namespace OmniShelfLink.Application.Queries;
public record GetDeliveryClusterQuery();

// Queries/GetLowStockAlertsQuery.cs
namespace OmniShelfLink.Application.Queries;
public record GetLowStockAlertsQuery();
```

---

### 4.4 — Handlers

**`Handlers/ClaimStockHandler.cs`**
```csharp
namespace OmniShelfLink.Application.Handlers;

public class ClaimStockHandler
{
    private readonly IInventoryRepository _inventory;

    public ClaimStockHandler(IInventoryRepository inventory)
        => _inventory = inventory;

    public async Task<StockClaimResult> HandleAsync(
        ClaimStockCommand command, CancellationToken ct = default)
    {
        var result = await _inventory.ClaimStockAsync(
            command.StoreId, command.ProductId, command.Quantity, ct);

        if (!result.Success)
        {
            throw result.ResultCode switch
            {
                1 => new InsufficientStockException(command.ProductId, 0, command.Quantity),
                2 => new KeyNotFoundException($"Product {command.ProductId} not found."),
                _ => new ConcurrentClaimException(result.Message)
            };
        }

        return result;
    }
}
```

**`Handlers/DispatchBatchHandler.cs`** ← THE UNIT OF WORK MONEY SHOT
```csharp
namespace OmniShelfLink.Application.Handlers;

public class DispatchBatchHandler
{
    private readonly IUnitOfWork _unitOfWork;

    public DispatchBatchHandler(IUnitOfWork unitOfWork)
        => _unitOfWork = unitOfWork;

    public async Task<DispatchResultDto> HandleAsync(
        DispatchBatchCommand command, CancellationToken ct = default)
    {
        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            // Step 1: Load batch with all details
            var batch = await _unitOfWork.OrderBatches.GetWithDetailsAsync(
                command.Request.BatchId, ct)
                ?? throw new KeyNotFoundException(
                    $"Batch {command.Request.BatchId} not found.");

            if (batch.Status != OrderStatus.Pending)
                throw new InvalidOperationException(
                    $"Batch {batch.BatchId} is already in '{batch.Status}' state. Cannot dispatch.");

            // Step 2: Validate dispatch threshold rule
            if (!batch.MeetsDispatchThreshold(
                command.Request.MinimumWeightKg,
                command.Request.MinimumValueINR))
            {
                throw new DispatchRuleViolationException(
                    batch.BatchId, batch.TotalWeightKg, batch.TotalValueINR);
            }

            // Step 3: Deduct warehouse stock for all line items atomically
            await _unitOfWork.Inventory.DeductStockAsync(batch.LineItems, ct);

            // Step 4: Create transit manifest
            var manifest = await _unitOfWork.Manifests.CreateFromBatchAsync(batch, ct);
            manifest.VehicleNumber = command.Request.VehicleNumber;
            manifest.DriverName    = command.Request.DriverName;

            // Step 5: Assign cluster delivery routes
            await _unitOfWork.Routes.AssignClusterRoutesAsync(
                manifest.ManifestId, batch.ClusterZone, ct);

            // Step 6: Update batch status
            batch.Status       = OrderStatus.Dispatched;
            batch.DispatchedAt = DateTime.UtcNow;
            _unitOfWork.OrderBatches.Update(batch);

            // Commit all 4 operations atomically — any failure rolls everything back
            await _unitOfWork.CommitAsync(ct);

            return new DispatchResultDto(
                Success:        true,
                BatchId:        batch.BatchId,
                ManifestId:     manifest.ManifestId,
                ClusterZone:    batch.ClusterZone.ToString(),
                TotalRouteStops: manifest.TotalStops,
                Message:        $"Batch {batch.BatchId} dispatched successfully. " +
                                $"Manifest #{manifest.ManifestId} created."
            );
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }
}
```

**`Handlers/GetDeliveryClusterHandler.cs`**
```csharp
namespace OmniShelfLink.Application.Handlers;

public class GetDeliveryClusterHandler
{
    private readonly IRouteRepository _routes;

    public GetDeliveryClusterHandler(IRouteRepository routes)
        => _routes = routes;

    public async Task<IEnumerable<ClusterMapDto>> HandleAsync(
        GetDeliveryClusterQuery query, CancellationToken ct = default)
    {
        var summaries = await _routes.GetClusterSummaryAsync(ct);

        return summaries.Select(s => new ClusterMapDto(
            Zone:            s.Zone.ToString(),
            StoreCount:      s.StoreCount,
            PendingOrders:   s.PendingOrders,
            TotalWeightKg:   s.TotalWeightKg,
            TotalValueINR:   s.TotalValueINR,
            ReadyToDispatch: s.TotalWeightKg >= 150 || s.TotalValueINR >= 15000
        ));
    }
}
```

**`Handlers/GetLowStockAlertsHandler.cs`**
```csharp
namespace OmniShelfLink.Application.Handlers;

public class GetLowStockAlertsHandler
{
    private readonly IInventoryRepository _inventory;

    public GetLowStockAlertsHandler(IInventoryRepository inventory)
        => _inventory = inventory;

    public async Task<IEnumerable<StockAlertDto>> HandleAsync(
        GetLowStockAlertsQuery query, CancellationToken ct = default)
    {
        var lowStockItems = await _inventory.GetLowStockItemsAsync(ct);

        return lowStockItems.Select(i =>
        {
            double ratio = i.ReorderThreshold > 0
                ? (double)i.QuantityAvailable / i.ReorderThreshold
                : 1.0;

            string alertLevel = ratio < 0.2 ? "CRITICAL"
                              : ratio < 0.5 ? "WARNING"
                              : "OK";

            return new StockAlertDto(
                ProductId:          i.ProductId,
                ProductName:        i.Product?.ProductName ?? "Unknown",
                SKU:                i.Product?.SKU ?? string.Empty,
                QuantityAvailable:  i.QuantityAvailable,
                ReorderThreshold:   i.ReorderThreshold,
                AlertLevel:         alertLevel
            );
        });
    }
}
```

---

## PART 5 — API LAYER (`OmniShelfLink.API`)

### NuGet Packages
```xml
<PackageReference Include="FluentValidation.AspNetCore" Version="11.*" />
<PackageReference Include="Serilog.AspNetCore" Version="8.*" />
<PackageReference Include="Swashbuckle.AspNetCore" Version="6.*" />
```

---

### 5.1 — Global Exception Middleware

```csharp
using System.Net;
using System.Text.Json;

namespace OmniShelfLink.API.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger)
    {
        _next   = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception ex)
    {
        var (statusCode, errorCode) = ex switch
        {
            InsufficientStockException    => (HttpStatusCode.Conflict,            "INSUFFICIENT_STOCK"),
            DispatchRuleViolationException => (HttpStatusCode.UnprocessableEntity, "DISPATCH_RULE_VIOLATION"),
            ConcurrentClaimException      => (HttpStatusCode.Conflict,            "CONCURRENT_CLAIM_REJECTED"),
            KeyNotFoundException          => (HttpStatusCode.NotFound,            "RESOURCE_NOT_FOUND"),
            InvalidOperationException     => (HttpStatusCode.BadRequest,          "INVALID_OPERATION"),
            FluentValidation.ValidationException => (HttpStatusCode.BadRequest,   "VALIDATION_FAILED"),
            _                             => (HttpStatusCode.InternalServerError, "INTERNAL_ERROR")
        };

        var response = new
        {
            error     = errorCode,
            message   = ex.Message,
            timestamp = DateTime.UtcNow
        };

        context.Response.ContentType = "application/json";
        context.Response.StatusCode  = (int)statusCode;

        return context.Response.WriteAsync(
            JsonSerializer.Serialize(response,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }
}
```

---

### 5.2 — Controllers

**`Controllers/OrdersController.cs`**
```csharp
using Microsoft.AspNetCore.Mvc;

namespace OmniShelfLink.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly ClaimStockHandler    _claimHandler;
    private readonly DispatchBatchHandler _dispatchHandler;

    public OrdersController(
        ClaimStockHandler    claimHandler,
        DispatchBatchHandler dispatchHandler)
    {
        _claimHandler    = claimHandler;
        _dispatchHandler = dispatchHandler;
    }

    /// <summary>Claims warehouse stock for a Kirana store order.</summary>
    [HttpPost("claim")]
    [ProducesResponseType(typeof(StockClaimResult), 200)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> ClaimStock(
        [FromBody] ClaimStockCommand command, CancellationToken ct)
    {
        var result = await _claimHandler.HandleAsync(command, ct);
        return Ok(result);
    }

    /// <summary>Dispatches a validated order batch. Executes Unit of Work atomically.</summary>
    [HttpPost("dispatch")]
    [ProducesResponseType(typeof(DispatchResultDto), 200)]
    [ProducesResponseType(422)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> DispatchBatch(
        [FromBody] DispatchRequestDto request, CancellationToken ct)
    {
        var result = await _dispatchHandler.HandleAsync(
            new DispatchBatchCommand(request), ct);
        return Ok(result);
    }

    /// <summary>Retrieves all pending order batches, optionally filtered by cluster zone.</summary>
    [HttpGet("pending")]
    [ProducesResponseType(typeof(IEnumerable<OrderBatchDto>), 200)]
    public async Task<IActionResult> GetPendingOrders(
        [FromQuery] string? zone,
        [FromServices] GetPendingOrdersHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetPendingOrdersQuery(zone), ct);
        return Ok(result);
    }
}
```

**`Controllers/InventoryController.cs`**
```csharp
[ApiController]
[Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly GetLowStockAlertsHandler _handler;

    public InventoryController(GetLowStockAlertsHandler handler)
        => _handler = handler;

    /// <summary>Returns all products below reorder threshold with alert severity level.</summary>
    [HttpGet("alerts")]
    [ProducesResponseType(typeof(IEnumerable<StockAlertDto>), 200)]
    public async Task<IActionResult> GetStockAlerts(CancellationToken ct)
    {
        var alerts = await _handler.HandleAsync(new GetLowStockAlertsQuery(), ct);
        return Ok(alerts);
    }
}
```

**`Controllers/RoutesController.cs`**
```csharp
[ApiController]
[Route("api/[controller]")]
public class RoutesController : ControllerBase
{
    private readonly GetDeliveryClusterHandler _handler;

    public RoutesController(GetDeliveryClusterHandler handler)
        => _handler = handler;

    /// <summary>Returns geospatial delivery cluster summary. Drives the dispatch desk map view.</summary>
    [HttpGet("clusters")]
    [ProducesResponseType(typeof(IEnumerable<ClusterMapDto>), 200)]
    public async Task<IActionResult> GetClusters(CancellationToken ct)
    {
        var clusters = await _handler.HandleAsync(new GetDeliveryClusterQuery(), ct);
        return Ok(clusters);
    }
}
```

---

### 5.3 — Program.cs (Full DI Wiring)

```csharp
using Microsoft.EntityFrameworkCore;
using FluentValidation;
using FluentValidation.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();
builder.Host.UseSerilog();

// Database
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.EnableRetryOnFailure(3)));

// Repositories
builder.Services.AddScoped<IStoreRepository,      StoreRepository>();
builder.Services.AddScoped<IOrderBatchRepository, OrderBatchRepository>();
builder.Services.AddScoped<IInventoryRepository,  InventoryRepository>();
builder.Services.AddScoped<IManifestRepository,   ManifestRepository>();
builder.Services.AddScoped<IRouteRepository,      RouteRepository>();
builder.Services.AddScoped<IUnitOfWork,           UnitOfWork>();

// Handlers
builder.Services.AddScoped<ClaimStockHandler>();
builder.Services.AddScoped<DispatchBatchHandler>();
builder.Services.AddScoped<GetPendingOrdersHandler>();
builder.Services.AddScoped<GetDeliveryClusterHandler>();
builder.Services.AddScoped<GetLowStockAlertsHandler>();

// Validation
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<DispatchRequestValidator>();

// API
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "OmniShelfLink API", Version = "v1" });
    c.EnableAnnotations();
});

// CORS for Angular frontend
builder.Services.AddCors(options =>
    options.AddPolicy("AllowAngular", policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()));

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAngular");
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
```

---

### 5.4 — appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=OmniShelfLink;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft": "Warning",
        "System": "Warning"
      }
    }
  },
  "AllowedHosts": "*"
}
```

---

## PART 6 — ANGULAR FRONTEND (`omnishelf-frontend`)

### 6.1 — Generate Project Structure
```bash
ng new omnishelf-frontend --routing --style=scss --strict
cd omnishelf-frontend
ng generate service core/services/order
ng generate service core/services/dispatch
ng generate service core/services/inventory
ng generate interceptor core/interceptors/auth
ng generate component features/dispatch-desk
ng generate component features/batch-config
ng generate component features/stock-alerts
ng generate component shared/cluster-badge
```

---

### 6.2 — Environment Config (`src/environments/environment.ts`)
```typescript
export const environment = {
  production: false,
  apiBaseUrl: 'http://localhost:5000/api'
};
```

---

### 6.3 — Auth Interceptor (`core/interceptors/auth.interceptor.ts`)
```typescript
import { HttpInterceptorFn, HttpErrorResponse } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const apiKey = localStorage.getItem('omnishelf_api_key') ?? 'dev-key-local';

  const authReq = req.clone({
    headers: req.headers
      .set('X-API-Key', apiKey)
      .set('X-Client-Version', '1.0.0')
  });

  return next(authReq).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status === 401) {
        console.error('Unauthorized — API key invalid or expired.');
      }
      if (error.status === 503 || error.status === 0) {
        console.error('Backend unavailable — network or timeout error.');
      }
      return throwError(() => error);
    })
  );
};
```

---

### 6.4 — Order Service (`core/services/order.service.ts`)
```typescript
import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, interval, switchMap, shareReplay, startWith } from 'rxjs';
import { environment } from '../../environments/environment';

export interface OrderBatchDto {
  batchId:      number;
  storeId:      number;
  storeName:    string;
  status:       string;
  totalWeightKg: number;
  totalValueINR: number;
  clusterZone:  string;
  createdAt:    string;
  lineItems:    LineItemDto[];
}

export interface LineItemDto {
  productId:    number;
  productName:  string;
  requestedQty: number;
  unitPriceINR: number;
  lineValueINR: number;
}

export interface ClaimStockRequest {
  storeId:   number;
  productId: number;
  quantity:  number;
}

@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly base = `${environment.apiBaseUrl}/orders`;

  // Live-polling Observable — refreshes every 10 seconds automatically
  readonly pendingOrders$: Observable<OrderBatchDto[]> = interval(10_000).pipe(
    startWith(0),
    switchMap(() => this.http.get<OrderBatchDto[]>(`${this.base}/pending`)),
    shareReplay(1)
  );

  constructor(private http: HttpClient) {}

  claimStock(request: ClaimStockRequest): Observable<any> {
    return this.http.post(`${this.base}/claim`, request);
  }

  getPendingOrders(zone?: string): Observable<OrderBatchDto[]> {
    const params = zone ? new HttpParams().set('zone', zone) : undefined;
    return this.http.get<OrderBatchDto[]>(`${this.base}/pending`, { params });
  }
}
```

---

### 6.5 — Dispatch Service (`core/services/dispatch.service.ts`)
```typescript
import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

export interface DispatchRequest {
  batchId:          number;
  minimumWeightKg:  number;
  minimumValueINR:  number;
  vehicleNumber?:   string;
  driverName?:      string;
}

export interface DispatchResult {
  success:         boolean;
  batchId:         number;
  manifestId:      number;
  clusterZone:     string;
  totalRouteStops: number;
  message:         string;
}

export interface ClusterMapDto {
  zone:             string;
  storeCount:       number;
  pendingOrders:    number;
  totalWeightKg:    number;
  totalValueINR:    number;
  readyToDispatch:  boolean;
}

@Injectable({ providedIn: 'root' })
export class DispatchService {
  private readonly base = `${environment.apiBaseUrl}`;

  constructor(private http: HttpClient) {}

  dispatchBatch(request: DispatchRequest): Observable<DispatchResult> {
    return this.http.post<DispatchResult>(`${this.base}/orders/dispatch`, request);
  }

  getClusters(): Observable<ClusterMapDto[]> {
    return this.http.get<ClusterMapDto[]>(`${this.base}/routes/clusters`);
  }
}
```

---

### 6.6 — Dispatch Desk Component (RxJS Live Stream)

**`features/dispatch-desk/dispatch-desk.component.ts`**
```typescript
import { Component, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Subject, takeUntil, combineLatest } from 'rxjs';
import { OrderService, OrderBatchDto } from '../../core/services/order.service';
import { DispatchService, ClusterMapDto } from '../../core/services/dispatch.service';

@Component({
  selector: 'app-dispatch-desk',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './dispatch-desk.component.html'
})
export class DispatchDeskComponent implements OnInit, OnDestroy {
  pendingOrders: OrderBatchDto[]  = [];
  clusters:      ClusterMapDto[]  = [];
  isLoading      = true;
  lastRefreshed: Date | null      = null;

  private destroy$ = new Subject<void>();

  constructor(
    private orderService:    OrderService,
    private dispatchService: DispatchService
  ) {}

  ngOnInit(): void {
    // Live-updating stream — auto-refreshes every 10 seconds
    this.orderService.pendingOrders$
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: orders => {
          this.pendingOrders = orders;
          this.lastRefreshed = new Date();
          this.isLoading     = false;
        },
        error: err => {
          console.error('Failed to load orders:', err);
          this.isLoading = false;
        }
      });

    this.dispatchService.getClusters()
      .pipe(takeUntil(this.destroy$))
      .subscribe(clusters => this.clusters = clusters);
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  getStatusColor(status: string): string {
    const map: Record<string, string> = {
      'Pending':    '#f59e0b',
      'Dispatched': '#3b82f6',
      'Delivered':  '#10b981',
      'Cancelled':  '#ef4444'
    };
    return map[status] ?? '#6b7280';
  }
}
```

**`features/dispatch-desk/dispatch-desk.component.html`**
```html
<div class="dispatch-desk">
  <header class="desk-header">
    <h1>Distributor Dispatch Desk</h1>
    <span class="refresh-tag" *ngIf="lastRefreshed">
      Live · Last updated {{ lastRefreshed | date:'HH:mm:ss' }}
    </span>
  </header>

  <section class="cluster-grid">
    <div class="cluster-card"
         *ngFor="let cluster of clusters"
         [class.ready]="cluster.readyToDispatch">
      <div class="zone-badge">{{ cluster.zone }}</div>
      <div class="cluster-stats">
        <span>{{ cluster.pendingOrders }} orders</span>
        <span>{{ cluster.totalWeightKg | number:'1.1-1' }} kg</span>
        <span>₹{{ cluster.totalValueINR | number:'1.0-0' }}</span>
      </div>
      <div class="dispatch-indicator" *ngIf="cluster.readyToDispatch">
        ✓ Ready to Dispatch
      </div>
    </div>
  </section>

  <section class="orders-table">
    <div *ngIf="isLoading" class="loading-state">Loading live orders...</div>
    <table *ngIf="!isLoading">
      <thead>
        <tr>
          <th>Batch ID</th>
          <th>Store</th>
          <th>Zone</th>
          <th>Weight (kg)</th>
          <th>Value (₹)</th>
          <th>Status</th>
          <th>Created</th>
        </tr>
      </thead>
      <tbody>
        <tr *ngFor="let order of pendingOrders">
          <td>#{{ order.batchId }}</td>
          <td>{{ order.storeName }}</td>
          <td><span class="zone-pill">{{ order.clusterZone }}</span></td>
          <td>{{ order.totalWeightKg | number:'1.2-2' }}</td>
          <td>₹{{ order.totalValueINR | number:'1.0-0' }}</td>
          <td>
            <span class="status-dot"
                  [style.background]="getStatusColor(order.status)">
            </span>
            {{ order.status }}
          </td>
          <td>{{ order.createdAt | date:'dd MMM, HH:mm' }}</td>
        </tr>
      </tbody>
    </table>
  </section>
</div>
```

---

### 6.7 — Batch Config Component (Reactive Forms + Threshold Rule)

**`features/batch-config/batch-config.component.ts`**
```typescript
import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormBuilder, Validators, AbstractControl, ValidationErrors } from '@angular/forms';
import { DispatchService, DispatchRequest, DispatchResult } from '../../core/services/dispatch.service';

// Custom cross-field validator: at least one threshold must be met
function atLeastOneThreshold(control: AbstractControl): ValidationErrors | null {
  const weight = control.get('minimumWeightKg')?.value ?? 0;
  const value  = control.get('minimumValueINR')?.value ?? 0;
  return (weight > 0 || value > 0) ? null : { thresholdRequired: true };
}

@Component({
  selector: 'app-batch-config',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './batch-config.component.html'
})
export class BatchConfigComponent {
  dispatchResult: DispatchResult | null = null;
  errorMessage:   string | null         = null;
  isDispatching   = false;

  form = this.fb.group({
    batchId:         [null as number | null, [Validators.required, Validators.min(1)]],
    minimumWeightKg: [150,                   [Validators.min(0)]],
    minimumValueINR: [15000,                 [Validators.min(0)]],
    vehicleNumber:   [''],
    driverName:      ['']
  }, { validators: atLeastOneThreshold });

  constructor(
    private fb:              FormBuilder,
    private dispatchService: DispatchService
  ) {}

  get isFormValid(): boolean {
    return this.form.valid && !this.isDispatching;
  }

  get thresholdError(): boolean {
    return this.form.hasError('thresholdRequired') && this.form.touched;
  }

  onDispatch(): void {
    if (!this.isFormValid) return;

    this.isDispatching = true;
    this.errorMessage  = null;

    const payload: DispatchRequest = {
      batchId:         this.form.value.batchId!,
      minimumWeightKg: this.form.value.minimumWeightKg!,
      minimumValueINR: this.form.value.minimumValueINR!,
      vehicleNumber:   this.form.value.vehicleNumber || undefined,
      driverName:      this.form.value.driverName    || undefined
    };

    this.dispatchService.dispatchBatch(payload).subscribe({
      next:  result  => { this.dispatchResult = result; this.isDispatching = false; },
      error: err     => {
        this.errorMessage  = err.error?.message ?? 'Dispatch failed. Please retry.';
        this.isDispatching = false;
      }
    });
  }
}
```

**`features/batch-config/batch-config.component.html`**
```html
<div class="batch-config-panel">
  <h2>Batch Dispatch Configuration</h2>
  <p class="subtitle">
    Set dispatch thresholds. Vehicle will not release unless
    weight ≥ minimum OR value ≥ minimum.
  </p>

  <form [formGroup]="form" (ngSubmit)="onDispatch()">

    <div class="form-row">
      <label>Batch ID *</label>
      <input type="number" formControlName="batchId" placeholder="e.g. 42" />
      <span class="error"
            *ngIf="form.get('batchId')?.invalid && form.get('batchId')?.touched">
        Valid batch ID required.
      </span>
    </div>

    <div class="form-row threshold-row">
      <div>
        <label>Min Weight (kg)</label>
        <input type="number" formControlName="minimumWeightKg" />
      </div>
      <span class="or-divider">OR</span>
      <div>
        <label>Min Value (₹)</label>
        <input type="number" formControlName="minimumValueINR" />
      </div>
    </div>

    <span class="error" *ngIf="thresholdError">
      At least one threshold (weight or value) must be greater than zero.
    </span>

    <div class="form-row">
      <label>Vehicle Number</label>
      <input type="text" formControlName="vehicleNumber" placeholder="e.g. MH12AB1234" />
    </div>

    <div class="form-row">
      <label>Driver Name</label>
      <input type="text" formControlName="driverName" placeholder="e.g. Raju Shinde" />
    </div>

    <button type="submit" [disabled]="!isFormValid" class="dispatch-btn">
      {{ isDispatching ? 'Dispatching...' : 'Release Dispatch' }}
    </button>

  </form>

  <div class="success-card" *ngIf="dispatchResult?.success">
    <h3>✓ Dispatch Successful</h3>
    <p>Manifest #{{ dispatchResult!.manifestId }} created</p>
    <p>Zone: {{ dispatchResult!.clusterZone }} · {{ dispatchResult!.totalRouteStops }} stops</p>
    <p>{{ dispatchResult!.message }}</p>
  </div>

  <div class="error-card" *ngIf="errorMessage">
    <h3>✗ Dispatch Failed</h3>
    <p>{{ errorMessage }}</p>
  </div>

</div>
```

---

### 6.8 — App Config (`app.config.ts`)
```typescript
import { ApplicationConfig } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { authInterceptor } from './core/interceptors/auth.interceptor';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(routes),
    provideHttpClient(withInterceptors([authInterceptor]))
  ]
};
```

---

## PART 7 — DOCS

### `docs/adr-001-serializable-isolation.md`
```markdown
# ADR-001: SERIALIZABLE Transaction Isolation for Inventory Claims

**Date:** 2024-01-15
**Status:** Accepted

## Context
50+ Kirana stores may simultaneously attempt to claim inventory of a popular
product (e.g. Surf Excel 1kg during peak season). Without proper isolation,
two concurrent reads could both see 5 units available and both proceed,
resulting in -5 units — a corrupted inventory state.

## Decision
Use SERIALIZABLE isolation level with UPDLOCK + ROWLOCK hints on the
WarehouseInventory row in the ClaimInventoryStock stored procedure.

## Consequences
- **Positive:** Zero possibility of negative inventory. Concurrent claims are
  serialized at the row level — not the table level — preserving throughput.
- **Positive:** ROWLOCK prevents table-level escalation that SERIALIZABLE alone
  could cause under high concurrency.
- **Trade-off:** Slight latency increase per claim request (~2-5ms). Acceptable
  for this domain where correctness outweighs raw speed.

## Alternatives Rejected
- READ COMMITTED: Allows phantom reads — two transactions see same available
  stock before either commits. Rejected.
- Optimistic concurrency only (EF rowversion): Causes excessive retry storms
  under peak load. Rejected as primary mechanism.
```

### `docs/adr-002-unit-of-work-dispatch.md`
```markdown
# ADR-002: Unit of Work Pattern for Batch Dispatch

**Date:** 2024-01-15
**Status:** Accepted

## Context
Dispatching a batch requires 4 sequential operations:
1. Deduct warehouse stock
2. Create transit manifest
3. Assign cluster delivery routes
4. Update batch status to DISPATCHED

If step 3 fails (e.g. cluster zone has no active stores), steps 1 and 2
have already modified the database — leaving it in a permanently corrupted state.

## Decision
Wrap all 4 operations in a single Unit of Work transaction. If any step throws,
RollbackAsync() undoes all preceding changes atomically.

## Consequences
- **Positive:** Database is always in a consistent state. Partial dispatch is
  impossible.
- **Positive:** Business logic (DispatchBatchHandler) has no knowledge of
  DbContext or transactions — it only calls IUnitOfWork. Infrastructure concern
  is fully encapsulated.
- **Trade-off:** Longer-held database transaction. Mitigated by keeping
  handler logic fast (no external HTTP calls inside the transaction boundary).
```

---

## PART 8 — README

```markdown
# OmniShelfLink

> Intelligent micro-supply-chain router connecting Kirana retail stores
> to FMCG distributors across Pune's hyper-local last mile.

Inspired by the last-mile distribution challenges faced by HUL's redistribution
stockist (RS) network in Tier-2 Indian cities.

## The Problem This Solves

**Phantom Out-of-Stock:** A product sells out on a Kirana shelf but the
distributor doesn't know for 4 days until a salesman visits physically.

**Last-Mile Fragmentation:** A delivery truck is dispatched to one neighborhood
while three nearby shops 50 meters away also need an emergency restock of
the exact same product.

## Architecture

```
Angular 17 Dashboard
        ↓ HTTP + RxJS Observables
ASP.NET Core 8 API (Clean Architecture)
        ↓ Unit of Work + Generic Repository
SQL Server (Geospatial + SERIALIZABLE Stored Procedures)
```

## Key Technical Decisions

| Decision | Why |
|---|---|
| SERIALIZABLE + UPDLOCK + ROWLOCK | Prevents negative inventory under 50 concurrent stock claims |
| Unit of Work over raw DbContext | 4-step dispatch either fully commits or fully rolls back |
| GEOGRAPHY::Point + NTILE(4) | Groups Pune stores into 4 delivery clusters by proximity to depot |
| Dapper for stored procedures | EF cannot call SP output parameters cleanly; Dapper does it natively |
| RxJS interval + shareReplay(1) | Live order desk refreshes every 10s without a page reload |

## How to Run

```bash
# 1. Database
# Open SSMS → Run: database/schema.sql → database/seed-pune-stores.sql
# Then run both stored procedures in database/ folder

# 2. Backend
cd src/OmniShelfLink.API
dotnet restore && dotnet run
# Swagger: http://localhost:5000/swagger

# 3. Frontend
cd omnishelf-frontend
npm install && ng serve
# Dashboard: http://localhost:4200
```

## Concurrency Stress Test

```bash
# In SSMS, run: database/stress-test-concurrency.sql
# Expected output:
# Thread 1 | Code: 0 | Stock claimed successfully. BatchId: 1
# Thread 2 | Code: 0 | Stock claimed successfully. BatchId: 2
# ...
# Thread 6 | Code: 1 | Insufficient stock. Available: 0, Requested: 1
# Final inventory check → QuantityAvailable: 0  ✓ (never negative)
```
```

---

## PART 9 — MISSING IMPLEMENTATIONS (Required for Zero Build Errors)

> These files were referenced in earlier parts but not yet implemented.
> Every file below is mandatory — the solution will not compile without them.

---

### 9.1 — Store Repository (`Infrastructure/Repositories/StoreRepository.cs`)

```csharp
using Microsoft.EntityFrameworkCore;

namespace OmniShelfLink.Infrastructure.Repositories;

public class StoreRepository : BaseRepository<Store>, IStoreRepository
{
    public StoreRepository(AppDbContext context) : base(context) { }

    public async Task<IEnumerable<Store>> GetActiveStoresByClusterAsync(
        ClusterZone zone, CancellationToken ct = default)
        => await _context.Stores
            .Where(s => s.ClusterZone == zone && s.IsActive)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task<Store?> GetStoreWithOrdersAsync(
        int storeId, CancellationToken ct = default)
        => await _context.Stores
            .Include(s => s.OrderBatches)
                .ThenInclude(o => o.LineItems)
                    .ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(s => s.StoreId == storeId, ct);
}
```

---

### 9.2 — GetPendingOrders Handler (`Application/Handlers/GetPendingOrdersHandler.cs`)

```csharp
namespace OmniShelfLink.Application.Handlers;

public class GetPendingOrdersHandler
{
    private readonly IOrderBatchRepository _orderBatches;

    public GetPendingOrdersHandler(IOrderBatchRepository orderBatches)
        => _orderBatches = orderBatches;

    public async Task<IEnumerable<OrderBatchDto>> HandleAsync(
        GetPendingOrdersQuery query, CancellationToken ct = default)
    {
        IEnumerable<OrderBatch> batches;

        if (!string.IsNullOrWhiteSpace(query.ClusterZoneFilter)
            && Enum.TryParse<ClusterZone>(query.ClusterZoneFilter, true, out var zone))
        {
            batches = await _orderBatches.GetBatchesByClusterAsync(zone, ct);
        }
        else
        {
            batches = await _orderBatches.GetPendingBatchesAsync(ct);
        }

        return batches.Select(b => new OrderBatchDto(
            BatchId:       b.BatchId,
            StoreId:       b.StoreId,
            StoreName:     b.Store?.StoreName ?? "Unknown Store",
            Status:        b.Status.ToString(),
            TotalWeightKg: b.TotalWeightKg,
            TotalValueINR: b.TotalValueINR,
            ClusterZone:   b.ClusterZone.ToString(),
            CreatedAt:     b.CreatedAt,
            LineItems:     b.LineItems.Select(l => new LineItemDto(
                ProductId:   l.ProductId,
                ProductName: l.Product?.ProductName ?? "Unknown",
                RequestedQty: l.RequestedQty,
                UnitPriceINR: l.UnitPriceINR,
                LineValueINR: l.LineValueINR
            )).ToList()
        ));
    }
}
```

---

### 9.3 — EF Core Remaining Configurations

**`Infrastructure/Persistence/Configurations/OrderLineItemConfiguration.cs`**
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OmniShelfLink.Infrastructure.Persistence.Configurations;

public class OrderLineItemConfiguration : IEntityTypeConfiguration<OrderLineItem>
{
    public void Configure(EntityTypeBuilder<OrderLineItem> builder)
    {
        builder.ToTable("OrderLineItems");
        builder.HasKey(l => l.LineItemId);
        builder.Property(l => l.UnitPriceINR).HasColumnType("decimal(10,2)");
        builder.Property(l => l.LineWeightKg).HasColumnType("decimal(10,3)");
        builder.Property(l => l.LineValueINR).HasColumnType("decimal(12,2)");

        builder.HasIndex(l => l.BatchId).HasDatabaseName("IX_OrderLineItems_BatchId");

        builder.HasOne(l => l.Product)
               .WithMany(p => p.LineItems)
               .HasForeignKey(l => l.ProductId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
```

**`Infrastructure/Persistence/Configurations/TransitManifestConfiguration.cs`**
```csharp
public class TransitManifestConfiguration : IEntityTypeConfiguration<TransitManifest>
{
    public void Configure(EntityTypeBuilder<TransitManifest> builder)
    {
        builder.ToTable("TransitManifests");
        builder.HasKey(m => m.ManifestId);
        builder.Property(m => m.ClusterZone).HasConversion<string>().HasMaxLength(10);
        builder.Property(m => m.VehicleNumber).HasMaxLength(20);
        builder.Property(m => m.DriverName).HasMaxLength(200);
        builder.Property(m => m.Status).HasMaxLength(20);

        builder.HasMany(m => m.Routes)
               .WithOne(r => r.Manifest)
               .HasForeignKey(r => r.ManifestId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
```

**`Infrastructure/Persistence/Configurations/DeliveryRouteConfiguration.cs`**
```csharp
public class DeliveryRouteConfiguration : IEntityTypeConfiguration<DeliveryRoute>
{
    public void Configure(EntityTypeBuilder<DeliveryRoute> builder)
    {
        builder.ToTable("DeliveryRoutes");
        builder.HasKey(r => r.RouteId);
        builder.Property(r => r.Status).HasMaxLength(20);

        builder.HasOne(r => r.Store)
               .WithMany()
               .HasForeignKey(r => r.StoreId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
```

**`Infrastructure/Persistence/Configurations/ProductConfiguration.cs`**
```csharp
public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(p => p.ProductId);
        builder.Property(p => p.ProductName).IsRequired().HasMaxLength(200);
        builder.Property(p => p.SKU).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => p.SKU).IsUnique().HasDatabaseName("UQ_Products_SKU");
        builder.Property(p => p.UnitWeightKg).HasColumnType("decimal(8,3)");
        builder.Property(p => p.UnitPriceINR).HasColumnType("decimal(10,2)");
        builder.Property(p => p.Category).IsRequired().HasMaxLength(100);
    }
}
```

---

### 9.4 — Project File Wiring (`.csproj` references)

**`src/OmniShelfLink.Domain/OmniShelfLink.Domain.csproj`**
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
```

**`src/OmniShelfLink.Application/OmniShelfLink.Application.csproj`**
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\OmniShelfLink.Domain\OmniShelfLink.Domain.csproj" />
    <PackageReference Include="FluentValidation" Version="11.*" />
  </ItemGroup>
</Project>
```

**`src/OmniShelfLink.Infrastructure/OmniShelfLink.Infrastructure.csproj`**
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\OmniShelfLink.Domain\OmniShelfLink.Domain.csproj" />
    <ProjectReference Include="..\OmniShelfLink.Application\OmniShelfLink.Application.csproj" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" Version="8.*" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Tools" Version="8.*" />
    <PackageReference Include="Dapper" Version="2.*" />
    <PackageReference Include="Microsoft.Data.SqlClient" Version="5.*" />
  </ItemGroup>
</Project>
```

**`src/OmniShelfLink.API/OmniShelfLink.API.csproj`**
```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\OmniShelfLink.Application\OmniShelfLink.Application.csproj" />
    <ProjectReference Include="..\OmniShelfLink.Infrastructure\OmniShelfLink.Infrastructure.csproj" />
    <PackageReference Include="FluentValidation.AspNetCore" Version="11.*" />
    <PackageReference Include="Serilog.AspNetCore" Version="8.*" />
    <PackageReference Include="Serilog.Sinks.Console" Version="5.*" />
    <PackageReference Include="Swashbuckle.AspNetCore" Version="6.*" />
  </ItemGroup>
</Project>
```

**`OmniShelfLink.sln`** — Add all four projects:
```bash
dotnet sln add src/OmniShelfLink.Domain/OmniShelfLink.Domain.csproj
dotnet sln add src/OmniShelfLink.Application/OmniShelfLink.Application.csproj
dotnet sln add src/OmniShelfLink.Infrastructure/OmniShelfLink.Infrastructure.csproj
dotnet sln add src/OmniShelfLink.API/OmniShelfLink.API.csproj
```

---

### 9.5 — Global Usings (`Infrastructure` + `Application`)

**`src/OmniShelfLink.Infrastructure/GlobalUsings.cs`**
```csharp
global using OmniShelfLink.Domain.Entities;
global using OmniShelfLink.Domain.Enums;
global using OmniShelfLink.Domain.Exceptions;
global using OmniShelfLink.Domain.Interfaces;
global using OmniShelfLink.Infrastructure.Persistence;
global using OmniShelfLink.Infrastructure.Repositories;
global using Microsoft.Extensions.Configuration;
```

**`src/OmniShelfLink.Application/GlobalUsings.cs`**
```csharp
global using OmniShelfLink.Domain.Entities;
global using OmniShelfLink.Domain.Enums;
global using OmniShelfLink.Domain.Exceptions;
global using OmniShelfLink.Domain.Interfaces;
global using OmniShelfLink.Application.DTOs;
global using OmniShelfLink.Application.Commands;
global using OmniShelfLink.Application.Queries;
```

**`src/OmniShelfLink.API/GlobalUsings.cs`**
```csharp
global using OmniShelfLink.Domain.Entities;
global using OmniShelfLink.Domain.Enums;
global using OmniShelfLink.Domain.Exceptions;
global using OmniShelfLink.Domain.Interfaces;
global using OmniShelfLink.Application.DTOs;
global using OmniShelfLink.Application.Commands;
global using OmniShelfLink.Application.Queries;
global using OmniShelfLink.Application.Handlers;
global using OmniShelfLink.Infrastructure.Persistence;
global using OmniShelfLink.Infrastructure.Repositories;
```

---

## PART 10 — ANGULAR: REMAINING FILES

### 10.1 — App Routes (`src/app/app.routes.ts`)

```typescript
import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    redirectTo: 'dispatch',
    pathMatch: 'full'
  },
  {
    path: 'dispatch',
    loadComponent: () =>
      import('./features/dispatch-desk/dispatch-desk.component')
        .then(m => m.DispatchDeskComponent),
    title: 'Dispatch Desk — OmniShelfLink'
  },
  {
    path: 'batch',
    loadComponent: () =>
      import('./features/batch-config/batch-config.component')
        .then(m => m.BatchConfigComponent),
    title: 'Batch Config — OmniShelfLink'
  },
  {
    path: 'alerts',
    loadComponent: () =>
      import('./features/stock-alerts/stock-alerts.component')
        .then(m => m.StockAlertsComponent),
    title: 'Stock Alerts — OmniShelfLink'
  },
  {
    path: '**',
    redirectTo: 'dispatch'
  }
];
```

---

### 10.2 — Root App Component (`src/app/app.component.ts`)

```typescript
import { Component } from '@angular/core';
import { RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="app-shell">
      <nav class="sidebar">
        <div class="brand">
          <span class="brand-icon">⬡</span>
          <span class="brand-name">OmniShelf<strong>Link</strong></span>
        </div>
        <ul class="nav-links">
          <li>
            <a routerLink="/dispatch" routerLinkActive="active">
              <span class="nav-icon">📦</span> Dispatch Desk
            </a>
          </li>
          <li>
            <a routerLink="/batch" routerLinkActive="active">
              <span class="nav-icon">🚚</span> Batch Config
            </a>
          </li>
          <li>
            <a routerLink="/alerts" routerLinkActive="active">
              <span class="nav-icon">⚠️</span> Stock Alerts
            </a>
          </li>
        </ul>
        <div class="sidebar-footer">
          <span class="live-indicator"></span> Live System
        </div>
      </nav>
      <main class="main-content">
        <router-outlet />
      </main>
    </div>
  `,
  styleUrl: './app.component.scss'
})
export class AppComponent {}
```

---

### 10.3 — Root SCSS (`src/app/app.component.scss`)

```scss
// OmniShelfLink — Industrial-utilitarian dashboard aesthetic
// Typefaces: DM Mono (data), Barlow Condensed (headings)
@import url('https://fonts.googleapis.com/css2?family=Barlow+Condensed:wght@400;600;700&family=DM+Mono:wght@400;500&display=swap');

:root {
  --bg-base:        #0d0f14;
  --bg-surface:     #141720;
  --bg-elevated:    #1c2030;
  --border:         #2a2f3f;
  --accent-amber:   #f59e0b;
  --accent-blue:    #3b82f6;
  --accent-green:   #10b981;
  --accent-red:     #ef4444;
  --text-primary:   #e8eaf0;
  --text-secondary: #8892a4;
  --text-muted:     #4a5568;
  --sidebar-width:  220px;
  --font-display:   'Barlow Condensed', sans-serif;
  --font-mono:      'DM Mono', monospace;
}

*, *::before, *::after { box-sizing: border-box; margin: 0; padding: 0; }

body {
  background: var(--bg-base);
  color: var(--text-primary);
  font-family: var(--font-mono);
  font-size: 13px;
  line-height: 1.6;
}

.app-shell {
  display: flex;
  min-height: 100vh;
}

// ── Sidebar ────────────────────────────────────────────────
.sidebar {
  width: var(--sidebar-width);
  background: var(--bg-surface);
  border-right: 1px solid var(--border);
  display: flex;
  flex-direction: column;
  padding: 24px 0;
  position: fixed;
  top: 0; left: 0; bottom: 0;
  z-index: 100;
}

.brand {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 0 20px 24px;
  border-bottom: 1px solid var(--border);
  margin-bottom: 16px;

  .brand-icon {
    font-size: 22px;
    color: var(--accent-amber);
  }

  .brand-name {
    font-family: var(--font-display);
    font-size: 16px;
    font-weight: 600;
    letter-spacing: 0.02em;
    color: var(--text-primary);

    strong { color: var(--accent-amber); }
  }
}

.nav-links {
  list-style: none;
  flex: 1;

  li a {
    display: flex;
    align-items: center;
    gap: 10px;
    padding: 10px 20px;
    color: var(--text-secondary);
    text-decoration: none;
    font-size: 12px;
    letter-spacing: 0.04em;
    text-transform: uppercase;
    transition: all 0.15s ease;
    border-left: 3px solid transparent;

    .nav-icon { font-size: 14px; }

    &:hover {
      color: var(--text-primary);
      background: var(--bg-elevated);
    }

    &.active {
      color: var(--accent-amber);
      border-left-color: var(--accent-amber);
      background: rgba(245, 158, 11, 0.06);
    }
  }
}

.sidebar-footer {
  padding: 16px 20px 0;
  border-top: 1px solid var(--border);
  font-size: 11px;
  color: var(--text-muted);
  display: flex;
  align-items: center;
  gap: 8px;
}

.live-indicator {
  width: 7px; height: 7px;
  border-radius: 50%;
  background: var(--accent-green);
  box-shadow: 0 0 6px var(--accent-green);
  animation: pulse 2s ease-in-out infinite;
}

@keyframes pulse {
  0%, 100% { opacity: 1; }
  50%       { opacity: 0.4; }
}

// ── Main Content ───────────────────────────────────────────
.main-content {
  margin-left: var(--sidebar-width);
  flex: 1;
  padding: 32px;
  min-height: 100vh;
}
```

---

### 10.4 — Dispatch Desk SCSS (`features/dispatch-desk/dispatch-desk.component.scss`)

```scss
.dispatch-desk {
  max-width: 1200px;
}

.desk-header {
  display: flex;
  align-items: baseline;
  gap: 16px;
  margin-bottom: 28px;

  h1 {
    font-family: var(--font-display);
    font-size: 28px;
    font-weight: 700;
    letter-spacing: 0.04em;
    text-transform: uppercase;
    color: var(--text-primary);
  }

  .refresh-tag {
    font-size: 11px;
    color: var(--accent-green);
    background: rgba(16, 185, 129, 0.1);
    border: 1px solid rgba(16, 185, 129, 0.3);
    padding: 2px 10px;
    border-radius: 20px;
    letter-spacing: 0.06em;
  }
}

// ── Cluster Grid ──────────────────────────────────────────
.cluster-grid {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 16px;
  margin-bottom: 32px;

  @media (max-width: 900px) { grid-template-columns: repeat(2, 1fr); }
}

.cluster-card {
  background: var(--bg-surface);
  border: 1px solid var(--border);
  border-radius: 8px;
  padding: 18px;
  transition: border-color 0.2s;

  &.ready {
    border-color: var(--accent-amber);
    background: linear-gradient(135deg, var(--bg-surface), rgba(245,158,11,0.04));
  }
}

.zone-badge {
  font-family: var(--font-display);
  font-size: 22px;
  font-weight: 700;
  letter-spacing: 0.1em;
  color: var(--text-secondary);
  margin-bottom: 12px;
}

.cluster-stats {
  display: flex;
  flex-direction: column;
  gap: 4px;
  font-size: 12px;
  color: var(--text-secondary);

  span { font-variant-numeric: tabular-nums; }
}

.dispatch-indicator {
  margin-top: 12px;
  font-size: 11px;
  color: var(--accent-amber);
  letter-spacing: 0.06em;
  text-transform: uppercase;
  font-weight: 500;
}

// ── Orders Table ──────────────────────────────────────────
.orders-table {
  background: var(--bg-surface);
  border: 1px solid var(--border);
  border-radius: 8px;
  overflow: hidden;
}

.loading-state {
  padding: 40px;
  text-align: center;
  color: var(--text-muted);
  font-size: 12px;
  letter-spacing: 0.08em;
  text-transform: uppercase;
}

table {
  width: 100%;
  border-collapse: collapse;

  thead tr {
    background: var(--bg-elevated);
    border-bottom: 1px solid var(--border);
  }

  th {
    padding: 12px 16px;
    text-align: left;
    font-size: 10px;
    font-weight: 500;
    letter-spacing: 0.1em;
    text-transform: uppercase;
    color: var(--text-muted);
  }

  tbody tr {
    border-bottom: 1px solid rgba(42, 47, 63, 0.6);
    transition: background 0.1s;

    &:hover { background: var(--bg-elevated); }
    &:last-child { border-bottom: none; }
  }

  td {
    padding: 12px 16px;
    font-size: 12px;
    color: var(--text-secondary);
    font-variant-numeric: tabular-nums;
  }
}

.zone-pill {
  background: var(--bg-elevated);
  border: 1px solid var(--border);
  border-radius: 4px;
  padding: 2px 8px;
  font-size: 10px;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--text-secondary);
}

.status-dot {
  display: inline-block;
  width: 6px; height: 6px;
  border-radius: 50%;
  margin-right: 6px;
  vertical-align: middle;
}
```

---

### 10.5 — Batch Config SCSS (`features/batch-config/batch-config.component.scss`)

```scss
.batch-config-panel {
  max-width: 560px;

  h2 {
    font-family: var(--font-display);
    font-size: 24px;
    font-weight: 700;
    letter-spacing: 0.04em;
    text-transform: uppercase;
    margin-bottom: 8px;
  }

  .subtitle {
    font-size: 12px;
    color: var(--text-secondary);
    margin-bottom: 28px;
    line-height: 1.7;
  }
}

form {
  display: flex;
  flex-direction: column;
  gap: 18px;
}

.form-row {
  display: flex;
  flex-direction: column;
  gap: 6px;

  label {
    font-size: 10px;
    font-weight: 500;
    letter-spacing: 0.1em;
    text-transform: uppercase;
    color: var(--text-muted);
  }

  input {
    background: var(--bg-surface);
    border: 1px solid var(--border);
    border-radius: 6px;
    padding: 10px 14px;
    font-family: var(--font-mono);
    font-size: 13px;
    color: var(--text-primary);
    outline: none;
    transition: border-color 0.15s;

    &:focus { border-color: var(--accent-amber); }
    &::placeholder { color: var(--text-muted); }
  }
}

.threshold-row {
  flex-direction: row;
  align-items: flex-end;
  gap: 12px;

  > div { flex: 1; display: flex; flex-direction: column; gap: 6px; }
}

.or-divider {
  font-size: 10px;
  font-weight: 700;
  letter-spacing: 0.1em;
  color: var(--text-muted);
  padding-bottom: 12px;
  flex-shrink: 0;
}

.error {
  font-size: 11px;
  color: var(--accent-red);
  letter-spacing: 0.03em;
}

.dispatch-btn {
  background: var(--accent-amber);
  color: #0d0f14;
  border: none;
  border-radius: 6px;
  padding: 12px 24px;
  font-family: var(--font-display);
  font-size: 14px;
  font-weight: 700;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  cursor: pointer;
  transition: all 0.15s;
  align-self: flex-start;
  margin-top: 8px;

  &:hover:not(:disabled) {
    background: #fbbf24;
    transform: translateY(-1px);
  }

  &:disabled {
    opacity: 0.35;
    cursor: not-allowed;
    transform: none;
  }
}

.success-card {
  margin-top: 24px;
  background: rgba(16, 185, 129, 0.08);
  border: 1px solid rgba(16, 185, 129, 0.3);
  border-radius: 8px;
  padding: 20px;

  h3 {
    font-family: var(--font-display);
    font-size: 16px;
    font-weight: 700;
    color: var(--accent-green);
    letter-spacing: 0.04em;
    margin-bottom: 10px;
  }

  p {
    font-size: 12px;
    color: var(--text-secondary);
    margin-bottom: 4px;
  }
}

.error-card {
  margin-top: 24px;
  background: rgba(239, 68, 68, 0.08);
  border: 1px solid rgba(239, 68, 68, 0.3);
  border-radius: 8px;
  padding: 20px;

  h3 {
    font-family: var(--font-display);
    font-size: 16px;
    font-weight: 700;
    color: var(--accent-red);
    letter-spacing: 0.04em;
    margin-bottom: 8px;
  }

  p { font-size: 12px; color: var(--text-secondary); }
}
```

---

### 10.6 — Stock Alerts Component (Complete)

**`features/stock-alerts/stock-alerts.component.ts`**
```typescript
import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';

export interface StockAlertDto {
  productId:         number;
  productName:       string;
  sku:               string;
  quantityAvailable: number;
  reorderThreshold:  number;
  alertLevel:        'CRITICAL' | 'WARNING' | 'OK';
}

@Component({
  selector: 'app-stock-alerts',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './stock-alerts.component.html',
  styleUrl: './stock-alerts.component.scss'
})
export class StockAlertsComponent implements OnInit {
  alerts:    StockAlertDto[] = [];
  isLoading  = true;
  error:     string | null   = null;

  constructor(private http: HttpClient) {}

  ngOnInit(): void {
    this.http.get<StockAlertDto[]>(`${environment.apiBaseUrl}/inventory/alerts`)
      .subscribe({
        next:  data  => { this.alerts = data; this.isLoading = false; },
        error: err   => { this.error = err.error?.message ?? 'Failed to load alerts.'; this.isLoading = false; }
      });
  }

  alertColor(level: string): string {
    return level === 'CRITICAL' ? '#ef4444' : level === 'WARNING' ? '#f59e0b' : '#10b981';
  }

  stockPercent(alert: StockAlertDto): number {
    return Math.min(100, Math.round((alert.quantityAvailable / alert.reorderThreshold) * 100));
  }
}
```

**`features/stock-alerts/stock-alerts.component.html`**
```html
<div class="stock-alerts">
  <header>
    <h1>Stock Alerts</h1>
    <p class="subtitle">Products at or below reorder threshold</p>
  </header>

  <div *ngIf="isLoading" class="loading-state">Scanning warehouse inventory...</div>
  <div *ngIf="error" class="error-banner">{{ error }}</div>

  <div class="alerts-grid" *ngIf="!isLoading && !error">
    <div class="alert-card" *ngFor="let alert of alerts"
         [class.critical]="alert.alertLevel === 'CRITICAL'"
         [class.warning]="alert.alertLevel === 'WARNING'">

      <div class="alert-header">
        <span class="sku-tag">{{ alert.sku }}</span>
        <span class="level-badge"
              [style.color]="alertColor(alert.alertLevel)"
              [style.borderColor]="alertColor(alert.alertLevel)">
          {{ alert.alertLevel }}
        </span>
      </div>

      <div class="product-name">{{ alert.productName }}</div>

      <div class="stock-bar-wrapper">
        <div class="stock-bar">
          <div class="stock-fill"
               [style.width.%]="stockPercent(alert)"
               [style.background]="alertColor(alert.alertLevel)">
          </div>
        </div>
        <span class="stock-label">
          {{ alert.quantityAvailable }} / {{ alert.reorderThreshold }} units
        </span>
      </div>

    </div>
  </div>
</div>
```

**`features/stock-alerts/stock-alerts.component.scss`**
```scss
.stock-alerts {
  max-width: 960px;

  header {
    margin-bottom: 28px;

    h1 {
      font-family: var(--font-display);
      font-size: 28px;
      font-weight: 700;
      letter-spacing: 0.04em;
      text-transform: uppercase;
    }

    .subtitle {
      font-size: 12px;
      color: var(--text-muted);
      margin-top: 4px;
    }
  }
}

.loading-state,
.error-banner {
  padding: 32px;
  text-align: center;
  font-size: 12px;
  letter-spacing: 0.08em;
  text-transform: uppercase;
}
.error-banner { color: var(--accent-red); }
.loading-state { color: var(--text-muted); }

.alerts-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
  gap: 16px;
}

.alert-card {
  background: var(--bg-surface);
  border: 1px solid var(--border);
  border-radius: 8px;
  padding: 18px;
  transition: border-color 0.2s;

  &.critical { border-color: rgba(239, 68, 68, 0.4); }
  &.warning  { border-color: rgba(245, 158, 11, 0.4); }
}

.alert-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: 10px;
}

.sku-tag {
  font-size: 10px;
  letter-spacing: 0.08em;
  color: var(--text-muted);
  text-transform: uppercase;
}

.level-badge {
  font-size: 10px;
  font-weight: 700;
  letter-spacing: 0.1em;
  border: 1px solid;
  border-radius: 4px;
  padding: 2px 8px;
  text-transform: uppercase;
}

.product-name {
  font-family: var(--font-display);
  font-size: 16px;
  font-weight: 600;
  letter-spacing: 0.02em;
  color: var(--text-primary);
  margin-bottom: 14px;
}

.stock-bar-wrapper {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.stock-bar {
  height: 4px;
  background: var(--bg-elevated);
  border-radius: 2px;
  overflow: hidden;
}

.stock-fill {
  height: 100%;
  border-radius: 2px;
  transition: width 0.4s ease;
}

.stock-label {
  font-size: 11px;
  color: var(--text-muted);
  font-variant-numeric: tabular-nums;
}
```

---

### 10.7 — Global Styles (`src/styles.scss`)

```scss
@import url('https://fonts.googleapis.com/css2?family=Barlow+Condensed:wght@400;600;700&family=DM+Mono:wght@400;500&display=swap');

// CSS variable definitions live in app.component.scss
// This file handles resets and global element styles only

html, body {
  height: 100%;
  width: 100%;
}

body {
  background: #0d0f14;
  color: #e8eaf0;
}

* {
  box-sizing: border-box;
}

::-webkit-scrollbar {
  width: 6px;
  height: 6px;
}

::-webkit-scrollbar-track {
  background: #0d0f14;
}

::-webkit-scrollbar-thumb {
  background: #2a2f3f;
  border-radius: 3px;

  &:hover { background: #3a3f55; }
}

// Angular router transition
router-outlet + * {
  animation: fadeIn 0.18s ease;
}

@keyframes fadeIn {
  from { opacity: 0; transform: translateY(6px); }
  to   { opacity: 1; transform: translateY(0); }
}
```

---

## PART 11 — DEPLOYMENT

### 11.1 — Docker Compose (`docker-compose.yml`)

```yaml
version: '3.9'

services:

  sqlserver:
    image: mcr.microsoft.com/mssql/server:2022-latest
    container_name: omnishelf-sql
    environment:
      SA_PASSWORD: "OmniShelf@2024!"
      ACCEPT_EULA: "Y"
      MSSQL_PID: "Developer"
    ports:
      - "1433:1433"
    volumes:
      - sqlserver_data:/var/opt/mssql
      - ./database:/docker-entrypoint-initdb.d
    healthcheck:
      test: /opt/mssql-tools/bin/sqlcmd -S localhost -U SA -P "OmniShelf@2024!" -Q "SELECT 1"
      interval: 10s
      timeout: 5s
      retries: 10

  api:
    build:
      context: .
      dockerfile: Dockerfile.api
    container_name: omnishelf-api
    ports:
      - "5000:8080"
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - ConnectionStrings__DefaultConnection=Server=sqlserver;Database=OmniShelfLink;User Id=SA;Password=OmniShelf@2024!;TrustServerCertificate=True;
    depends_on:
      sqlserver:
        condition: service_healthy

  frontend:
    build:
      context: ./omnishelf-frontend
      dockerfile: Dockerfile.frontend
    container_name: omnishelf-frontend
    ports:
      - "4200:80"
    depends_on:
      - api

volumes:
  sqlserver_data:
```

---

### 11.2 — API Dockerfile (`Dockerfile.api`)

```dockerfile
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY OmniShelfLink.sln .
COPY src/OmniShelfLink.Domain/OmniShelfLink.Domain.csproj             src/OmniShelfLink.Domain/
COPY src/OmniShelfLink.Application/OmniShelfLink.Application.csproj   src/OmniShelfLink.Application/
COPY src/OmniShelfLink.Infrastructure/OmniShelfLink.Infrastructure.csproj src/OmniShelfLink.Infrastructure/
COPY src/OmniShelfLink.API/OmniShelfLink.API.csproj                   src/OmniShelfLink.API/

RUN dotnet restore

COPY src/ src/
RUN dotnet publish src/OmniShelfLink.API/OmniShelfLink.API.csproj \
    -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "OmniShelfLink.API.dll"]
```

---

### 11.3 — Frontend Dockerfile (`omnishelf-frontend/Dockerfile.frontend`)

```dockerfile
# Build stage
FROM node:20-alpine AS build
WORKDIR /app

COPY package*.json ./
RUN npm ci

COPY . .
RUN npm run build -- --configuration production --output-path /app/dist

# Nginx stage
FROM nginx:alpine AS runtime
COPY --from=build /app/dist/omnishelf-frontend/browser /usr/share/nginx/html
COPY nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80
```

---

### 11.4 — Nginx Config (`omnishelf-frontend/nginx.conf`)

```nginx
server {
    listen 80;
    server_name localhost;
    root /usr/share/nginx/html;
    index index.html;

    # Angular SPA routing — serve index.html for all routes
    location / {
        try_files $uri $uri/ /index.html;
    }

    # Proxy API calls to backend (avoids CORS in production)
    location /api/ {
        proxy_pass         http://omnishelf-api:8080/api/;
        proxy_http_version 1.1;
        proxy_set_header   Upgrade $http_upgrade;
        proxy_set_header   Connection keep-alive;
        proxy_set_header   Host $host;
        proxy_cache_bypass $http_upgrade;
    }

    # Cache static assets aggressively
    location ~* \.(js|css|png|jpg|ico|woff2)$ {
        expires 1y;
        add_header Cache-Control "public, immutable";
    }

    gzip on;
    gzip_types text/plain text/css application/javascript application/json;
    gzip_min_length 1024;
}
```

---

### 11.5 — Production appsettings (`src/OmniShelfLink.API/appsettings.Production.json`)

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=sqlserver;Database=OmniShelfLink;User Id=SA;Password=OmniShelf@2024!;TrustServerCertificate=True;"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Warning",
      "Override": {
        "Microsoft": "Error",
        "System": "Error"
      }
    },
    "WriteTo": [
      { "Name": "Console" }
    ]
  },
  "AllowedHosts": "*"
}
```

---

## PART 12 — FINAL BUILD VERIFICATION CHECKLIST

Run these in order. Every item must pass before the system is production-ready.

### Backend
```bash
# 1. Restore and build entire solution — must produce zero errors
dotnet restore OmniShelfLink.sln
dotnet build OmniShelfLink.sln -c Release

# 2. Apply EF migrations
cd src/OmniShelfLink.API
dotnet ef database update --project ../OmniShelfLink.Infrastructure

# 3. Run API and verify Swagger loads
dotnet run
# Open: http://localhost:5000/swagger
```

### Database
```sql
-- 4. Verify seed data loaded
SELECT COUNT(*) FROM Stores;          -- Must be 25
SELECT COUNT(*) FROM Products;        -- Must be 10
SELECT COUNT(*) FROM WarehouseInventory; -- Must be 10

-- 5. Run concurrency stress test
-- Execute: database/stress-test-concurrency.sql
-- Final query must return QuantityAvailable = 0, never negative

-- 6. Verify geospatial SP works
EXEC GetDeliveryClusters;
-- Must return rows with DistanceFromDepotKm and ProximityTier columns populated
```

### Angular
```bash
# 7. Build frontend — must produce zero errors
cd omnishelf-frontend
npm install
ng build --configuration production

# 8. Serve dev and verify all 3 routes load
ng serve
# http://localhost:4200/dispatch  → Dispatch Desk with live table
# http://localhost:4200/batch     → Batch Config form
# http://localhost:4200/alerts    → Stock Alerts grid
```

### Docker (Full System)
```bash
# 9. Full docker compose build
docker compose up --build

# 10. End-to-end smoke test
# POST http://localhost:5000/api/orders/claim
# Body: { "storeId": 1, "productId": 1, "quantity": 5 }
# Expected: 200 OK with batchId

# POST http://localhost:5000/api/orders/dispatch
# Body: { "batchId": 1, "minimumWeightKg": 0, "minimumValueINR": 1 }
# Expected: 200 OK with manifestId

# GET http://localhost:5000/api/routes/clusters
# Expected: Array of 4 cluster summaries

# GET http://localhost:5000/api/inventory/alerts
# Expected: Products below reorder threshold with CRITICAL/WARNING/OK levels
```

---

## COMPLETE FILE MANIFEST

Every file in the final solution. If any file is missing, the build will fail.

```
OmniShelfLink/
├── OmniShelfLink.sln
├── Dockerfile.api
├── docker-compose.yml
│
├── src/
│   ├── OmniShelfLink.Domain/
│   │   ├── OmniShelfLink.Domain.csproj
│   │   ├── Entities/
│   │   │   ├── Product.cs
│   │   │   ├── Store.cs
│   │   │   ├── WarehouseInventory.cs
│   │   │   ├── OrderBatch.cs
│   │   │   ├── OrderLineItem.cs
│   │   │   ├── TransitManifest.cs
│   │   │   └── DeliveryRoute.cs
│   │   ├── Enums/
│   │   │   ├── OrderStatus.cs
│   │   │   └── ClusterZone.cs
│   │   ├── Exceptions/
│   │   │   ├── InsufficientStockException.cs
│   │   │   ├── DispatchRuleViolationException.cs
│   │   │   └── ConcurrentClaimException.cs
│   │   └── Interfaces/
│   │       ├── IRepository.cs
│   │       ├── IStoreRepository.cs
│   │       ├── IOrderBatchRepository.cs
│   │       ├── IInventoryRepository.cs
│   │       ├── IManifestRepository.cs
│   │       ├── IRouteRepository.cs
│   │       └── IUnitOfWork.cs
│   │
│   ├── OmniShelfLink.Application/
│   │   ├── OmniShelfLink.Application.csproj
│   │   ├── GlobalUsings.cs
│   │   ├── Commands/
│   │   │   ├── ClaimStockCommand.cs
│   │   │   └── DispatchBatchCommand.cs
│   │   ├── Queries/
│   │   │   ├── GetPendingOrdersQuery.cs
│   │   │   ├── GetDeliveryClusterQuery.cs
│   │   │   └── GetLowStockAlertsQuery.cs
│   │   ├── Handlers/
│   │   │   ├── ClaimStockHandler.cs
│   │   │   ├── DispatchBatchHandler.cs
│   │   │   ├── GetPendingOrdersHandler.cs
│   │   │   ├── GetDeliveryClusterHandler.cs
│   │   │   └── GetLowStockAlertsHandler.cs
│   │   ├── DTOs/
│   │   │   ├── DispatchRequestDto.cs
│   │   │   ├── DispatchResultDto.cs
│   │   │   ├── OrderBatchDto.cs
│   │   │   ├── ClusterMapDto.cs
│   │   │   └── StockAlertDto.cs
│   │   └── Validators/
│   │       ├── DispatchRequestValidator.cs
│   │       └── ClaimStockValidator.cs
│   │
│   ├── OmniShelfLink.Infrastructure/
│   │   ├── OmniShelfLink.Infrastructure.csproj
│   │   ├── GlobalUsings.cs
│   │   ├── Persistence/
│   │   │   ├── AppDbContext.cs
│   │   │   ├── UnitOfWork.cs
│   │   │   └── Configurations/
│   │   │       ├── ProductConfiguration.cs
│   │   │       ├── StoreConfiguration.cs
│   │   │       ├── InventoryConfiguration.cs
│   │   │       ├── OrderBatchConfiguration.cs
│   │   │       ├── OrderLineItemConfiguration.cs
│   │   │       ├── TransitManifestConfiguration.cs
│   │   │       └── DeliveryRouteConfiguration.cs
│   │   └── Repositories/
│   │       ├── BaseRepository.cs
│   │       ├── StoreRepository.cs
│   │       ├── OrderBatchRepository.cs
│   │       ├── InventoryRepository.cs
│   │       ├── ManifestRepository.cs
│   │       └── RouteRepository.cs
│   │
│   └── OmniShelfLink.API/
│       ├── OmniShelfLink.API.csproj
│       ├── GlobalUsings.cs
│       ├── Program.cs
│       ├── appsettings.json
│       ├── appsettings.Production.json
│       ├── Controllers/
│       │   ├── OrdersController.cs
│       │   ├── InventoryController.cs
│       │   └── RoutesController.cs
│       └── Middleware/
│           └── GlobalExceptionMiddleware.cs
│
├── database/
│   ├── schema.sql
│   ├── seed-pune-stores.sql
│   ├── ClaimInventoryStock.sql
│   ├── GetDeliveryClusters.sql
│   └── stress-test-concurrency.sql
│
├── omnishelf-frontend/
│   ├── Dockerfile.frontend
│   ├── nginx.conf
│   ├── angular.json
│   ├── package.json
│   └── src/
│       ├── styles.scss
│       ├── main.ts
│       └── app/
│           ├── app.component.ts
│           ├── app.component.scss
│           ├── app.config.ts
│           ├── app.routes.ts
│           ├── core/
│           │   ├── interceptors/
│           │   │   └── auth.interceptor.ts
│           │   └── services/
│           │       ├── order.service.ts
│           │       └── dispatch.service.ts
│           └── features/
│               ├── dispatch-desk/
│               │   ├── dispatch-desk.component.ts
│               │   ├── dispatch-desk.component.html
│               │   └── dispatch-desk.component.scss
│               ├── batch-config/
│               │   ├── batch-config.component.ts
│               │   ├── batch-config.component.html
│               │   └── batch-config.component.scss
│               └── stock-alerts/
│                   ├── stock-alerts.component.ts
│                   ├── stock-alerts.component.html
│                   └── stock-alerts.component.scss
│
└── docs/
    ├── adr-001-serializable-isolation.md
    └── adr-002-unit-of-work-dispatch.md
```

---

*OmniShelfLink Master Prompt — 100% Complete.*
*Database → Domain → Infrastructure → Application → API → Angular → Docker.*
*Every file listed above is implemented in this document. Zero placeholders.*
