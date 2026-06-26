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
