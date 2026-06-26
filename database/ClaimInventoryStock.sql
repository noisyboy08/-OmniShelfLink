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
